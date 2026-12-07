namespace Desconfiometro.Coleta.JsonLd;

public sealed class FonteJsonLdOpcoes
{
    /// <summary>Total de tentativas por coleta (1 = sem retry). Só erro transitório é repetido.</summary>
    public int MaxTentativas { get; set; } = 3;

    /// <summary>Espera antes da 2ª tentativa; dobra a cada nova tentativa.</summary>
    public TimeSpan EsperaInicial { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Teto do <c>Retry-After</c> que a fonte aceita esperar dentro da própria coleta.</summary>
    public TimeSpan EsperaMaxima { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan TimeoutPorRequisicao { get; set; } = TimeSpan.FromSeconds(20);

    public long TamanhoMaximoDaPagina { get; set; } = 2 * 1024 * 1024;

    public string UserAgent { get; set; } = "desconfiometro-coleta/1.0";
}
