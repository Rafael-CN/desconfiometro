namespace Desconfiometro.Coleta.Contrato;

/// <summary>Uma fonte violou o contrato de <see cref="IPriceSource"/>. A mensagem lista cada violação.</summary>
public sealed class ContratoVioladoException : Exception
{
    public ContratoVioladoException(string message) : base(message)
    {
    }

    public ContratoVioladoException(string message, Exception innerException) : base(message, innerException)
    {
    }

    internal static ContratoVioladoException De(string fonte, IEnumerable<string> violacoes) =>
        new($"Fonte '{fonte}' viola o contrato: " + string.Join(" | ", violacoes));
}