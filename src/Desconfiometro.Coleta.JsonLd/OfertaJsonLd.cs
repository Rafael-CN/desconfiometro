namespace Desconfiometro.Coleta.JsonLd;

/// <summary>Disponibilidade declarada em <c>Offer.availability</c> (schema.org/ItemAvailability).</summary>
public enum Disponibilidade
{
    NaoInformada = 0,
    EmEstoque = 1,
    ForaDeEstoque = 2,
    SobEncomenda = 3,
}

/// <summary>O que o parser lê de um Product/Offer da página, antes de virar <see cref="OfertaBruta"/>.</summary>
public sealed record OfertaJsonLd(
    string Nome,
    decimal Preco,
    string Moeda,
    Disponibilidade Disponibilidade,
    decimal? PrecoDe = null,
    string? Ean = null,
    string? Sku = null);
