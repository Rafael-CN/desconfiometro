using System.Text.Json;
using Desconfiometro.Coleta;

namespace Desconfiometro.Coletor.Catalogo;

/// <summary>Um produto de loja oficial que o Coletor acompanha todo dia. Só identifica a página; preço nunca entra aqui.</summary>
public sealed record ProdutoDoCatalogo(Guid Id, string Nome, string Loja, Uri Url, string? Ean = null)
{
    public ItemMonitorado ParaItem() => new(Id, Nome, Url, Ean);
}

/// <summary>
/// Lê o catálogo versionado (<c>catalogo/produtos.json</c>). Arquivo inválido falha na carga, com a razão: um catálogo
/// quebrado não pode virar coleta parcial silenciosa.
/// </summary>
public static class CatalogoDeProdutos
{
    public const int MinimoDeProdutos = 1;
    public const int MaximoDeProdutos = 50;

    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static IReadOnlyList<ProdutoDoCatalogo> Carregar(string caminho)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caminho);
        using var arquivo = File.OpenRead(caminho);
        return Ler(arquivo);
    }

    public static IReadOnlyList<ProdutoDoCatalogo> Ler(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArquivoDoCatalogo? arquivo;
        try
        {
            arquivo = JsonSerializer.Deserialize<ArquivoDoCatalogo>(json, Opcoes);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Catálogo com JSON inválido: {ex.Message}", ex);
        }

        var itens = arquivo?.Itens ?? [];
        if (itens.Count is < MinimoDeProdutos or > MaximoDeProdutos)
        {
            throw new InvalidDataException($"Catálogo precisa de {MinimoDeProdutos} a {MaximoDeProdutos} produtos; tem {itens.Count}.");
        }

        var produtos = new List<ProdutoDoCatalogo>(itens.Count);
        var ids = new HashSet<Guid>();
        var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in itens)
        {
            var produto = Validar(item);
            if (!ids.Add(produto.Id))
            {
                throw new InvalidDataException($"Id repetido no catálogo: {produto.Id}.");
            }

            if (!urls.Add(produto.Url.AbsoluteUri))
            {
                throw new InvalidDataException($"URL repetida no catálogo: {produto.Url}.");
            }

            produtos.Add(produto);
        }

        return produtos;
    }

    private static ProdutoDoCatalogo Validar(ItemDoArquivo item)
    {
        if (item.Id == Guid.Empty)
        {
            throw new InvalidDataException("Produto do catálogo sem id.");
        }

        if (string.IsNullOrWhiteSpace(item.Nome) || string.IsNullOrWhiteSpace(item.Loja))
        {
            throw new InvalidDataException($"Produto {item.Id} sem nome ou loja.");
        }

        if (!Uri.TryCreate(item.Url, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException($"Produto {item.Id} sem URL https.");
        }

        if (item.Ean is not null && !Ean13Valido(item.Ean))
        {
            throw new InvalidDataException($"Produto {item.Id} com EAN-13 inválido.");
        }

        return new ProdutoDoCatalogo(item.Id, item.Nome.Trim(), item.Loja.Trim(), url, item.Ean);
    }

    /// <summary>EAN-13 com dígito verificador certo. Loja às vezes publica código interno no lugar do GTIN.</summary>
    public static bool Ean13Valido(string ean)
    {
        ArgumentNullException.ThrowIfNull(ean);
        if (ean.Length != 13 || !ean.All(char.IsAsciiDigit))
        {
            return false;
        }

        var soma = 0;
        for (var i = 0; i < 12; i++)
        {
            soma += (ean[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        return (10 - (soma % 10)) % 10 == ean[12] - '0';
    }

    private sealed class ArquivoDoCatalogo
    {
        public List<ItemDoArquivo> Itens { get; set; } = [];
    }

    private sealed class ItemDoArquivo
    {
        public Guid Id { get; set; }

        public string Nome { get; set; } = "";

        public string Loja { get; set; } = "";

        public string Url { get; set; } = "";

        public string? Ean { get; set; }
    }
}
