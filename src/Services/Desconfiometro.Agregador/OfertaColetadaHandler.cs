using Desconfiometro.Contracts.V1;
using Microsoft.EntityFrameworkCore;

namespace Desconfiometro.Agregador;

/// <summary>
/// Consome <see cref="OfertaColetada"/>, grava a oferta e devolve <see cref="PrecoRegistrado"/>. O Wolverine
/// confirma a gravação e o evento da outbox na mesma transação (<c>AutoApplyTransactions</c>).
/// </summary>
public static class OfertaColetadaHandler
{
    public static async Task<PrecoRegistrado?> Handle(OfertaColetada mensagem, AgregadorDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(banco);
        ArgumentNullException.ThrowIfNull(relogio);

        // Idempotência: a mesma oferta duas vezes grava uma vez e não publica de novo.
        if (await banco.OfertasRecebidas.AnyAsync(o => o.OfertaId == mensagem.OfertaId, ct))
        {
            return null;
        }

        var agora = relogio.GetUtcNow();
        banco.OfertasRecebidas.Add(new OfertaRecebida
        {
            OfertaId = mensagem.OfertaId,
            Loja = mensagem.Loja,
            Url = mensagem.Url,
            Titulo = mensagem.Titulo,
            Preco = mensagem.Preco,
            Moeda = mensagem.Moeda,
            ColetadaEm = mensagem.ColetadaEm,
            PrecoDe = mensagem.PrecoDe,
            Ean = mensagem.Ean,
            Sku = mensagem.Sku,
            RecebidaEm = agora,
        });

        // Sem casamento de produto ainda (outro card): ItemId vazio.
        return new PrecoRegistrado(Guid.Empty, mensagem.OfertaId, mensagem.Preco, mensagem.Moeda, mensagem.Loja, agora, mensagem.PrecoDe);
    }
}
