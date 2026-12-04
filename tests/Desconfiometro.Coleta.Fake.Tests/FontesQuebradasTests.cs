using System.Runtime.CompilerServices;
using Desconfiometro.Coleta.Contrato;

namespace Desconfiometro.Coleta.Fake.Tests;

/// <summary>Prova que a suite de contrato pega fontes quebradas: cada defeito tem de derrubar a verificação certa.</summary>
public sealed class FontesQuebradasTests
{
    private static readonly ItemMonitorado Item = new(Guid.NewGuid(), "Produto");

    private static OfertaBruta Boa() =>
        new("Loja", new Uri("https://loja.example/p"), "Produto", 10m, "BRL", DateTimeOffset.UtcNow);

    public static TheoryData<string, OfertaBruta> OfertasInvalidas => new()
    {
        { "preço zero", Boa() with { Preco = 0m } },
        { "preço negativo", Boa() with { Preco = -1m } },
        { "moeda vazia", Boa() with { Moeda = " " } },
        { "URL http", Boa() with { Url = new Uri("http://loja.example/p") } },
        { "URL relativa", Boa() with { Url = new Uri("/p", UriKind.Relative) } },
        { "coleta sem momento", Boa() with { ColetadaEm = default } },
    };

    [Theory]
    [MemberData(nameof(OfertasInvalidas))]
    public async Task Oferta_invalida_derruba_a_coleta(string defeito, OfertaBruta oferta)
    {
        var fonte = new FonteDeItemQuebrada { Resposta = _ => ResultadoColeta.Ok([oferta]) };
        var ex = await Assert.ThrowsAsync<ContratoVioladoException>(() => VerificadorDeContrato.VerificarColetaDeItemAsync(fonte, Item));
        Assert.False(string.IsNullOrWhiteSpace(ex.Message), defeito);
    }

    [Fact]
    public async Task Fonte_que_ignora_cancelamento_falha()
    {
        var fonte = new FonteDeItemQuebrada { Resposta = _ => ResultadoColeta.Ok([Boa()]) };
        await Assert.ThrowsAsync<ContratoVioladoException>(() => VerificadorDeContrato.VerificarCancelamentoDeItemAsync(fonte, Item));
    }

    [Fact]
    public async Task Fonte_que_vaza_excecao_generica_falha()
    {
        var fonte = new FonteDeItemQuebrada { Resposta = _ => throw new InvalidOperationException("quebrou") };
        await Assert.ThrowsAsync<ContratoVioladoException>(
            () => VerificadorDeContrato.VerificarFalhaDeItemAsync(fonte, Item, FalhaDaFonte.FonteIndisponivel));
    }

    [Fact]
    public async Task Fonte_que_devolve_falha_errada_falha()
    {
        var fonte = new FonteDeItemQuebrada { Resposta = _ => ResultadoColeta.Falhou(FalhaDaFonte.Bloqueada) };
        await Assert.ThrowsAsync<ContratoVioladoException>(
            () => VerificadorDeContrato.VerificarFalhaDeItemAsync(fonte, Item, FalhaDaFonte.ItemIndisponivel));
    }

    [Fact]
    public async Task Feed_que_vaza_excecao_generica_falha()
    {
        var fonte = new FeedQuebrado { Falhar = () => new HttpRequestException("sem rede") };
        await Assert.ThrowsAsync<ContratoVioladoException>(
            () => VerificadorDeContrato.VerificarFalhaDoFeedAsync(fonte, FalhaDaFonte.FonteIndisponivel));
    }

    [Fact]
    public async Task Feed_com_oferta_invalida_falha()
    {
        var fonte = new FeedQuebrado { Oferta = Boa() with { Preco = 0m } };
        await Assert.ThrowsAsync<ContratoVioladoException>(() => VerificadorDeContrato.VerificarOfertasDoFeedAsync(fonte));
    }

    [Fact]
    public void Id_com_espaco_ou_maiuscula_falha()
    {
        Assert.Throws<ContratoVioladoException>(() => VerificadorDeContrato.VerificarId(new FonteDeItemQuebrada { IdDaFonte = "Minha Fonte" }));
        Assert.Throws<ContratoVioladoException>(() => VerificadorDeContrato.VerificarId(new FonteDeItemQuebrada { IdDaFonte = "" }));
    }

    private sealed class FonteDeItemQuebrada : IItemPriceSource
    {
        public string IdDaFonte { get; init; } = "quebrada";

        public Func<ItemMonitorado, ResultadoColeta> Resposta { get; init; } = _ => ResultadoColeta.Ok([]);

        public string Id => IdDaFonte;

        // Defeito de propósito: não olha o token.
        public ValueTask<ResultadoColeta> ColetarAsync(ItemMonitorado item, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Resposta(item));
    }

    private sealed class FeedQuebrado : IFeedPriceSource
    {
        public Func<Exception>? Falhar { get; init; }

        public OfertaBruta? Oferta { get; init; }

        public string Id => "feed-quebrado";

        public async IAsyncEnumerable<OfertaBruta> OfertasAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            if (Falhar is not null)
            {
                throw Falhar();
            }

            yield return Oferta!;
        }
    }
}