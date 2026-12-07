extern alias AgregadorServico;
extern alias ColetorServico;

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using AgregadorServico::Desconfiometro.Agregador;
using Desconfiometro.BuildingBlocks.Mensageria;
using Desconfiometro.Coleta.Fake;
using ColetorServico::Desconfiometro.Coletor;
using ColetorServico::Desconfiometro.Coletor.Catalogo;
using Desconfiometro.Coleta.JsonLd;
using Desconfiometro.Coleta;
using Desconfiometro.Contracts.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Wolverine;

namespace Desconfiometro.IntegrationTests;

/// <summary>Coleta o que chega ao "consumidor" de <see cref="PrecoRegistrado"/> (faz o papel do Laudo).</summary>
public static class PrecoRegistradoProbeHandler
{
    public static readonly ConcurrentQueue<PrecoRegistrado> Recebidos = new();

    public static void Handle(PrecoRegistrado mensagem) => Recebidos.Enqueue(mensagem);
}

/// <summary>
/// Fluxo Coletor (simulado) -> RabbitMQ -> Agregador -> outbox -> RabbitMQ -> Laudo (simulado), com Postgres e
/// RabbitMQ reais em containers. Cada teste sobe a própria infraestrutura.
/// </summary>
public sealed class OutboxTests : IAsyncLifetime
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(90);

    private readonly int _portaRabbit = PortaLivre();
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();
    private readonly RabbitMqContainer _rabbit;
    private readonly List<IHost> _hosts = [];
    private IHost _coletor = null!;
    private IHost _agregador = null!;

    public OutboxTests()
    {
        // Porta fixa no host: o container volta na mesma porta depois do stop/start do teste de queda.
        _rabbit = new RabbitMqBuilder("rabbitmq:4-management")
            .WithPortBinding(_portaRabbit, 5672)
            .WithUsername("teste")
            .WithPassword("teste")
            .Build();
        PrecoRegistradoProbeHandler.Recebidos.Clear();
    }

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

        // Laudo e Coletor simulados sobem antes: criam as exchanges e filas que o Agregador também declara.
        await IniciarAsync(Construir(b => b.AddMensageria("laudo", typeof(OutboxTests).Assembly, m => m.Consome<PrecoRegistrado>())));
        _coletor = await IniciarAsync(Construir(b => b.AddMensageria("coletor", typeof(OutboxTests).Assembly, m => m.Publica<OfertaColetada>())));
        _agregador = await IniciarAsync(Construir(b => b.AddAgregador()));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            try
            {
                await host.StopAsync(TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException)
            {
                // Com o broker fora do ar o desligamento pode estourar o prazo; não muda o resultado do teste.
            }

            host.Dispose();
        }

        await _rabbit.DisposeAsync();
        await _postgres.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Evento_publicado_chega_ao_consumidor_pela_outbox()
    {
        var oferta = NovaOferta();

        await _coletor.Services.GetRequiredService<IMessageBus>().PublishAsync(oferta);

        await EsperarAsync(() => PrecoRegistradoProbeHandler.Recebidos.Any(p => p.OfertaId == oferta.OfertaId));
        var preco = PrecoRegistradoProbeHandler.Recebidos.Single(p => p.OfertaId == oferta.OfertaId);
        Assert.Equal(oferta.Preco, preco.Valor);
        Assert.Equal(1, await ContarOfertasAsync(oferta.OfertaId));
    }

    [Fact]
    public async Task Oferta_da_FonteFake_chega_ao_agregador_com_ean_sku_e_preco_de()
    {
        var item = new ItemMonitorado(Guid.NewGuid(), "Produto de teste", Ean: "7891234567895", Sku: "SKU-123");
        var resultado = await new FonteFake().ColetarAsync(item, TestContext.Current.CancellationToken);
        var bruta = Assert.Single(resultado.Ofertas, o => o.PrecoDe is not null);
        var oferta = OfertaMapeamento.ParaEvento(bruta);

        await _coletor.Services.GetRequiredService<IMessageBus>().PublishAsync(oferta);

        await EsperarAsync(() => PrecoRegistradoProbeHandler.Recebidos.Any(p => p.OfertaId == oferta.OfertaId));
        Assert.Equal("7891234567895", await TextoAsync(oferta.OfertaId, "Ean"));
        Assert.Equal("SKU-123", await TextoAsync(oferta.OfertaId, "Sku"));
        Assert.Equal(bruta.PrecoDe, PrecoRegistradoProbeHandler.Recebidos.Single(p => p.OfertaId == oferta.OfertaId).PrecoDe);
    }

    [Fact]
    public async Task Broker_fora_do_ar_deixa_o_evento_na_outbox_e_ele_sai_quando_volta()
    {
        var ct = TestContext.Current.CancellationToken;
        await _rabbit.StopAsync(ct);

        var oferta = NovaOferta();
        // Roda o handler do Agregador direto: grava a oferta e o evento na mesma transação, sem broker.
        await _agregador.Services.GetRequiredService<IMessageBus>().InvokeAsync(oferta, ct);

        Assert.Equal(1, await ContarOfertasAsync(oferta.OfertaId));
        Assert.Equal(1, await ContarOutboxAsync());
        Assert.DoesNotContain(PrecoRegistradoProbeHandler.Recebidos, p => p.OfertaId == oferta.OfertaId);

        await _rabbit.StartAsync(ct);

        await EsperarAsync(() => PrecoRegistradoProbeHandler.Recebidos.Any(p => p.OfertaId == oferta.OfertaId));
        await EsperarAsync(async () => await ContarOutboxAsync() == 0);
    }

    [Fact]
    public async Task Mensagem_duplicada_nao_duplica_gravacao_nem_publicacao()
    {
        var oferta = NovaOferta();
        var barreira = NovaOferta();
        var bus = _coletor.Services.GetRequiredService<IMessageBus>();

        await bus.PublishAsync(oferta);
        await bus.PublishAsync(oferta);
        await bus.PublishAsync(barreira);

        await EsperarAsync(() => PrecoRegistradoProbeHandler.Recebidos.Any(p => p.OfertaId == barreira.OfertaId));
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        Assert.Equal(1, PrecoRegistradoProbeHandler.Recebidos.Count(p => p.OfertaId == oferta.OfertaId));
        Assert.Equal(1, await ContarOfertasAsync(oferta.OfertaId));
    }

    [Fact]
    public async Task Produto_do_catalogo_vira_preco_registrado()
    {
        var ct = TestContext.Current.CancellationToken;
        // Página sintética no formato schema.org das lojas oficiais (nenhum dado de loja real entra no repositório).
        const string html = """
            <html><head><script type="application/ld+json">
            {"@context":"https://schema.org","@type":"Product","name":"Produto do catálogo","gtin13":"7891234567895",
             "offers":{"@type":"Offer","price":"4321.09","priceCurrency":"BRL","availability":"https://schema.org/InStock"}}
            </script></head></html>
            """;
        var produto = new ProdutoDoCatalogo(Guid.NewGuid(), "Produto do catálogo", "Loja", new Uri($"https://loja.example/p/{Guid.NewGuid():N}"));
        using var http = new HttpClient(new HandlerHtml(html));
        var coleta = new ColetaDoCatalogo(
            new FonteJsonLd(http, new FonteJsonLdOpcoes { MaxTentativas = 1 }),
            new PublicadorWolverine(_coletor.Services.GetRequiredService<IServiceScopeFactory>()),
            Options.Create(new ColetaDoCatalogoOptions()),
            TimeProvider.System,
            NullLogger.Instance,
            esperar: null,
            sorteio: null);

        var resumo = await coleta.ExecutarAsync([produto], ct);

        Assert.Equal(new ResumoDaRodada(1, 0, 0), resumo);
        await EsperarAsync(() => PrecoRegistradoProbeHandler.Recebidos.Any(p => p.Valor == 4321.09m));
        Assert.Equal(1, await EscalarAsync($"SELECT count(*) FROM agregador.ofertas_recebidas WHERE \"Url\" = '{produto.Url.AbsoluteUri}' AND \"Ean\" = '7891234567895'"));
    }

    private sealed class HandlerHtml(string html) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html, System.Text.Encoding.UTF8, "text/html") });
    }

    private static OfertaColetada NovaOferta() =>
        new(Guid.NewGuid(), "loja-teste", "https://loja.example/p/1", "Produto de teste", 99.90m, "BRL", DateTimeOffset.UtcNow);

    private IHost Construir(Action<HostApplicationBuilder> ligar)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{MensageriaExtensions.ConexaoBanco}"] = _postgres.GetConnectionString(),
            [$"ConnectionStrings:{MensageriaExtensions.ConexaoRabbit}"] = $"amqp://teste:teste@localhost:{_portaRabbit}",
        });
        ligar(builder);
        return builder.Build();
    }

    private async Task<IHost> IniciarAsync(IHost host)
    {
        _hosts.Add(host);
        await host.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }

    private async Task<string?> TextoAsync(Guid ofertaId, string coluna)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync(ct);
        await using var comando = new NpgsqlCommand($"SELECT \"{coluna}\" FROM agregador.ofertas_recebidas WHERE \"OfertaId\" = '{ofertaId}'", conexao);
        return await comando.ExecuteScalarAsync(ct) as string;
    }

    private async Task<long> ContarOfertasAsync(Guid ofertaId) =>
        await EscalarAsync($"SELECT count(*) FROM agregador.ofertas_recebidas WHERE \"OfertaId\" = '{ofertaId}'");

    private async Task<long> ContarOutboxAsync() =>
        await EscalarAsync("SELECT count(*) FROM agregador.wolverine_outgoing_envelopes");

    private async Task<long> EscalarAsync(string sql)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync(ct);
        await using var comando = new NpgsqlCommand(sql, conexao);
        return Convert.ToInt64(await comando.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
    }

    private static Task EsperarAsync(Func<bool> condicao) => EsperarAsync(() => Task.FromResult(condicao()));

    private static async Task EsperarAsync(Func<Task<bool>> condicao)
    {
        var ct = TestContext.Current.CancellationToken;
        var limite = DateTimeOffset.UtcNow + Espera;
        while (!await condicao())
        {
            Assert.True(DateTimeOffset.UtcNow < limite, "Tempo esgotado esperando a condição.");
            await Task.Delay(250, ct);
        }
    }

    private static int PortaLivre()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
