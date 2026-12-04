using System.Globalization;

namespace Desconfiometro.Coleta.Fake;

/// <summary>Como a fonte fake se comporta. Para teste e demo: o padrão é uma fonte saudável.</summary>
public sealed record FonteFakeOpcoes
{
    /// <summary>Quando preenchida, a fonte falha desse jeito em vez de devolver ofertas.</summary>
    public FalhaDaFonte? FalhaSimulada { get; init; }

    /// <summary>Intervalo entre ofertas do feed.</summary>
    public TimeSpan IntervaloDoFeed { get; init; } = TimeSpan.FromSeconds(1);
}

/// <summary>
/// Fonte fake por item: devolve duas lojas fictícias com preço que oscila de forma determinística. Existe para a suite
/// de contrato, para testes e para o ambiente de desenvolvimento gerar ofertas de ponta a ponta sem rede.
/// </summary>
public sealed class FonteFake(FonteFakeOpcoes? opcoes = null, TimeProvider? relogio = null) : IItemPriceSource
{
    public const string IdDaFonte = "fake";

    private readonly FonteFakeOpcoes _opcoes = opcoes ?? new();
    private readonly TimeProvider _relogio = relogio ?? TimeProvider.System;

    public string Id => IdDaFonte;

    public ValueTask<ResultadoColeta> ColetarAsync(ItemMonitorado item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        cancellationToken.ThrowIfCancellationRequested();

        if (_opcoes.FalhaSimulada is { } falha)
        {
            return ValueTask.FromResult(ResultadoColeta.Falhou(falha, "falha simulada pela FonteFake"));
        }

        var agora = _relogio.GetUtcNow();
        var basePreco = PrecoBase(item);
        var ofertas = new List<OfertaBruta>
        {
            Oferta("Loja Fake A", item, basePreco, basePreco * 1.25m, agora),
            Oferta("Loja Fake B", item, Math.Round(basePreco * 1.08m, 2), null, agora),
        };
        return ValueTask.FromResult(ResultadoColeta.Ok(ofertas));
    }

    internal static decimal PrecoBase(ItemMonitorado item) =>
        100m + (Math.Abs(item.Id.GetHashCode()) % 900);

    internal static OfertaBruta Oferta(string loja, ItemMonitorado item, decimal preco, decimal? de, DateTimeOffset agora) =>
        new(
            loja,
            new Uri(string.Create(CultureInfo.InvariantCulture, $"https://fake.example/{loja.Replace(' ', '-').ToLowerInvariant()}/{item.Id:N}")),
            item.Nome,
            Math.Round(preco, 2),
            "BRL",
            agora,
            de is null ? null : Math.Round(de.Value, 2),
            item.Ean,
            item.Sku);
}

/// <summary>Fonte fake de feed: emite uma oferta por intervalo, sobre um catálogo fixo, até ser cancelada.</summary>
public sealed class FonteFakeFeed(FonteFakeOpcoes? opcoes = null, TimeProvider? relogio = null) : IFeedPriceSource
{
    public const string IdDaFonte = "fake-feed";

    private static readonly ItemMonitorado[] Catalogo =
    [
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Fone Bluetooth Fake"),
        new(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Teclado Mecânico Fake"),
        new(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Monitor 27 Fake"),
    ];

    private readonly FonteFakeOpcoes _opcoes = opcoes ?? new();
    private readonly TimeProvider _relogio = relogio ?? TimeProvider.System;

    public string Id => IdDaFonte;

    public async IAsyncEnumerable<OfertaBruta> OfertasAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_opcoes.FalhaSimulada is { } falha)
        {
            throw new FonteException(falha, "falha simulada pela FonteFakeFeed");
        }

        for (var i = 0; ; i++)
        {
            var item = Catalogo[i % Catalogo.Length];
            var oscilacao = 1m - ((i % 7) * 0.02m);
            yield return FonteFake.Oferta("Feed Fake", item, FonteFake.PrecoBase(item) * oscilacao, null, _relogio.GetUtcNow());
            await Task.Delay(_opcoes.IntervaloDoFeed, _relogio, cancellationToken);
        }
    }
}