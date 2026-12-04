using System.Globalization;
using Desconfiometro.Domain;
using LaudoDoDominio = Desconfiometro.Domain.Laudo;

namespace Desconfiometro.Laudo.Referencia;

/// <summary>
/// Motor de laudo de referência (ADR 0004): mediana simples do histórico e faixas fixas.
/// <para>
/// Todos os limites abaixo são valores didáticos de referência: servem para o repositório público
/// funcionar e para ter um piso de comparação, e não são o ajuste do motor de produção.
/// </para>
/// <para>
/// Regras, na ordem em que valem: (1) histórico com menos de <see cref="MinimoDePontos"/> pontos
/// dá <see cref="Veredito.SemLaudo"/>; (2) desvio de <see cref="LimiteSuspeito"/> ou mais abaixo da mediana
/// dá <see cref="Veredito.Suspeito"/>; (3) "de" anunciado cujo desconto passa o desconto real em
/// <see cref="FolgaDoDescontoAnunciado"/> ou mais (e o desconto anunciado é de pelo menos
/// <see cref="DescontoAnunciadoMinimo"/>) dá <see cref="Veredito.Falsa"/>; (4) as faixas de desvio
/// <see cref="LimiteBoa"/>, <see cref="LimiteJoia"/> e <see cref="LimiteForte"/> dão Boa, Joia e Forte;
/// (5) o resto é <see cref="Veredito.Normal"/>.
/// </para>
/// <para>
/// O preço justo é a faixa de mediana ± <see cref="MargemDaFaixaJusta"/>. A mediana não se deixa levar
/// por um outlier isolado, nem por alguns dias de preço inflado ou de preço de parcela.
/// </para>
/// </summary>
public sealed class MotorDeReferencia : ILaudoEngine
{
    /// <summary>Menos pontos que isso no histórico: sem laudo.</summary>
    public const int MinimoDePontos = 10;

    /// <summary>A faixa justa vai de mediana × (1 − margem) a mediana × (1 + margem): 10%.</summary>
    public const decimal MargemDaFaixaJusta = 0.10m;

    /// <summary>Desvio de −10% ou menos (e mais que −20%): Boa.</summary>
    public const decimal LimiteBoa = -0.10m;

    /// <summary>Desvio de −20% ou menos (e mais que −30%): Joia.</summary>
    public const decimal LimiteJoia = -0.20m;

    /// <summary>Desvio de −30% ou menos (e mais que −50%): Forte.</summary>
    public const decimal LimiteForte = -0.30m;

    /// <summary>Desvio de −50% ou menos: baixo demais para ser crível, Suspeito.</summary>
    public const decimal LimiteSuspeito = -0.50m;

    /// <summary>Só desconfia do "de" quando o desconto anunciado é de pelo menos 15%.</summary>
    public const decimal DescontoAnunciadoMinimo = 0.15m;

    /// <summary>E quando ele passa o desconto real em pelo menos 15 pontos percentuais.</summary>
    public const decimal FolgaDoDescontoAnunciado = 0.15m;

    public LaudoDoDominio Avaliar(SeriePreco historico, PontoDePreco atual, decimal? precoAnunciadoDe = null)
    {
        ArgumentNullException.ThrowIfNull(historico);
        ArgumentNullException.ThrowIfNull(atual);
        if (precoAnunciadoDe is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(precoAnunciadoDe), "O preço anunciado precisa ser maior que zero.");
        }

        var moeda = atual.Valor.Moeda;
        if (historico.Moeda is not null && historico.Moeda != moeda)
        {
            throw new ArgumentException("O histórico e o preço atual precisam estar na mesma moeda.", nameof(historico));
        }

        if (historico.Count < MinimoDePontos)
        {
            return LaudoDoDominio.SemLaudo(
                atual.Valor,
                $"Histórico de {historico.Count} pontos; preciso de pelo menos {MinimoDePontos} para opinar.");
        }

        var mediana = Mediana(historico.Select(p => p.Valor.Valor));
        var desvio = (atual.Valor.Valor - mediana) / mediana;
        var faixa = new FaixaDePreco(
            new Preco(Math.Round(mediana * (1 - MargemDaFaixaJusta), 2), moeda),
            new Preco(Math.Round(mediana * (1 + MargemDaFaixaJusta), 2), moeda));
        var medianaTexto = Dinheiro(mediana, moeda);

        LaudoDoDominio Emitir(Veredito veredito, string motivo) => new(veredito, atual.Valor, faixa, desvio, motivo);

        if (desvio <= LimiteSuspeito)
        {
            return Emitir(
                Veredito.Suspeito,
                $"{Percentual(-desvio)} abaixo da mediana de {medianaTexto}: baixo demais para ser crível.");
        }

        if (precoAnunciadoDe is { } de && de > atual.Valor.Valor)
        {
            var descontoAnunciado = (de - atual.Valor.Valor) / de;
            var descontoReal = -desvio;
            if (descontoAnunciado >= DescontoAnunciadoMinimo
                && descontoAnunciado - descontoReal >= FolgaDoDescontoAnunciado)
            {
                return Emitir(
                    Veredito.Falsa,
                    $"Anuncia {Percentual(descontoAnunciado)} de desconto, mas contra a mediana de {medianaTexto} o desconto real é {Percentual(Math.Max(descontoReal, 0m))}.");
            }
        }

        if (desvio <= LimiteForte)
        {
            return Emitir(Veredito.Forte, $"{Percentual(-desvio)} abaixo da mediana de {medianaTexto}.");
        }

        if (desvio <= LimiteJoia)
        {
            return Emitir(Veredito.Joia, $"{Percentual(-desvio)} abaixo da mediana de {medianaTexto}.");
        }

        if (desvio <= LimiteBoa)
        {
            return Emitir(Veredito.Boa, $"{Percentual(-desvio)} abaixo da mediana de {medianaTexto}.");
        }

        var motivoNormal = desvio > 0
            ? $"{Percentual(desvio)} acima da mediana de {medianaTexto}."
            : $"Perto da mediana de {medianaTexto}.";
        return Emitir(Veredito.Normal, motivoNormal);
    }

    /// <summary>Mediana; em quantidade par, a média dos dois do meio.</summary>
    internal static decimal Mediana(IEnumerable<decimal> valores)
    {
        var ordenados = valores.Order().ToArray();
        var meio = ordenados.Length / 2;
        return ordenados.Length % 2 == 1 ? ordenados[meio] : (ordenados[meio - 1] + ordenados[meio]) / 2m;
    }

    private static string Percentual(decimal fracao) =>
        Math.Round(fracao * 100m, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + "%";

    // Formato brasileiro (R$ 1.234,56) montado à mão: a solução roda com InvariantGlobalization.
    private static string Dinheiro(decimal valor, string moeda)
    {
        var numero = Math.Round(valor, 2, MidpointRounding.AwayFromZero)
            .ToString("#,0.00", CultureInfo.InvariantCulture)
            .Replace(',', '_').Replace('.', ',').Replace('_', '.');
        return (moeda == "BRL" ? "R$" : moeda) + " " + numero;
    }
}
