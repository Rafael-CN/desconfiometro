using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Desconfiometro.Coletor.Catalogo;

/// <summary>
/// Calcula quando roda a próxima coleta do catálogo. É função pura do relógio e da configuração, o que garante o teto
/// diário sem estado: cada dia local tem no máximo um disparo por horário configurado (e a configuração aceita no
/// máximo dois). A variação de cada disparo é sorteada de forma determinística a partir do dia e do horário, então
/// um serviço reiniciado no meio do dia chega ao mesmo instante e não ganha um disparo extra.
/// </summary>
public static class AgendaDeColeta
{
    /// <summary>O primeiro disparo estritamente depois de <paramref name="agora"/>.</summary>
    public static DateTimeOffset Proxima(DateTimeOffset agora, ColetaDoCatalogoOptions opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        var hoje = DiaLocal(agora, opcoes);
        for (var d = -1; d <= 2; d++)
        {
            var dia = hoje.AddDays(d);
            var proxima = Disparos(dia, opcoes).Where(t => t > agora).Order().FirstOrDefault();
            if (proxima != default)
            {
                return proxima;
            }
        }

        throw new InvalidOperationException("Agenda sem horários.");
    }

    /// <summary>Os disparos de um dia local, em UTC.</summary>
    public static IEnumerable<DateTimeOffset> Disparos(DateOnly dia, ColetaDoCatalogoOptions opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        foreach (var horario in opcoes.Horarios.Distinct().Take(ColetaDoCatalogoOptions.MaximoPorDia))
        {
            var local = new DateTimeOffset(dia.ToDateTime(horario), opcoes.DiferencaUtc);
            yield return (local + Variacao(dia, horario, opcoes.VariacaoMaxima)).ToUniversalTime();
        }
    }

    public static DateOnly DiaLocal(DateTimeOffset instante, ColetaDoCatalogoOptions opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        return DateOnly.FromDateTime(instante.ToOffset(opcoes.DiferencaUtc).DateTime);
    }

    private static TimeSpan Variacao(DateOnly dia, TimeOnly horario, TimeSpan maxima)
    {
        if (maxima <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        var semente = string.Create(CultureInfo.InvariantCulture, $"{dia:yyyy-MM-dd}|{horario:HH\\:mm}");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(semente));
        var fracao = BinaryPrimitives.ReadUInt64LittleEndian(hash) / (double)ulong.MaxValue;
        return TimeSpan.FromTicks((long)(maxima.Ticks * fracao));
    }
}
