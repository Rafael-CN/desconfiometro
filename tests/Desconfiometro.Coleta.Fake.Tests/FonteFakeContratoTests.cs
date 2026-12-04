using Desconfiometro.Coleta.Contrato;

namespace Desconfiometro.Coleta.Fake.Tests;

/// <summary>A FonteFake passa na suite de contrato de fontes por item.</summary>
public sealed class FonteFakeContratoTests : ContratoDeFonteDeItem
{
    protected override ItemMonitorado ItemConhecido { get; } =
        new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), "Produto de teste", Ean: "7890000000017");

    protected override IItemPriceSource CriarFonte() => new FonteFake();

    protected override IItemPriceSource CriarFonteComFalha(FalhaDaFonte falha) =>
        new FonteFake(new FonteFakeOpcoes { FalhaSimulada = falha });
}

/// <summary>A FonteFakeFeed passa na suite de contrato de fontes de feed.</summary>
public sealed class FonteFakeFeedContratoTests : ContratoDeFonteDeFeed
{
    protected override IFeedPriceSource CriarFonte() =>
        new FonteFakeFeed(new FonteFakeOpcoes { IntervaloDoFeed = TimeSpan.FromMilliseconds(10) });

    protected override IFeedPriceSource CriarFonteComFalha(FalhaDaFonte falha) =>
        new FonteFakeFeed(new FonteFakeOpcoes { FalhaSimulada = falha });
}