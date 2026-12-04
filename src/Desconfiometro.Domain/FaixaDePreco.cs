namespace Desconfiometro.Domain;

/// <summary>Faixa de preço justo: de <see cref="Minimo"/> a <see cref="Maximo"/>, inclusive.</summary>
public sealed record FaixaDePreco
{
    public Preco Minimo { get; }

    public Preco Maximo { get; }

    public FaixaDePreco(Preco minimo, Preco maximo)
    {
        if (minimo.Moeda != maximo.Moeda)
        {
            throw new ArgumentException("Mínimo e máximo precisam estar na mesma moeda.", nameof(maximo));
        }

        if (minimo.Valor > maximo.Valor)
        {
            throw new ArgumentOutOfRangeException(nameof(minimo), "O mínimo não pode passar do máximo.");
        }

        Minimo = minimo;
        Maximo = maximo;
    }

    public bool Contem(Preco preco) =>
        preco.Moeda == Minimo.Moeda && preco.Valor >= Minimo.Valor && preco.Valor <= Maximo.Valor;
}
