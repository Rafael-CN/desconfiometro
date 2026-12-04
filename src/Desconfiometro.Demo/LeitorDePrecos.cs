using System.Globalization;

namespace Desconfiometro.Demo;

/// <summary>
/// Lê preços digitados ou colados no formato brasileiro ("1.234,56", "R$ 899,90") ou com ponto decimal ("899.90").
/// </summary>
internal static class LeitorDePrecos
{
    private static readonly char[] Separadores = ['\n', '\r', '\t', ';', ' '];

    /// <summary>Lê uma lista de preços separados por linha, espaço ou ponto e vírgula.</summary>
    /// <returns>Os preços na ordem em que vieram, ou a mensagem do primeiro que não deu para ler.</returns>
    public static (IReadOnlyList<decimal> Precos, string? Erro) LerLista(string? texto)
    {
        var limpo = (texto ?? string.Empty).Replace("R$", " ", StringComparison.OrdinalIgnoreCase);
        var precos = new List<decimal>();
        foreach (var parte in limpo.Split(Separadores, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!TryLer(parte, out var preco))
            {
                return ([], $"Não entendi \"{parte}\" como preço.");
            }

            precos.Add(preco);
        }

        return (precos, null);
    }

    /// <summary>Lê um preço só. Aceita "R$", milhar com ponto e centavos com vírgula.</summary>
    public static bool TryLer(string? texto, out decimal preco)
    {
        preco = 0m;
        var s = (texto ?? string.Empty).Replace("R$", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        if (s.Length == 0)
        {
            return false;
        }

        if (s.Contains(',', StringComparison.Ordinal))
        {
            // Formato brasileiro: ponto é milhar, vírgula é decimal.
            s = s.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.');
        }
        else if (s.Count(c => c == '.') > 1 || PareceMilhar(s))
        {
            s = s.Replace(".", string.Empty, StringComparison.Ordinal);
        }

        return decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out preco) && preco > 0m;
    }

    // "1.299" é mil duzentos e noventa e nove, não um real e trinta centavos.
    private static bool PareceMilhar(string s)
    {
        var ponto = s.IndexOf('.', StringComparison.Ordinal);
        return ponto > 0 && s.Length - ponto - 1 == 3;
    }
}
