using Desconfiometro.Domain;

namespace Desconfiometro.Sinteticos;

/// <summary>Cenários nomeados de séries de preço sintéticas.</summary>
public enum Cenario
{
    /// <summary>Preço parado, com ruído de poucos por cento.</summary>
    Estavel,

    /// <summary>Oscila de forma suave em ciclos de 30 dias.</summary>
    Sazonal,

    /// <summary>O preço sobe semanas antes e a loja "desconta" de volta ao nível de sempre.</summary>
    BlackFridayFalsa,

    /// <summary>O preço cai de verdade para um novo patamar e fica lá.</summary>
    QuedaReal,

    /// <summary>Estável, com um único ponto absurdamente baixo no histórico.</summary>
    OutlierIsolado,

    /// <summary>Estável, com alguns dias seguidos no meio registrando o valor da parcela, não do produto.</summary>
    PrecoDeParcelaNoMeio,
}

/// <summary>Um cenário pronto para o motor: histórico, preço atual e o "de" anunciado, se houver.</summary>
public sealed record SerieGerada(
    Cenario Cenario,
    SeriePreco Historico,
    PontoDePreco Atual,
    decimal? PrecoAnunciadoDe);

/// <summary>
/// Gera séries de preço sintéticas, reproduzíveis por semente: a mesma entrada dá sempre a mesma saída.
/// Não há dado coletado aqui; é tudo fabricado para teste e demonstração.
/// </summary>
public static class GeradorDeSeries
{
    /// <summary>Primeiro dia de toda série gerada (fixo, para a saída não depender do relógio).</summary>
    public static readonly DateTimeOffset Inicio = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] Lojas = ["loja-azul", "loja-verde", "loja-cinza"];

    /// <param name="cenario">O cenário nomeado.</param>
    /// <param name="semente">Semente do sorteio.</param>
    /// <param name="dias">Dias de histórico (um ponto por dia); no mínimo 30.</param>
    /// <param name="precoBase">Preço típico do produto, maior que zero.</param>
    public static SerieGerada Gerar(Cenario cenario, int semente, int dias = 90, decimal precoBase = 1000m)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dias, 30);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(precoBase, 0m);
        if (!Enum.IsDefined(cenario))
        {
            throw new ArgumentOutOfRangeException(nameof(cenario));
        }

        var rng = new Random(semente);
        decimal Ruido(double amplitude) => (decimal)((rng.NextDouble() * 2 - 1) * amplitude);

        var valores = new decimal[dias];
        decimal atual;
        decimal? anunciadoDe = null;

        switch (cenario)
        {
            case Cenario.Estavel:
                Preencher(valores, d => precoBase * (1 + Ruido(0.02)));
                atual = precoBase * (1 + Ruido(0.02));
                break;

            case Cenario.Sazonal:
                Preencher(valores, d => precoBase * (1 + Onda(d) + Ruido(0.01)));
                atual = precoBase * (1 + Onda(dias) + Ruido(0.01));
                break;

            case Cenario.BlackFridayFalsa:
                // 2/3 do histórico no preço de sempre, 1/3 inflado em ~40%; hoje volta ao normal e anuncia o "de" inflado.
                var viradaAlta = dias * 2 / 3;
                Preencher(valores, d => precoBase * (d < viradaAlta ? 1 : 1.4m) * (1 + Ruido(0.015)));
                atual = precoBase * (1 + Ruido(0.015));
                anunciadoDe = Arredondar(precoBase * 1.4m);
                break;

            case Cenario.QuedaReal:
                // 2/3 no patamar antigo, depois um novo patamar ~25% abaixo; hoje está nele.
                var viradaBaixa = dias * 2 / 3;
                Preencher(valores, d => precoBase * (d < viradaBaixa ? 1 : 0.75m) * (1 + Ruido(0.015)));
                atual = precoBase * 0.75m * (1 + Ruido(0.015));
                break;

            case Cenario.OutlierIsolado:
                Preencher(valores, d => precoBase * (1 + Ruido(0.02)));
                valores[rng.Next(dias)] = precoBase * 0.1m;
                atual = precoBase * (1 + Ruido(0.02));
                break;

            default:
                Preencher(valores, d => precoBase * (1 + Ruido(0.02)));
                var meio = dias / 2;
                for (var i = meio; i < meio + 3 && i < dias; i++)
                {
                    valores[i] = precoBase / 12m; // uma parcela de 12x, não o preço do produto
                }

                atual = precoBase * (1 + Ruido(0.02));
                break;
        }

        var pontos = valores.Select((v, d) => Ponto(v, d, rng));
        var historico = new SeriePreco(pontos);
        return new SerieGerada(cenario, historico, Ponto(atual, dias, rng), anunciadoDe);
    }

    private static decimal Onda(int dia) => 0.1m * (decimal)Math.Sin(2 * Math.PI * dia / 30.0);

    private static void Preencher(decimal[] valores, Func<int, decimal> f)
    {
        for (var d = 0; d < valores.Length; d++)
        {
            valores[d] = f(d);
        }
    }

    private static decimal Arredondar(decimal v) => Math.Round(v, 2, MidpointRounding.ToEven);

    private static PontoDePreco Ponto(decimal valor, int dia, Random rng) =>
        new(new Preco(Arredondar(valor)), Inicio.AddDays(dia), Lojas[rng.Next(Lojas.Length)]);
}
