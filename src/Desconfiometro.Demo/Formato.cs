using System.Globalization;

namespace Desconfiometro.Demo;

/// <summary>Formatação em pt-BR sem depender de dados de cultura (a solução roda com InvariantGlobalization).</summary>
internal static class Formato
{
    /// <summary>R$ 1.234,56</summary>
    public static string Dinheiro(decimal valor)
    {
        var texto = Math.Round(valor, 2, MidpointRounding.AwayFromZero).ToString("#,0.00", CultureInfo.InvariantCulture);
        return "R$ " + texto.Replace(',', '_').Replace('.', ',').Replace('_', '.');
    }

    /// <summary>Desvio como fração (−0,25) vira texto com sinal ("−25%").</summary>
    public static string Desvio(decimal fracao)
    {
        var pontos = Math.Round(fracao * 100m, 0, MidpointRounding.AwayFromZero);
        var numero = Math.Abs(pontos).ToString("0", CultureInfo.InvariantCulture);
        return pontos switch
        {
            < 0 => "−" + numero + "%",
            > 0 => "+" + numero + "%",
            _ => "0%",
        };
    }

    /// <summary>Número com ponto como separador decimal, para atributos de SVG.</summary>
    public static string Svg(double valor) => valor.ToString("0.#", CultureInfo.InvariantCulture);
}
