extern alias LaudoServico;

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Desconfiometro.BuildingBlocks.Mensageria;
using Desconfiometro.Contracts.V1;
using Desconfiometro.Domain;
using Desconfiometro.Laudo.Referencia;
using Desconfiometro.Sinteticos;
using LaudoServico::Desconfiometro.Laudo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Wolverine;

namespace Desconfiometro.IntegrationTests;

/// <summary>Coleta o que chega ao "consumidor" de <see cref="LaudoEmitido"/> (faz o papel do Notificador).</summary>
public static class LaudoEmitidoProbeHandler
{
    public static readonly ConcurrentQueue<LaudoEmitido> Recebidos = new();

    public static void Handle(LaudoEmitido mensagem) => Recebidos.Enqueue(mensagem);
}

/// <summary>
/// Fluxo Agregador (simulado) -> RabbitMQ -> Laudo -> outbox -> RabbitMQ -> Notificador (simulado), com Postgres e
/// RabbitMQ reais em containers. Cada teste sobe a própria infraestrutura.
/// </summary>
public sealed class LaudoTests : IAsyncLifetime
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(90);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management")
        .WithUsername("teste")
        .WithPassword("teste")
        .Build();

    private readonly List<IHost> _hosts = [];
    private IHost _agregador = null!;

    public LaudoTests() => LaudoEmitidoProbeHandler.Recebidos.Clear();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

        // Consumidor e Laudo sobem antes: criam as exchanges e filas que o publicador simulado também declara.
        await IniciarAsync(Construir(b => b.AddMensageria("notificador", typeof(LaudoTests).Assembly, m => m.Consome<LaudoEmitido>())));
        await IniciarAsync(Construir(b => b.AddLaudo()));
        _agregador = await IniciarAsync(Construir(b => b.AddMensageria("agregador-simulado", typeof(LaudoTests).Assembly, m => m.Publica<PrecoRegistrado>())));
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
    public async Task Serie_sintetica_gera_o_laudo_esperado_e_o_evento()
    {
        // Queda real: 2/3 do histórico no patamar antigo, o preço de hoje ~25% abaixo. O motor de referência dá Joia.
        var serie = GeradorDeSeries.Gerar(Cenario.QuedaReal, semente: 7);
        var item = Guid.NewGuid();
        var bus = _agregador.Services.GetRequiredService<IMessageBus>();

        foreach (var ponto in serie.Historico)
        {
            await bus.PublishAsync(Preco(item, ponto));
        }

        // O histórico inteiro precisa estar gravado antes do preço atual, porque a fila não garante ordem.
        await EsperarAsync(async () => await EscalarAsync($"SELECT count(*) FROM laudo.pontos_de_preco WHERE \"ItemId\" = '{item}'") == serie.Historico.Count);

        var atual = Preco(item, serie.Atual);
        await bus.PublishAsync(atual);

        var esperado = new MotorDeReferencia().Avaliar(serie.Historico, serie.Atual);
        Assert.Equal(Veredito.Joia, esperado.Veredito);

        await EsperarAsync(() => LaudoEmitidoProbeHandler.Recebidos.Any(e => e.ItemId == item && e.Resumo == esperado.Motivo));
        var evento = LaudoEmitidoProbeHandler.Recebidos.Last(e => e.ItemId == item && e.Resumo == esperado.Motivo);
        Assert.Equal(nameof(Veredito.Joia), evento.Veredito);

        // O laudo do preço atual está no banco, igual ao do motor chamado direto.
        var (veredito, motivo, publicado, laudoId) = await LerLaudoAsync(atual.OfertaId);
        Assert.Equal(nameof(Veredito.Joia), veredito);
        Assert.Equal(esperado.Motivo, motivo);
        Assert.True(publicado);
        Assert.Equal(laudoId, evento.LaudoId);

        // Todo preço do histórico tem laudo guardado, mas só os que interessam ao alerta foram para a fila.
        Assert.Equal(serie.Historico.Count + 1, await EscalarAsync($"SELECT count(*) FROM laudo.laudos_emitidos WHERE \"ItemId\" = '{item}'"));
        Assert.All(
            LaudoEmitidoProbeHandler.Recebidos.Where(e => e.ItemId == item),
            e => Assert.True(Enum.Parse<Veredito>(e.Veredito) is Veredito.Boa or Veredito.Joia or Veredito.Forte or Veredito.Suspeito or Veredito.Falsa));
        Assert.Equal(
            await EscalarAsync($"SELECT count(*) FROM laudo.laudos_emitidos WHERE \"ItemId\" = '{item}' AND \"Publicado\""),
            LaudoEmitidoProbeHandler.Recebidos.Count(e => e.ItemId == item));
    }

    [Fact]
    public async Task Preco_normal_com_de_inflado_sai_como_Falsa()
    {
        var serie = GeradorDeSeries.Gerar(Cenario.BlackFridayFalsa, semente: 7);
        Assert.NotNull(serie.PrecoAnunciadoDe);
        var item = Guid.NewGuid();
        var bus = _agregador.Services.GetRequiredService<IMessageBus>();

        foreach (var ponto in serie.Historico)
        {
            await bus.PublishAsync(Preco(item, ponto));
        }

        await EsperarAsync(async () => await EscalarAsync($"SELECT count(*) FROM laudo.pontos_de_preco WHERE \"ItemId\" = '{item}'") == serie.Historico.Count);

        var atual = Preco(item, serie.Atual) with { PrecoDe = serie.PrecoAnunciadoDe };
        await bus.PublishAsync(atual);

        var esperado = new MotorDeReferencia().Avaliar(serie.Historico, serie.Atual, serie.PrecoAnunciadoDe);
        Assert.Equal(Veredito.Falsa, esperado.Veredito);

        await EsperarAsync(() => LaudoEmitidoProbeHandler.Recebidos.Any(e => e.ItemId == item && e.Resumo == esperado.Motivo));
        var evento = LaudoEmitidoProbeHandler.Recebidos.Last(e => e.ItemId == item && e.Resumo == esperado.Motivo);
        Assert.Equal(nameof(Veredito.Falsa), evento.Veredito);
    }

    [Fact]
    public async Task Mensagem_duplicada_nao_duplica_ponto_nem_laudo()
    {
        var item = Guid.NewGuid();
        var bus = _agregador.Services.GetRequiredService<IMessageBus>();
        var oferta = NovoPreco(item);
        var barreira = NovoPreco(item);

        await bus.PublishAsync(oferta);
        await bus.PublishAsync(oferta);
        await bus.PublishAsync(barreira);

        await EsperarAsync(async () => await EscalarAsync($"SELECT count(*) FROM laudo.laudos_emitidos WHERE \"OfertaId\" = '{barreira.OfertaId}'") == 1);
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        Assert.Equal(1, await EscalarAsync($"SELECT count(*) FROM laudo.pontos_de_preco WHERE \"OfertaId\" = '{oferta.OfertaId}'"));
        Assert.Equal(1, await EscalarAsync($"SELECT count(*) FROM laudo.laudos_emitidos WHERE \"OfertaId\" = '{oferta.OfertaId}'"));
    }

    [Fact]
    public async Task Preco_sem_item_e_ignorado()
    {
        var bus = _agregador.Services.GetRequiredService<IMessageBus>();
        var semItem = NovoPreco(Guid.Empty);
        var barreira = NovoPreco(Guid.NewGuid());

        await bus.PublishAsync(semItem);
        await bus.PublishAsync(barreira);

        await EsperarAsync(async () => await EscalarAsync($"SELECT count(*) FROM laudo.laudos_emitidos WHERE \"OfertaId\" = '{barreira.OfertaId}'") == 1);
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        Assert.Equal(0, await EscalarAsync($"SELECT count(*) FROM laudo.pontos_de_preco WHERE \"OfertaId\" = '{semItem.OfertaId}'"));
        Assert.Equal(0, await EscalarAsync($"SELECT count(*) FROM laudo.laudos_emitidos WHERE \"OfertaId\" = '{semItem.OfertaId}'"));
    }

    private static PrecoRegistrado NovoPreco(Guid item) =>
        new(item, Guid.NewGuid(), 99.90m, "BRL", "loja-teste", DateTimeOffset.UtcNow);

    private static PrecoRegistrado Preco(Guid item, PontoDePreco ponto) =>
        new(item, Guid.NewGuid(), ponto.Valor.Valor, ponto.Valor.Moeda, ponto.Loja, ponto.Data);

    private IHost Construir(Action<HostApplicationBuilder> ligar)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{MensageriaExtensions.ConexaoBanco}"] = _postgres.GetConnectionString(),
            [$"ConnectionStrings:{MensageriaExtensions.ConexaoRabbit}"] = _rabbit.GetConnectionString(),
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

    private async Task<(string Veredito, string Motivo, bool Publicado, Guid LaudoId)> LerLaudoAsync(Guid ofertaId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync(ct);
        await using var comando = new NpgsqlCommand(
            $"SELECT \"Veredito\", \"Motivo\", \"Publicado\", \"LaudoId\" FROM laudo.laudos_emitidos WHERE \"OfertaId\" = '{ofertaId}'",
            conexao);
        await using var leitor = await comando.ExecuteReaderAsync(ct);
        Assert.True(await leitor.ReadAsync(ct), "Laudo do preço atual não está no banco.");
        return (leitor.GetString(0), leitor.GetString(1), leitor.GetBoolean(2), leitor.GetGuid(3));
    }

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
}
