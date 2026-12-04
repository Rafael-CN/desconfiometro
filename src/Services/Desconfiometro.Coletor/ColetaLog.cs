using Desconfiometro.Coleta;

namespace Desconfiometro.Coletor;

internal static partial class ColetaLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Coletor iniciado: {Fontes} fonte(s) [{Ids}], {Itens} item(ns), intervalo {Intervalo}.")]
    public static partial void Iniciado(this ILogger log, int fontes, string ids, int itens, TimeSpan intervalo);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fonte {Fonte} falhou no item {Item}: {Falha} {Detalhe}")]
    public static partial void FalhaNoItem(this ILogger log, string fonte, Guid item, FalhaDaFonte? falha, string? detalhe);

    [LoggerMessage(Level = LogLevel.Error, Message = "Fonte {Fonte} lançou exceção inesperada no item {Item}.")]
    public static partial void ExcecaoNoItem(this ILogger log, Exception ex, string fonte, Guid item);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Feed {Fonte} falhou ({Falha}). Religa em {Espera}.")]
    public static partial void FeedFalhou(this ILogger log, Exception ex, string fonte, FalhaDaFonte falha, TimeSpan espera);

    [LoggerMessage(Level = LogLevel.Error, Message = "Feed {Fonte} lançou exceção inesperada. Religa em {Espera}.")]
    public static partial void FeedExcecao(this ILogger log, Exception ex, string fonte, TimeSpan espera);

    [LoggerMessage(Level = LogLevel.Information, Message = "Oferta publicada: fonte {Fonte}, loja {Loja}, {Preco} {Moeda}.")]
    public static partial void OfertaPublicada(this ILogger log, string fonte, string loja, decimal preco, string moeda);
}