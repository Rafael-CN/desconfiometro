using Desconfiometro.Contracts.V1;
using Desconfiometro.Domain;
using Microsoft.EntityFrameworkCore;
using LaudoDoDominio = Desconfiometro.Domain.Laudo;

namespace Desconfiometro.Laudo;

/// <summary>
/// Consome <see cref="PrecoRegistrado"/>: grava o ponto, avalia contra o histórico do item, grava o laudo e,
/// se ele interessa ao alerta, devolve <see cref="LaudoEmitido"/>. O Wolverine confirma ponto, laudo e evento da
/// outbox na mesma transação (<c>AutoApplyTransactions</c>).
/// </summary>
public static partial class PrecoRegistradoHandler
{
    /// <summary>
    /// Só estes vereditos viram <see cref="LaudoEmitido"/>. Todo laudo é guardado no banco, mas a fila (e o
    /// alerta atrás dela) só recebe o que merece atenção: desconto (Boa, Joia, Forte) e aviso (Suspeito, Falsa).
    /// <see cref="Veredito.Normal"/> e <see cref="Veredito.SemLaudo"/> são a maioria esmagadora dos preços e não
    /// dariam alerta; publicá-los só encheria a fila. Quem quiser o histórico completo lê a tabela.
    /// </summary>
    public static bool DeveAlertar(Veredito veredito) =>
        veredito is Veredito.Boa or Veredito.Joia or Veredito.Forte or Veredito.Suspeito or Veredito.Falsa;

    public static async Task<LaudoEmitido?> Handle(
        PrecoRegistrado mensagem,
        LaudoDbContext banco,
        ILaudoEngine motor,
        TimeProvider relogio,
        ILogger<LaudoDbContext> log,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(banco);
        ArgumentNullException.ThrowIfNull(motor);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(log);

        // O agregador ainda manda ItemId vazio (o casamento de produto é outro card). Misturar tudo numa série só
        // daria laudo de lixo, então a mensagem é ignorada, com aviso, até o casamento existir.
        if (mensagem.ItemId == Guid.Empty)
        {
            AvisoItemVazio(log, mensagem.OfertaId);
            return null;
        }

        if (mensagem.Valor <= 0)
        {
            AvisoValorInvalido(log, mensagem.OfertaId, mensagem.Valor);
            return null;
        }

        // Idempotência: a mesma oferta duas vezes não duplica nem o ponto nem o laudo, nem republica o evento.
        if (await banco.Pontos.AnyAsync(p => p.OfertaId == mensagem.OfertaId, ct))
        {
            return null;
        }

        var moeda = mensagem.Moeda.ToUpperInvariant();
        banco.Pontos.Add(new PontoGuardado
        {
            OfertaId = mensagem.OfertaId,
            ItemId = mensagem.ItemId,
            Valor = mensagem.Valor,
            Moeda = moeda,
            Loja = mensagem.Loja,
            Data = mensagem.RegistradoEm,
        });

        // Histórico: os outros pontos do item, na mesma moeda, até a data deste (um preço que chega atrasado não
        // enxerga o futuro). A série ordena por data.
        var anteriores = await banco.Pontos
            .Where(p => p.ItemId == mensagem.ItemId && p.Moeda == moeda && p.OfertaId != mensagem.OfertaId && p.Data <= mensagem.RegistradoEm)
            .ToListAsync(ct);
        var historico = new SeriePreco(anteriores.Select(p => new PontoDePreco(new Preco(p.Valor, p.Moeda), p.Data, p.Loja)));
        var atual = new PontoDePreco(new Preco(mensagem.Valor, moeda), mensagem.RegistradoEm, mensagem.Loja);

        // PrecoRegistrado não traz o "de" anunciado, então o motor avalia sem ele (sem Falsa por desconto anunciado).
        LaudoDoDominio laudo = motor.Avaliar(historico, atual);

        var alertar = DeveAlertar(laudo.Veredito);
        var guardado = new LaudoGuardado
        {
            LaudoId = Guid.NewGuid(),
            OfertaId = mensagem.OfertaId,
            ItemId = mensagem.ItemId,
            Veredito = laudo.Veredito,
            PrecoAtual = laudo.PrecoAtual.Valor,
            Moeda = laudo.PrecoAtual.Moeda,
            FaixaMinima = laudo.FaixaJusta?.Minimo.Valor,
            FaixaMaxima = laudo.FaixaJusta?.Maximo.Valor,
            Desvio = laudo.Desvio,
            Motivo = laudo.Motivo,
            EmitidoEm = relogio.GetUtcNow(),
            Publicado = alertar,
        };
        banco.Laudos.Add(guardado);

        return alertar
            ? new LaudoEmitido(guardado.LaudoId, guardado.ItemId, laudo.Veredito.ToString(), laudo.Motivo, guardado.EmitidoEm)
            : null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "PrecoRegistrado {OfertaId} sem ItemId (casamento de produto pendente): ignorado.")]
    private static partial void AvisoItemVazio(ILogger log, Guid ofertaId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "PrecoRegistrado {OfertaId} com valor {Valor} que não é positivo: ignorado.")]
    private static partial void AvisoValorInvalido(ILogger log, Guid ofertaId, decimal valor);
}
