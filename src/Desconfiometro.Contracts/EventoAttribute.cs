namespace Desconfiometro.Contracts;

/// <summary>
/// Marca um record como evento do barramento. O nome e a versão formam o nome estável da exchange
/// (<c>desconfiometro.{nome}.v{versao}</c>); mudança incompatível vira nova versão, com novo namespace
/// (<c>Desconfiometro.Contracts.V2</c>) e nova exchange, e as duas convivem até os consumidores migrarem.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class EventoAttribute(string nome, int versao) : Attribute
{
    public string Nome { get; } = nome;

    public int Versao { get; } = versao;

    public string Exchange => $"desconfiometro.{Nome}.v{Versao}";

    /// <summary>Nome estável da fila de um consumidor para este evento.</summary>
    public string Fila(string consumidor) => $"{consumidor}.{Nome}.v{Versao}";
}
