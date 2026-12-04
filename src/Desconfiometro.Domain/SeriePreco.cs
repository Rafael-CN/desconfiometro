using System.Collections;

namespace Desconfiometro.Domain;

/// <summary>
/// Histórico de preços de um produto: pontos em ordem cronológica, todos na mesma moeda.
/// Pode ser vazia (um produto sem histórico ainda).
/// </summary>
public sealed class SeriePreco : IReadOnlyList<PontoDePreco>
{
    private readonly PontoDePreco[] _pontos;

    /// <param name="pontos">Pontos em qualquer ordem; a série os ordena por data (estável).</param>
    /// <exception cref="ArgumentException">Há ponto nulo ou moedas diferentes.</exception>
    public SeriePreco(IEnumerable<PontoDePreco> pontos)
    {
        ArgumentNullException.ThrowIfNull(pontos);
        var lista = pontos.ToArray();
        if (lista.Any(p => p is null))
        {
            throw new ArgumentException("A série não aceita ponto nulo.", nameof(pontos));
        }

        if (lista.Select(p => p.Valor.Moeda).Distinct().Count() > 1)
        {
            throw new ArgumentException("Todos os pontos da série precisam estar na mesma moeda.", nameof(pontos));
        }

        _pontos = [.. lista.OrderBy(p => p.Data)];
    }

    public static SeriePreco Vazia { get; } = new([]);

    public int Count => _pontos.Length;

    public PontoDePreco this[int index] => _pontos[index];

    /// <summary>Moeda da série, ou nulo se estiver vazia.</summary>
    public string? Moeda => _pontos.Length == 0 ? null : _pontos[0].Valor.Moeda;

    public IEnumerator<PontoDePreco> GetEnumerator() => ((IEnumerable<PontoDePreco>)_pontos).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
