using Desconfiometro.Domain;

namespace Desconfiometro.Demo;

/// <summary>Como cada veredito aparece para quem lê.</summary>
internal static class Rotulos
{
    public static string Titulo(Veredito veredito) => veredito switch
    {
        Veredito.SemLaudo => "Sem laudo ainda",
        Veredito.Normal => "Preço normal",
        Veredito.Boa => "Boa",
        Veredito.Joia => "Joia",
        Veredito.Forte => "Forte",
        Veredito.Suspeito => "Suspeito",
        Veredito.Falsa => "Promoção falsa",
        _ => veredito.ToString(),
    };

    public static string Explicacao(Veredito veredito) => veredito switch
    {
        Veredito.SemLaudo => "Ainda não há histórico suficiente para opinar.",
        Veredito.Normal => "Nada fora do comum: não vale o alerta.",
        Veredito.Boa => "Abaixo do normal de verdade.",
        Veredito.Joia => "Bem abaixo do normal.",
        Veredito.Forte => "Muito abaixo do normal.",
        Veredito.Suspeito => "Baixo demais para ser crível. Confira a loja antes de comprar.",
        Veredito.Falsa => "O desconto anunciado não bate com o histórico.",
        _ => string.Empty,
    };

    /// <summary>Classe CSS do tom do veredito.</summary>
    public static string Tom(Veredito veredito) => veredito switch
    {
        Veredito.Boa or Veredito.Joia or Veredito.Forte => "real",
        Veredito.Suspeito or Veredito.Falsa => "alerta",
        _ => "neutro",
    };
}
