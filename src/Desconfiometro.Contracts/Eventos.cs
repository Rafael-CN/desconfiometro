namespace Desconfiometro.Contracts;

/// <summary>Um produto passou a ser acompanhado.</summary>
public sealed record ItemCadastrado(Guid ItemId, string Nome, DateTimeOffset CadastradoEm);

/// <summary>Uma oferta foi lida de uma loja.</summary>
public sealed record OfertaColetada(
    Guid OfertaId,
    string Loja,
    string Url,
    string Titulo,
    decimal Preco,
    string Moeda,
    DateTimeOffset ColetadaEm);

/// <summary>Uma oferta foi associada a um item e entrou no histórico de preços.</summary>
public sealed record PrecoRegistrado(
    Guid ItemId,
    Guid OfertaId,
    decimal Valor,
    string Moeda,
    string Loja,
    DateTimeOffset RegistradoEm);

/// <summary>Um laudo sobre a promoção de um item foi emitido.</summary>
public sealed record LaudoEmitido(
    Guid LaudoId,
    Guid ItemId,
    string Veredito,
    string Resumo,
    DateTimeOffset EmitidoEm);

/// <summary>Um alerta com o laudo chegou ao destino.</summary>
public sealed record AlertaEnviado(
    Guid AlertaId,
    Guid LaudoId,
    string Canal,
    DateTimeOffset EnviadoEm);
