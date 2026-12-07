using Microsoft.Extensions.Options;

namespace Desconfiometro.Coletor.Catalogo;

/// <summary>Configuração da coleta diária do catálogo, seção <c>Coletor:Catalogo</c>.</summary>
public sealed class ColetaDoCatalogoOptions
{
    public const string Secao = "Coletor:Catalogo";

    /// <summary>
    /// Teto de coletas por dia, fixo. Preço de loja muda no máximo uma vez por dia; coletar mais só aumenta o risco
    /// de bloqueio.
    /// </summary>
    public const int MaximoPorDia = 2;

    /// <summary>Liga a coleta. Desligada em desenvolvimento, para não bater em loja de verdade a cada execução local.</summary>
    public bool Ativo { get; set; }

    /// <summary>Caminho do catálogo. Relativo é resolvido a partir da pasta do executável.</summary>
    public string Arquivo { get; set; } = Path.Combine("catalogo", "produtos.json");

    /// <summary>Horários padrão, usados quando a configuração não traz nenhum.</summary>
    public static readonly IReadOnlyList<TimeOnly> HorariosPadrao = [new(9, 0), new(21, 0)];

    /// <summary>
    /// Horários locais das coletas: no máximo <see cref="MaximoPorDia"/>. Começa vazia porque o binder de configuração
    /// soma itens a uma lista já preenchida em vez de trocá-la; o padrão entra depois (<see cref="AplicarPadroes"/>).
    /// </summary>
    public List<TimeOnly> Horarios { get; set; } = [];

    /// <summary>
    /// Diferença do horário local para UTC. Fixa porque o Brasil não tem horário de verão desde 2019 e o serviço roda
    /// com globalização invariante.
    /// </summary>
    public TimeSpan DiferencaUtc { get; set; } = TimeSpan.FromHours(-3);

    /// <summary>Atraso aleatório máximo somado a cada horário, para a coleta não cair sempre no mesmo minuto.</summary>
    public TimeSpan VariacaoMaxima { get; set; } = TimeSpan.FromMinutes(20);

    /// <summary>Intervalo mínimo entre duas requisições à mesma loja.</summary>
    public TimeSpan EspacamentoPorLoja { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>Folga aleatória máxima somada ao espaçamento.</summary>
    public TimeSpan VariacaoDoEspacamento { get; set; } = TimeSpan.FromSeconds(10);

    public void AplicarPadroes()
    {
        if (Horarios.Count == 0)
        {
            Horarios.AddRange(HorariosPadrao);
        }
    }

    public string CaminhoDoArquivo() =>
        Path.IsPathRooted(Arquivo) ? Arquivo : Path.Combine(AppContext.BaseDirectory, Arquivo);
}

public sealed class ValidarColetaDoCatalogoOptions : IValidateOptions<ColetaDoCatalogoOptions>
{
    public ValidateOptionsResult Validate(string? name, ColetaDoCatalogoOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var erros = new List<string>();
        if (options.Horarios.Count is 0 or > ColetaDoCatalogoOptions.MaximoPorDia)
        {
            erros.Add($"Horarios precisa de 1 a {ColetaDoCatalogoOptions.MaximoPorDia} horários; tem {options.Horarios.Count}.");
        }

        if (options.Horarios.Distinct().Count() != options.Horarios.Count)
        {
            erros.Add("Horarios repetidos.");
        }

        if (options.VariacaoMaxima < TimeSpan.Zero || options.VariacaoMaxima > TimeSpan.FromHours(1))
        {
            erros.Add("VariacaoMaxima deve ficar entre 0 e 1 hora.");
        }

        // O horário com a variação não pode cruzar a meia-noite: aí a coleta cairia no dia seguinte e somaria três.
        if (options.Horarios.Any(h => h.ToTimeSpan() + options.VariacaoMaxima >= TimeSpan.FromDays(1)))
        {
            erros.Add("Horário mais VariacaoMaxima passa da meia-noite.");
        }

        if (options.DiferencaUtc < TimeSpan.FromHours(-14) || options.DiferencaUtc > TimeSpan.FromHours(14))
        {
            erros.Add("DiferencaUtc fora de -14h a +14h.");
        }

        if (options.EspacamentoPorLoja < TimeSpan.Zero || options.VariacaoDoEspacamento < TimeSpan.Zero)
        {
            erros.Add("Espaçamento negativo.");
        }

        return erros.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(erros);
    }
}
