namespace Desconfiometro.Domain;

/// <summary>Valor monetário não negativo, em uma moeda ISO 4217.</summary>
public readonly record struct Preco
{
    public decimal Valor { get; }

    public string Moeda { get; }

    public Preco(decimal valor, string moeda = "BRL")
    {
        ArgumentOutOfRangeException.ThrowIfNegative(valor);
        ArgumentException.ThrowIfNullOrWhiteSpace(moeda);
        Valor = valor;
        Moeda = moeda.ToUpperInvariant();
    }

    /// <summary>Desconto percentual de <paramref name="atual"/> em relação a este preço.</summary>
    public decimal DescontoPara(Preco atual)
    {
        if (atual.Moeda != Moeda)
        {
            throw new InvalidOperationException("Moedas diferentes não são comparáveis.");
        }

        return Valor == 0 ? 0 : (Valor - atual.Valor) / Valor * 100m;
    }
}
