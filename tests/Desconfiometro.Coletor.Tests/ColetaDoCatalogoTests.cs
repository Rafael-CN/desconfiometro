using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Desconfiometro.Coleta;
using Desconfiometro.Coleta.JsonLd;
using Desconfiometro.Coletor.Catalogo;
using Desconfiometro.Contracts.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Desconfiometro.Coletor.Tests;

public sealed class ColetaDoCatalogoTests
{
    private static readonly ColetaDoCatalogoOptions Opcoes = new()
    {
        EspacamentoPorLoja = TimeSpan.FromSeconds(20),
        VariacaoDoEspacamento = TimeSpan.FromSeconds(10),
    };

    private static readonly ProdutoDoCatalogo[] Produtos =
    [
        Produto("a.example", 1), Produto("a.example", 2), Produto("a.example", 3),
        Produto("b.example", 1), Produto("b.example", 2),
        Produto("c.example", 1),
    ];

    [Fact]
    public async Task Cada_produto_vira_oferta_publicada()
    {
        var (coleta, _, publicador, _) = Criar(new FonteQueResponde());

        var resumo = await coleta.ExecutarAsync(Produtos, TestContext.Current.CancellationToken);

        Assert.Equal(new ResumoDaRodada(Produtos.Length, 0, 0), resumo);
        Assert.Equal(Produtos.Select(p => p.Url.AbsoluteUri).Order(), publicador.Ofertas.Select(o => o.Url).Order());
    }

    [Fact]
    public async Task Requisicoes_a_mesma_loja_ficam_espacadas()
    {
        var fonte = new FonteQueResponde();
        var (coleta, _, _, _) = Criar(fonte, relogioSegue: true);

        await coleta.ExecutarAsync(Produtos, TestContext.Current.CancellationToken);

        foreach (var loja in fonte.Pedidos.GroupBy(p => p.Url.Host))
        {
            var instantes = loja.Select(p => p.Em).ToList();
            for (var i = 1; i < instantes.Count; i++)
            {
                Assert.True(instantes[i] - instantes[i - 1] >= Opcoes.EspacamentoPorLoja, $"{loja.Key}: {instantes[i] - instantes[i - 1]}");
            }
        }
    }

    [Fact]
    public void Produtos_sao_intercalados_por_loja()
    {
        var ordem = ColetaDoCatalogo.IntercalarPorLoja(Produtos).Select(p => p.Url.Host).ToList();

        Assert.Equal(["a.example", "b.example", "c.example", "a.example", "b.example", "a.example"], ordem);
    }

    [Fact]
    public async Task Loja_que_bloqueia_sai_da_rodada_e_as_outras_seguem()
    {
        var fonte = new FonteQueResponde(bloqueia: "a.example");
        var (coleta, _, publicador, _) = Criar(fonte);

        var resumo = await coleta.ExecutarAsync(Produtos, TestContext.Current.CancellationToken);

        Assert.Single(fonte.Pedidos, p => p.Url.Host == "a.example");
        Assert.Equal(new ResumoDaRodada(3, 1, 2), resumo);
        Assert.DoesNotContain(publicador.Ofertas, o => o.Url.Contains("a.example", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Excecao_da_fonte_nao_derruba_a_rodada()
    {
        var (coleta, _, publicador, _) = Criar(new FonteQueResponde(lancaEm: "b.example"));

        var resumo = await coleta.ExecutarAsync(Produtos, TestContext.Current.CancellationToken);

        Assert.Equal(new ResumoDaRodada(4, 2, 0), resumo);
        Assert.Equal(4, publicador.Ofertas.Count);
    }

    [Fact]
    public async Task Produto_do_catalogo_passa_pela_fonte_json_ld_e_vira_oferta()
    {
        // HTML sintético no formato schema.org que as lojas oficiais publicam; nenhum dado de loja real.
        const string html = """
            <html><head><script type="application/ld+json">
            {"@context":"https://schema.org","@type":"Product","name":"Produto Sintético","gtin13":"7891234567895",
             "offers":{"@type":"Offer","price":"123.45","priceCurrency":"BRL","availability":"https://schema.org/InStock"}}
            </script></head></html>
            """;
        using var http = new HttpClient(new HandlerHtml(html));
        var fonte = new FonteJsonLd(http, new FonteJsonLdOpcoes { MaxTentativas = 1 });
        var (coleta, _, publicador, _) = Criar(fonte);
        var produto = new ProdutoDoCatalogo(Guid.NewGuid(), "Produto Sintético", "Loja", new Uri("https://loja.example/p/1"));

        var resumo = await coleta.ExecutarAsync([produto], TestContext.Current.CancellationToken);

        Assert.Equal(new ResumoDaRodada(1, 0, 0), resumo);
        var oferta = Assert.Single(publicador.Ofertas);
        Assert.Equal((123.45m, "BRL", "7891234567895", "https://loja.example/p/1"), (oferta.Preco, oferta.Moeda, oferta.Ean, oferta.Url));
    }

    [Fact]
    public async Task Worker_nao_roda_mais_de_duas_vezes_no_mesmo_dia()
    {
        var fonte = new FonteQueResponde();
        var (coleta, _, _, opcoes) = Criar(fonte);
        var worker = new ColetaDoCatalogoWorker(coleta, opcoes, TimeProvider.System, NullLogger<ColetaDoCatalogoWorker>.Instance);
        var disparo = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        var ct = TestContext.Current.CancellationToken;

        Assert.NotNull(await worker.RodarSePodeAsync([Produtos[0]], disparo, ct));
        Assert.NotNull(await worker.RodarSePodeAsync([Produtos[0]], disparo.AddHours(12), ct));
        Assert.Null(await worker.RodarSePodeAsync([Produtos[0]], disparo.AddHours(13), ct));
        Assert.NotNull(await worker.RodarSePodeAsync([Produtos[0]], disparo.AddDays(1), ct));
        Assert.Equal(3, fonte.Pedidos.Count);
    }

    [Fact]
    public void Desligado_nao_registra_coleta_nem_fonte()
    {
        using var host = Construir(ativo: false);

        Assert.DoesNotContain(host.Services.GetServices<IHostedService>(), s => s is ColetaDoCatalogoWorker);
        Assert.Null(host.Services.GetService<ColetaDoCatalogo>());
    }

    [Fact]
    public void Ligado_registra_o_worker_e_a_fonte_fica_fora_do_laco_geral()
    {
        using var host = Construir(ativo: true);

        Assert.Contains(host.Services.GetServices<IHostedService>(), s => s is ColetaDoCatalogoWorker);
        Assert.IsType<FonteJsonLd>(host.Services.GetRequiredKeyedService<IItemPriceSource>(ColetaDoCatalogo.ChaveDaFonte));
        // Se a fonte entrasse como IPriceSource, o ColetaWorker a rodaria a cada intervalo, furando o teto diário.
        Assert.DoesNotContain(host.Services.GetServices<IPriceSource>(), f => f is FonteJsonLd);
    }

    [Fact]
    public void Horarios_da_configuracao_substituem_o_padrao_em_vez_de_somar()
    {
        using var host = Construir(ativo: false, ("Horarios:0", "07:30"), ("Horarios:1", "19:45"));

        var horarios = host.Services.GetRequiredService<IOptions<ColetaDoCatalogoOptions>>().Value.Horarios;

        Assert.Equal([new TimeOnly(7, 30), new TimeOnly(19, 45)], horarios);
    }

    [Fact]
    public void Sem_horarios_na_configuracao_vale_o_padrao()
    {
        using var host = Construir(ativo: false);

        var horarios = host.Services.GetRequiredService<IOptions<ColetaDoCatalogoOptions>>().Value.Horarios;

        Assert.Equal(ColetaDoCatalogoOptions.HorariosPadrao, horarios);
    }

    private static IHost Construir(bool ativo, params (string Chave, string Valor)[] extras)
    {
        // Sem os appsettings do Coletor (que o build copia para cá): o teste controla toda a configuração.
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        var config = new Dictionary<string, string?>
        {
            [$"{ColetaDoCatalogoOptions.Secao}:Ativo"] = ativo ? "true" : "false",
        };
        foreach (var (chave, valor) in extras)
        {
            config[$"{ColetaDoCatalogoOptions.Secao}:{chave}"] = valor;
        }

        builder.Configuration.AddInMemoryCollection(config);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IPublicadorDeOfertas, PublicadorEmMemoria>();
        builder.AddColetaDoCatalogo();
        return builder.Build();
    }

    private static ProdutoDoCatalogo Produto(string loja, int n) =>
        new(Guid.NewGuid(), $"Produto {n}", loja, new Uri($"https://{loja}/p/{n}"));

    private static (ColetaDoCatalogo Coleta, RelogioManual Relogio, PublicadorEmMemoria Publicador, IOptions<ColetaDoCatalogoOptions> Opcoes) Criar(
        IItemPriceSource fonte, bool relogioSegue = false)
    {
        var relogio = new RelogioManual();
        var publicador = new PublicadorEmMemoria();
        var opcoes = Options.Create(Opcoes);
        if (fonte is FonteQueResponde respondente)
        {
            respondente.Relogio = relogio;
        }

        var coleta = new ColetaDoCatalogo(
            fonte,
            publicador,
            opcoes,
            relogio,
            NullLogger.Instance,
            esperar: (espera, _) =>
            {
                relogio.Avancar(espera);
                return Task.CompletedTask;
            },
            sorteio: () => 0.5);

        // Sem relogioSegue, o tempo só anda pelas esperas; com ele, cada requisição também leva um segundo.
        if (relogioSegue && fonte is FonteQueResponde f)
        {
            f.DuracaoDaRequisicao = TimeSpan.FromSeconds(1);
        }

        return (coleta, relogio, publicador, opcoes);
    }

    private sealed class RelogioManual : TimeProvider
    {
        private DateTimeOffset _agora = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan quanto) => _agora += quanto;
    }

    private sealed class FonteQueResponde(string? bloqueia = null, string? lancaEm = null) : IItemPriceSource
    {
        public string Id => "teste";

        public RelogioManual Relogio { get; set; } = new();

        public TimeSpan DuracaoDaRequisicao { get; set; }

        public ConcurrentQueue<(Uri Url, DateTimeOffset Em)> Pedidos { get; } = new();

        public ValueTask<ResultadoColeta> ColetarAsync(ItemMonitorado item, CancellationToken cancellationToken)
        {
            var url = item.Url!;
            Pedidos.Enqueue((url, Relogio.GetUtcNow()));
            Relogio.Avancar(DuracaoDaRequisicao);
            if (url.Host == lancaEm)
            {
                throw new InvalidOperationException("bug da fonte");
            }

            return ValueTask.FromResult(url.Host == bloqueia
                ? ResultadoColeta.Falhou(FalhaDaFonte.Bloqueada, "HTTP 403")
                : ResultadoColeta.Ok([new OfertaBruta(url.Host, url, item.Nome, 10m, "BRL", Relogio.GetUtcNow())]));
        }
    }

    private sealed class PublicadorEmMemoria : IPublicadorDeOfertas
    {
        public ConcurrentQueue<OfertaColetada> Ofertas { get; } = new();

        public Task PublicarAsync(OfertaColetada oferta, CancellationToken cancellationToken)
        {
            Ofertas.Enqueue(oferta);
            return Task.CompletedTask;
        }
    }

    private sealed class HandlerHtml(string html) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, "text/html") });
    }
}
