namespace Desconfiometro.Contracts.V1;

// Versão 1 dos eventos. Mudança incompatível: novo namespace V2 e novo [Evento] com versão 2.
// Campo opcional novo no fim do record (default null) é compatível e fica na v1: o JSON antigo ainda lê e o
// consumidor antigo ignora o campo extra (D-033, D-034).

/// <summary>Um produto passou a ser acompanhado.</summary>
[Evento("item-cadastrado", 1)]
public sealed record ItemCadastrado(Guid ItemId, string Nome, DateTimeOffset CadastradoEm);

/// <summary>Uma oferta foi lida de uma loja.</summary>
[Evento("oferta-coletada", 1)]
public sealed record OfertaColetada(
    Guid OfertaId,
    string Loja,
    string Url,
    string Titulo,
    decimal Preco,
    string Moeda,
    DateTimeOffset ColetadaEm,
    decimal? PrecoDe = null,
    string? Ean = null,
    string? Sku = null);

/// <summary>Uma oferta foi associada a um item e entrou no histórico de preços.</summary>
[Evento("preco-registrado", 1)]
public sealed record PrecoRegistrado(
    Guid ItemId,
    Guid OfertaId,
    decimal Valor,
    string Moeda,
    string Loja,
    DateTimeOffset RegistradoEm,
    decimal? PrecoDe = null);

/// <summary>Um laudo sobre a promoção de um item foi emitido.</summary>
[Evento("laudo-emitido", 1)]
public sealed record LaudoEmitido(
    Guid LaudoId,
    Guid ItemId,
    string Veredito,
    string Resumo,
    DateTimeOffset EmitidoEm);

/// <summary>Um alerta com o laudo chegou ao destino.</summary>
[Evento("alerta-enviado", 1)]
public sealed record AlertaEnviado(
    Guid AlertaId,
    Guid LaudoId,
    string Canal,
    DateTimeOffset EnviadoEm);
