namespace Desconfiometro.Domain;

/// <summary>Classificação do preço atual.</summary>
public enum Veredito
{
    /// <summary>Histórico insuficiente para opinar.</summary>
    SemLaudo = 0,

    /// <summary>Preço dentro do que é normal.</summary>
    Normal = 1,

    /// <summary>Abaixo do normal, vale considerar.</summary>
    Boa = 2,

    /// <summary>Bem abaixo do normal: uma joia.</summary>
    Joia = 3,

    /// <summary>Muito abaixo do normal, mas ainda crível.</summary>
    Forte = 4,

    /// <summary>Baixo demais para ser crível (erro, golpe ou outra configuração do produto).</summary>
    Suspeito = 5,

    /// <summary>Desconto anunciado que não existe: o "de" estava inflado.</summary>
    Falsa = 6,
}
