namespace Desconfiometro.Domain;

/// <summary>O laudo: preço justo (faixa), desvio, veredito e o motivo em uma linha.</summary>
public sealed record Laudo
{
    public Veredito Veredito { get; }

    public Preco PrecoAtual { get; }

    /// <summary>Faixa de preço justo; nula quando o veredito é <see cref="Veredito.SemLaudo"/>.</summary>
    public FaixaDePreco? FaixaJusta { get; }

    /// <summary>
    /// Desvio do preço atual em relação ao preço típico, como fração:
    /// -0,25 é 25% abaixo; 0,10 é 10% acima. Zero quando não há laudo.
    /// </summary>
    public decimal Desvio { get; }

    /// <summary>Explicação numa linha, em pt-BR.</summary>
    public string Motivo { get; }

    public Laudo(Veredito veredito, Preco precoAtual, FaixaDePreco? faixaJusta, decimal desvio, string motivo)
    {
        if (!Enum.IsDefined(veredito))
        {
            throw new ArgumentOutOfRangeException(nameof(veredito));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);
        if (motivo.Contains('\n', StringComparison.Ordinal) || motivo.Contains('\r', StringComparison.Ordinal))
        {
            throw new ArgumentException("O motivo cabe em uma linha.", nameof(motivo));
        }

        if (veredito == Veredito.SemLaudo)
        {
            if (faixaJusta is not null || desvio != 0)
            {
                throw new ArgumentException("Sem laudo não tem faixa nem desvio.", nameof(veredito));
            }
        }
        else if (faixaJusta is null)
        {
            throw new ArgumentNullException(nameof(faixaJusta), "Todo veredito, exceto SemLaudo, traz a faixa justa.");
        }
        else if (faixaJusta.Minimo.Moeda != precoAtual.Moeda)
        {
            throw new ArgumentException("A faixa e o preço atual precisam estar na mesma moeda.", nameof(faixaJusta));
        }

        Veredito = veredito;
        PrecoAtual = precoAtual;
        FaixaJusta = faixaJusta;
        Desvio = desvio;
        Motivo = motivo.Trim();
    }

    public static Laudo SemLaudo(Preco precoAtual, string motivo) =>
        new(Veredito.SemLaudo, precoAtual, null, 0m, motivo);
}
