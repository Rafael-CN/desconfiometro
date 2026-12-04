namespace Desconfiometro.Domain;

/// <summary>
/// Ponto de troca do motor de laudo (ADR 0004). O motor de referência é público; o de produção
/// implementa esta mesma interface em outro repositório. Implementações devem ser puras e
/// determinísticas: o mesmo histórico (em qualquer ordem) e o mesmo preço dão o mesmo laudo.
/// </summary>
public interface ILaudoEngine
{
    /// <summary>Avalia <paramref name="atual"/> contra o <paramref name="historico"/>.</summary>
    /// <param name="historico">Preços observados antes do atual; pode ser vazio ou curto.</param>
    /// <param name="atual">O preço que está sendo avaliado.</param>
    /// <param name="precoAnunciadoDe">O "de" que a loja anuncia (o preço riscado), se houver.</param>
    /// <exception cref="ArgumentException">Moedas do histórico e do preço atual não batem.</exception>
    Laudo Avaliar(SeriePreco historico, PontoDePreco atual, decimal? precoAnunciadoDe = null);
}
