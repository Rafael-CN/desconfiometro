using System.Net;
using System.Net.Http.Headers;

namespace Desconfiometro.Coleta.JsonLd.Tests;

public sealed class FonteJsonLdTests
{
    private static readonly FonteJsonLdOpcoes SemEspera = new() { EsperaInicial = TimeSpan.Zero };
    private static readonly TimeProvider Agora = new RelogioFixo(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));

    private static ItemMonitorado Item(string url) => new(Guid.NewGuid(), "item", new Uri(url));

    private static FonteJsonLd Fonte(HandlerFalso handler, FonteJsonLdOpcoes? opcoes = null) =>
        new(new HttpClient(handler), opcoes ?? SemEspera, Agora);

    [Fact]
    public async Task Loja_A_Offer_simples_com_preco_em_texto_gtin_e_sku()
    {
        var fonte = Fonte(new HandlerFalso((_, _) => HandlerFalso.Html(Fixtures.Ler("loja-a"))));

        var r = await fonte.ColetarAsync(Item("https://loja-a.example/p/alfa-x1"), CancellationToken.None);

        var o = Assert.Single(r.Ofertas);
        Assert.True(r.Sucesso);
        Assert.Equal("loja-a.example", o.Loja);
        Assert.Equal("Fone Bluetooth Alfa X1", o.Titulo);
        Assert.Equal(299.90m, o.Preco);
        Assert.Equal("BRL", o.Moeda);
        Assert.Equal("7890000000017", o.Ean);
        Assert.Equal("ALFA-X1-PT", o.Sku);
        Assert.Null(o.PrecoDe);
        Assert.Equal(Agora.GetUtcNow(), o.ColetadaEm);
    }

    [Fact]
    public async Task Loja_B_AggregateOffer_dentro_de_graph_usa_lowPrice_e_decodifica_entidade()
    {
        var fonte = Fonte(new HandlerFalso((_, _) => HandlerFalso.Html(Fixtures.Ler("loja-b"))));

        var r = await fonte.ColetarAsync(Item("https://loja-b.example/teclado"), CancellationToken.None);

        var o = Assert.Single(r.Ofertas);
        Assert.Equal(349.0m, o.Preco);
        Assert.Equal("Teclado Mecânico Beta 87 teclas", o.Titulo);
        Assert.Equal("7890000000024", o.Ean);
        Assert.Equal("BETA-87", o.Sku);
    }

    [Fact]
    public async Task Loja_C_array_com_CDATA_ignora_bloco_quebrado_le_preco_de_e_descarta_fora_de_estoque()
    {
        var fonte = Fonte(new HandlerFalso((_, _) => HandlerFalso.Html(Fixtures.Ler("loja-c"))));

        var r = await fonte.ColetarAsync(Item("https://loja-c.example/monitor"), CancellationToken.None);

        var o = Assert.Single(r.Ofertas); // a segunda oferta está OutOfStock
        Assert.Equal(1299.9m, o.Preco);
        Assert.Equal(1599.0m, o.PrecoDe);
        Assert.Equal("BRL", o.Moeda);
        Assert.Equal("GAMA-27", o.Sku);
    }

    [Fact]
    public async Task Ean_do_item_cobre_pagina_sem_gtin()
    {
        var fonte = Fonte(new HandlerFalso((_, _) => HandlerFalso.Html(Fixtures.Ler("loja-c"))));
        var item = Item("https://loja-c.example/monitor") with { Ean = "7890000000031" };

        var r = await fonte.ColetarAsync(item, CancellationToken.None);

        Assert.Equal("7890000000031", Assert.Single(r.Ofertas).Ean);
    }

    [Fact]
    public async Task Pagina_sem_JsonLd_de_produto_e_ItemIndisponivel()
    {
        var fonte = Fonte(new HandlerFalso((_, _) => HandlerFalso.Html("<html><body>oi</body></html>")));

        var r = await fonte.ColetarAsync(Item("https://x.example/p"), CancellationToken.None);

        Assert.Equal(FalhaDaFonte.ItemIndisponivel, r.Falha);
    }

    [Fact]
    public async Task Item_sem_url_https_nao_faz_requisicao()
    {
        var handler = new HandlerFalso((_, _) => HandlerFalso.Html(""));
        var fonte = Fonte(handler);

        var semUrl = await fonte.ColetarAsync(new ItemMonitorado(Guid.NewGuid(), "x"), CancellationToken.None);
        var http = await fonte.ColetarAsync(Item("http://x.example/p"), CancellationToken.None);

        Assert.Equal(FalhaDaFonte.ItemIndisponivel, semUrl.Falha);
        Assert.Equal(FalhaDaFonte.ItemIndisponivel, http.Falha);
        Assert.Equal(0, handler.Chamadas);
    }

    [Fact]
    public async Task Erro_5xx_transitorio_e_repetido_ate_dar_certo()
    {
        var handler = new HandlerFalso((_, n) => n < 3
            ? HandlerFalso.Status(HttpStatusCode.BadGateway)
            : HandlerFalso.Html(Fixtures.Ler("loja-a")));
        var fonte = Fonte(handler);

        var r = await fonte.ColetarAsync(Item("https://loja-a.example/p"), CancellationToken.None);

        Assert.True(r.Sucesso);
        Assert.Equal(3, handler.Chamadas);
    }

    [Fact]
    public async Task Erro_5xx_persistente_esgota_tentativas_e_vira_FonteIndisponivel()
    {
        var handler = new HandlerFalso((_, _) => HandlerFalso.Status(HttpStatusCode.ServiceUnavailable));
        var fonte = Fonte(handler);

        var r = await fonte.ColetarAsync(Item("https://loja-a.example/p"), CancellationToken.None);

        Assert.Equal(FalhaDaFonte.FonteIndisponivel, r.Falha);
        Assert.Equal(3, handler.Chamadas);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, FalhaDaFonte.ItemIndisponivel)]
    [InlineData(HttpStatusCode.Gone, FalhaDaFonte.ItemIndisponivel)]
    [InlineData(HttpStatusCode.Forbidden, FalhaDaFonte.Bloqueada)]
    [InlineData(HttpStatusCode.Unauthorized, FalhaDaFonte.Bloqueada)]
    public async Task Erro_definitivo_nao_e_repetido(HttpStatusCode status, FalhaDaFonte esperada)
    {
        var handler = new HandlerFalso((_, _) => HandlerFalso.Status(status));
        var fonte = Fonte(handler);

        var r = await fonte.ColetarAsync(Item("https://loja-a.example/p"), CancellationToken.None);

        Assert.Equal(esperada, r.Falha);
        Assert.Equal(1, handler.Chamadas);
    }

    [Fact]
    public async Task Too_many_requests_com_espera_longa_nao_repete_e_informa_TentarNovamenteApos()
    {
        var handler = new HandlerFalso((_, _) =>
        {
            var resposta = HandlerFalso.Status(HttpStatusCode.TooManyRequests);
            resposta.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(10));
            return resposta;
        });
        var fonte = Fonte(handler);

        var r = await fonte.ColetarAsync(Item("https://loja-a.example/p"), CancellationToken.None);

        Assert.Equal(FalhaDaFonte.Bloqueada, r.Falha);
        Assert.Equal(TimeSpan.FromMinutes(10), r.TentarNovamenteApos);
        Assert.Equal(1, handler.Chamadas);
    }

    [Fact]
    public async Task Falha_de_rede_vira_FonteIndisponivel_depois_das_tentativas()
    {
        var handler = new HandlerFalso((_, _) => throw new HttpRequestException("sem rota"));
        var fonte = Fonte(handler);

        var r = await fonte.ColetarAsync(Item("https://loja-a.example/p"), CancellationToken.None);

        Assert.Equal(FalhaDaFonte.FonteIndisponivel, r.Falha);
        Assert.Equal(3, handler.Chamadas);
    }

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
