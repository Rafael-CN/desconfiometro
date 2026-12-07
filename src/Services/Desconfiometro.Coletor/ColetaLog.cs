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

    [LoggerMessage(Level = LogLevel.Information, Message = "Catálogo carregado: {Produtos} produto(s) de {Lojas} loja(s).")]
    public static partial void CatalogoCarregado(this ILogger log, int produtos, int lojas);

    [LoggerMessage(Level = LogLevel.Information, Message = "Próxima coleta do catálogo em {Quando:O}.")]
    public static partial void ProximaColeta(this ILogger log, DateTimeOffset quando);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Coleta do catálogo pulada: o dia {Dia} já teve {Feitas} rodada(s).")]
    public static partial void TetoDiario(this ILogger log, DateOnly dia, int feitas);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rodada do catálogo: {Coletados} coletado(s), {Falhas} falha(s), {Pulados} pulado(s) por bloqueio.")]
    public static partial void RodadaConcluida(this ILogger log, int coletados, int falhas, int pulados);
}