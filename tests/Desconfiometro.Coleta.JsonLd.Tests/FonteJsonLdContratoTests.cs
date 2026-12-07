using System.Net;
using Desconfiometro.Coleta.Contrato;

namespace Desconfiometro.Coleta.JsonLd.Tests;

public sealed class FonteJsonLdContratoTests : ContratoDeFonteDeItem
{
    private static readonly FonteJsonLdOpcoes SemEspera = new() { EsperaInicial = TimeSpan.Zero };

    protected override ItemMonitorado ItemConhecido { get; } =
        new(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "Fone Bluetooth Alfa X1", new Uri("https://loja-a.example/p/alfa-x1"));

    protected override IItemPriceSource CriarFonte() =>
        new FonteJsonLd(new HttpClient(new HandlerFalso((_, _) => HandlerFalso.Html(Fixtures.Ler("loja-a")))), SemEspera);

    protected override IItemPriceSource CriarFonteComFalha(FalhaDaFonte falha)
    {
        var status = falha switch
        {
            FalhaDaFonte.FonteIndisponivel => HttpStatusCode.ServiceUnavailable,
            FalhaDaFonte.ItemIndisponivel => HttpStatusCode.NotFound,
            _ => HttpStatusCode.Forbidden,
        };
        return new FonteJsonLd(new HttpClient(new HandlerFalso((_, _) => HandlerFalso.Status(status))), SemEspera);
    }
}
