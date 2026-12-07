using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Desconfiometro.Coleta.JsonLd;

/// <summary>
/// Extrai ofertas schema.org (Product com Offer ou AggregateOffer) dos blocos
/// <c>&lt;script type="application/ld+json"&gt;</c> de uma página. Tolerante: bloco inválido é ignorado.
/// </summary>
internal static partial class JsonLdParser
{
    [GeneratedRegex(
        """<script\b[^>]*\btype\s*=\s*["']?application/ld\+json["']?[^>]*>(?<json>.*?)</script\s*>""",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 2000)]
    private static partial Regex BlocoJsonLd();

    private static readonly JsonDocumentOptions OpcoesJson = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
        MaxDepth = 32,
    };

    public static IReadOnlyList<OfertaJsonLd> Extrair(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var ofertas = new List<OfertaJsonLd>();
        foreach (Match bloco in BlocoJsonLd().Matches(html))
        {
            var texto = LimparEnvoltorio(bloco.Groups["json"].Value.Trim());
            try
            {
                using var doc = JsonDocument.Parse(texto, OpcoesJson);
                ColetarProdutos(doc.RootElement, ofertas, 0);
            }
            catch (JsonException)
            {
                // Bloco quebrado numa página real não pode derrubar a coleta.
            }
        }

        return ofertas;
    }

    // Algumas lojas embrulham o JSON em comentário HTML ou CDATA.
    private static string LimparEnvoltorio(string texto)
    {
        foreach (var marca in (ReadOnlySpan<string>)["//<![CDATA[", "<![CDATA[", "//]]>", "]]>", "<!--", "-->"])
        {
            texto = texto.Replace(marca, string.Empty, StringComparison.Ordinal);
        }

        return texto.Trim();
    }

    private static void ColetarProdutos(JsonElement no, List<OfertaJsonLd> saida, int profundidade)
    {
        if (profundidade > 8)
        {
            return;
        }

        switch (no.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in no.EnumerateArray())
                {
                    ColetarProdutos(item, saida, profundidade + 1);
                }

                break;
            case JsonValueKind.Object:
                if (TemTipo(no, "Product") || TemTipo(no, "ProductGroup"))
                {
                    LerProduto(no, saida);
                }

                if (no.TryGetProperty("@graph", out var grafo))
                {
                    ColetarProdutos(grafo, saida, profundidade + 1);
                }

                if (TemTipo(no, "ProductGroup") && no.TryGetProperty("hasVariant", out var variantes))
                {
                    ColetarProdutos(variantes, saida, profundidade + 1);
                }

                break;
            default:
                break;
        }
    }

    private static void LerProduto(JsonElement produto, List<OfertaJsonLd> saida)
    {
        if (!produto.TryGetProperty("offers", out var offers))
        {
            return;
        }

        var nome = Texto(produto, "name");
        var ean = Gtin(produto);
        var sku = Texto(produto, "sku");
        foreach (var offer in Enumerar(offers))
        {
            if (TemTipo(offer, "AggregateOffer"))
            {
                LerAggregate(offer, nome, ean, sku, saida);
            }
            else
            {
                AdicionarOferta(offer, "price", nome, ean, sku, saida, null);
            }
        }
    }

    private static void LerAggregate(JsonElement agg, string? nome, string? ean, string? sku, List<OfertaJsonLd> saida)
    {
        // Com ofertas internas, cada uma é lida; sem elas, o menor preço publicado é o da página.
        if (agg.TryGetProperty("offers", out var internas) && Enumerar(internas).Length > 0)
        {
            foreach (var offer in Enumerar(internas))
            {
                AdicionarOferta(offer, "price", nome, ean, sku, saida, agg);
            }

            return;
        }

        AdicionarOferta(agg, "lowPrice", nome, ean, sku, saida, null);
    }

    private static void AdicionarOferta(
        JsonElement offer, string campoPreco, string? nome, string? ean, string? sku, List<OfertaJsonLd> saida, JsonElement? pai)
    {
        if (offer.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var preco = Numero(offer, campoPreco) ?? PrecoDaEspecificacao(offer, atual: true);
        var moeda = Texto(offer, "priceCurrency") ?? EspecificacaoTexto(offer, "priceCurrency")
            ?? (pai is { } p ? Texto(p, "priceCurrency") : null);
        if (preco is not > 0 || string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(moeda))
        {
            return;
        }

        var precoDe = PrecoDaEspecificacao(offer, atual: false);
        saida.Add(new OfertaJsonLd(
            nome.Trim(),
            preco.Value,
            moeda.Trim().ToUpperInvariant(),
            LerDisponibilidade(Texto(offer, "availability")),
            precoDe is > 0 ? precoDe : null,
            ean ?? Gtin(offer),
            Texto(offer, "sku") ?? sku));
    }

    // priceSpecification: ListPrice marca o preço "de"; o resto (ou sem tipo) é o preço atual.
    private static decimal? PrecoDaEspecificacao(JsonElement offer, bool atual)
    {
        if (!offer.TryGetProperty("priceSpecification", out var specs))
        {
            return null;
        }

        foreach (var spec in Enumerar(specs))
        {
            var tipo = Texto(spec, "priceType") ?? string.Empty;
            var ehLista = tipo.Contains("ListPrice", StringComparison.OrdinalIgnoreCase);
            if (ehLista != atual && Numero(spec, "price") is { } valor)
            {
                return valor;
            }
        }

        return null;
    }

    private static string? EspecificacaoTexto(JsonElement offer, string campo)
    {
        if (!offer.TryGetProperty("priceSpecification", out var specs))
        {
            return null;
        }

        return Enumerar(specs).Select(s => Texto(s, campo)).FirstOrDefault(t => t is not null);
    }

    private static Disponibilidade LerDisponibilidade(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return Disponibilidade.NaoInformada;
        }

        // Pode vir como URL (https://schema.org/InStock), http, ou só o nome.
        var nome = valor[(valor.LastIndexOfAny(['/', '#']) + 1)..];
        return nome.ToUpperInvariant() switch
        {
            "INSTOCK" or "ONLINEONLY" or "LIMITEDAVAILABILITY" or "INSTOREONLY" => Disponibilidade.EmEstoque,
            "OUTOFSTOCK" or "SOLDOUT" or "DISCONTINUED" => Disponibilidade.ForaDeEstoque,
            "PREORDER" or "PRESALE" or "BACKORDER" => Disponibilidade.SobEncomenda,
            _ => Disponibilidade.NaoInformada,
        };
    }

    private static string? Gtin(JsonElement no)
    {
        foreach (var campo in (ReadOnlySpan<string>)["gtin13", "gtin", "gtin12", "gtin14", "gtin8"])
        {
            var valor = Texto(no, campo);
            if (valor is not null && valor.All(char.IsAsciiDigit))
            {
                return valor;
            }
        }

        return null;
    }

    private static bool TemTipo(JsonElement no, string tipo)
    {
        if (no.ValueKind != JsonValueKind.Object || !no.TryGetProperty("@type", out var t))
        {
            return false;
        }

        return t.ValueKind switch
        {
            JsonValueKind.String => IgualTipo(t.GetString(), tipo),
            JsonValueKind.Array => t.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.String && IgualTipo(e.GetString(), tipo)),
            _ => false,
        };
    }

    // Aceita "Product", "schema:Product" e "http://schema.org/Product".
    private static bool IgualTipo(string? valor, string tipo) =>
        valor is not null && valor[(valor.LastIndexOfAny([':', '/']) + 1)..].Equals(tipo, StringComparison.OrdinalIgnoreCase);

    private static JsonElement[] Enumerar(JsonElement no) =>
        no.ValueKind == JsonValueKind.Array ? [.. no.EnumerateArray()] : [no];

    private static string? Texto(JsonElement no, string campo)
    {
        if (no.ValueKind != JsonValueKind.Object || !no.TryGetProperty(campo, out var v))
        {
            return null;
        }

        var texto = v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(texto) ? null : WebUtility.HtmlDecode(texto.Trim());
    }

    private static decimal? Numero(JsonElement no, string campo)
    {
        if (no.ValueKind != JsonValueKind.Object || !no.TryGetProperty(campo, out var v))
        {
            return null;
        }

        return v.ValueKind switch
        {
            JsonValueKind.Number when v.TryGetDecimal(out var d) => d,
            JsonValueKind.String when decimal.TryParse(
                v.GetString(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                CultureInfo.InvariantCulture, out var d) => d,
            _ => null,
        };
    }
}
