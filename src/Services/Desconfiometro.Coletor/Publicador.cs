using Desconfiometro.Coleta;
using Desconfiometro.Contracts.V1;
using Wolverine;

namespace Desconfiometro.Coletor;

/// <summary>Publica ofertas coletadas. Existe para o laço de coleta ser testável sem broker.</summary>
public interface IPublicadorDeOfertas
{
    Task PublicarAsync(OfertaColetada oferta, CancellationToken cancellationToken);
}

/// <summary>Publica pelo Wolverine, na exchange do evento, com outbox.</summary>
public sealed class PublicadorWolverine(IServiceScopeFactory escopos) : IPublicadorDeOfertas
{
    public async Task PublicarAsync(OfertaColetada oferta, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // IMessageBus é scoped; o publicador é singleton (usado pelo BackgroundService), então abre um escopo por envio.
        await using var escopo = escopos.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(oferta);
    }
}

public static class OfertaMapeamento
{
    /// <summary>
    /// Converte a oferta bruta no evento. Cada coleta gera um <c>OfertaId</c> novo (a idempotência do Agregador
    /// protege de reentrega, não de coletas repetidas). EAN, SKU e preço "de" seguem como campos opcionais.
    /// </summary>
    public static OfertaColetada ParaEvento(OfertaBruta oferta)
    {
        ArgumentNullException.ThrowIfNull(oferta);
        return new OfertaColetada(
            Guid.CreateVersion7(),
            oferta.Loja,
            oferta.Url.AbsoluteUri,
            oferta.Titulo,
            oferta.Preco,
            oferta.Moeda,
            oferta.ColetadaEm,
            oferta.PrecoDe,
            oferta.Ean,
            oferta.Sku);
    }
}