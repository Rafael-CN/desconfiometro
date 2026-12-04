namespace Desconfiometro.Coleta;

/// <summary>
/// Uma fonte de preços. É só a identidade: o que a fonte sabe fazer vem das interfaces de capacidade
/// <see cref="IItemPriceSource"/> (coleta por item cadastrado) e <see cref="IFeedPriceSource"/> (fluxo contínuo de ofertas).
/// Uma fonte implementa uma ou as duas, e nunca precisa implementar o que não faz. Quem registra a fonte na injeção
/// de dependência a registra como <see cref="IPriceSource"/>; o Coletor descobre as capacidades pelo tipo.
/// </summary>
public interface IPriceSource
{
    /// <summary>
    /// Identificador estável da fonte (ex.: <c>fake</c>). Minúsculo, sem espaços, nunca muda entre versões: é
    /// chave de configuração e de telemetria.
    /// </summary>
    string Id { get; }
}

/// <summary>Fonte consultada por item: o Coletor pergunta o preço de um <see cref="ItemMonitorado"/>.</summary>
public interface IItemPriceSource : IPriceSource
{
    /// <summary>
    /// Coleta as ofertas atuais do item. Falhas esperadas (fonte fora, item sumiu, bloqueio) voltam em
    /// <see cref="ResultadoColeta.Falha"/>, sem exceção. O cancelamento lança <see cref="OperationCanceledException"/>.
    /// </summary>
    ValueTask<ResultadoColeta> ColetarAsync(ItemMonitorado item, CancellationToken cancellationToken);
}

/// <summary>Fonte de feed: emite ofertas continuamente, sem saber de itens cadastrados.</summary>
public interface IFeedPriceSource : IPriceSource
{
    /// <summary>
    /// Fluxo de ofertas, que dura até o cancelamento. Falhas esperadas saem como <see cref="FonteException"/>
    /// (um fluxo não tem como devolver um resultado no meio). O cancelamento encerra o fluxo com
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    IAsyncEnumerable<OfertaBruta> OfertasAsync(CancellationToken cancellationToken);
}