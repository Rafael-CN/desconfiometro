using Desconfiometro.Sinteticos;

namespace Desconfiometro.Demo;

/// <summary>Um cenário sintético com nome e explicação para quem abre a demo.</summary>
internal sealed record CasoDeExemplo(Cenario Cenario, string Nome, string Descricao, decimal PrecoBase);

internal static class CasosDeExemplo
{
    public static IReadOnlyList<CasoDeExemplo> Todos { get; } =
    [
        new(Cenario.BlackFridayFalsa, "Black Friday falsa",
            "A loja subiu o preço semanas antes e agora anuncia um \"de\" inflado, voltando ao preço de sempre.", 2499m),
        new(Cenario.QuedaReal, "Queda de verdade",
            "O preço caiu para um patamar novo e ficou lá. Hoje está nesse patamar.", 1899m),
        new(Cenario.Estavel, "Preço parado",
            "O preço anda de lado, com pouca variação. Hoje está igual aos outros dias.", 799m),
        new(Cenario.Sazonal, "Sobe e desce",
            "O preço oscila em ciclos de um mês. Hoje pode estar no alto ou no baixo.", 349m),
        new(Cenario.OutlierIsolado, "Um preço absurdo no meio",
            "Um dia o histórico registrou um preço impossível. Ele não pode puxar a régua.", 4299m),
        new(Cenario.PrecoDeParcelaNoMeio, "Parcela no lugar do preço",
            "Por alguns dias o histórico pegou o valor da parcela de 12x, não o do produto.", 3199m),
    ];
}
