using Desconfiometro.Coleta;

namespace Desconfiometro.Coletor;

/// <summary>Configuração do Coletor, seção <c>Coletor</c>.</summary>
public sealed class ColetorOptions
{
    public const string Secao = "Coletor";

    /// <summary>Intervalo entre os ciclos de coleta por item.</summary>
    public TimeSpan Intervalo { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Espera antes de religar um feed que falhou.</summary>
    public TimeSpan EsperaAposFalhaDoFeed { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Itens monitorados. Por ora vêm da configuração; depois virão do cadastro.</summary>
    public List<ItemConfigurado> Itens { get; set; } = [];

    public sealed class ItemConfigurado
    {
        public Guid Id { get; set; }

        public string Nome { get; set; } = "";

        public Uri? Url { get; set; }

        public string? Ean { get; set; }

        public string? Sku { get; set; }

        public ItemMonitorado ParaItem() => new(Id, Nome, Url, Ean, Sku);
    }
}