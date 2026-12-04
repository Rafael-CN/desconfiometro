namespace Desconfiometro.Domain;

/// <summary>Um preço observado numa loja em um instante.</summary>
public sealed record PontoDePreco
{
    public Preco Valor { get; }

    public DateTimeOffset Data { get; }

    public string Loja { get; }

    public PontoDePreco(Preco valor, DateTimeOffset data, string loja)
    {
        if (valor.Valor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(valor), "O preço observado precisa ser maior que zero.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(loja);
        Valor = valor;
        Data = data;
        Loja = loja.Trim();
    }
}
