using System.Text;
using Desconfiometro.Coletor.Catalogo;

namespace Desconfiometro.Coletor.Tests;

public sealed class CatalogoDeProdutosTests
{
    private static string CaminhoDoCatalogo => Path.Combine(AppContext.BaseDirectory, "catalogo", "produtos.json");

    [Fact]
    public void Catalogo_versionado_carrega_com_20_a_50_produtos_validos()
    {
        var produtos = CatalogoDeProdutos.Carregar(CaminhoDoCatalogo);

        Assert.InRange(produtos.Count, 20, 50);
        Assert.All(produtos, p =>
        {
            Assert.NotEqual(Guid.Empty, p.Id);
            Assert.Equal(Uri.UriSchemeHttps, p.Url.Scheme);
            Assert.False(string.IsNullOrWhiteSpace(p.Nome));
            Assert.False(string.IsNullOrWhiteSpace(p.Loja));
            Assert.True(p.Ean is null || CatalogoDeProdutos.Ean13Valido(p.Ean));
        });
        Assert.Equal(produtos.Count, produtos.Select(p => p.Id).Distinct().Count());
        Assert.Equal(produtos.Count, produtos.Select(p => p.Url.AbsoluteUri).Distinct().Count());
    }

    [Fact]
    public void Catalogo_versionado_nao_tem_preco()
    {
        var json = File.ReadAllText(CaminhoDoCatalogo);

        // Preço coletado nunca entra no repositório público; o catálogo só identifica a página.
        Assert.DoesNotContain("preco", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("price", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Produto_vira_item_monitorado_com_url_e_ean()
    {
        var produto = new ProdutoDoCatalogo(Guid.NewGuid(), "Produto", "Loja", new Uri("https://loja.example/p/1"), "7891234567895");

        var item = produto.ParaItem();

        Assert.Equal((produto.Id, produto.Nome, produto.Url, produto.Ean), (item.Id, item.Nome, item.Url, item.Ean));
    }

    [Theory]
    [InlineData("""{"itens":[]}""")]
    [InlineData("""{"itens":[{"id":"00000000-0000-0000-0000-000000000000","nome":"a","loja":"b","url":"https://x.example/p"}]}""")]
    [InlineData("""{"itens":[{"id":"11111111-1111-1111-1111-111111111111","nome":"a","loja":"b","url":"http://x.example/p"}]}""")]
    [InlineData("""{"itens":[{"id":"11111111-1111-1111-1111-111111111111","nome":"","loja":"b","url":"https://x.example/p"}]}""")]
    [InlineData("""{"itens":[{"id":"11111111-1111-1111-1111-111111111111","nome":"a","loja":"b","url":"https://x.example/p","ean":"7891234567890"}]}""")]
    [InlineData("""{"itens":[{"id":"11111111-1111-1111-1111-111111111111","nome":"a","loja":"b","url":"https://x.example/p"},{"id":"11111111-1111-1111-1111-111111111111","nome":"c","loja":"b","url":"https://x.example/q"}]}""")]
    [InlineData("""{"itens":[{"id":"11111111-1111-1111-1111-111111111111","nome":"a","loja":"b","url":"https://x.example/p"},{"id":"22222222-2222-2222-2222-222222222222","nome":"c","loja":"b","url":"https://x.example/p"}]}""")]
    [InlineData("""{"itens": nao e json""")]
    public void Catalogo_invalido_falha_na_carga(string json)
    {
        using var fluxo = new MemoryStream(Encoding.UTF8.GetBytes(json));

        Assert.Throws<InvalidDataException>(() => CatalogoDeProdutos.Ler(fluxo));
    }

    [Theory]
    [InlineData("7891234567895", true)]
    [InlineData("7891234567890", false)]
    [InlineData("00001614", false)]
    [InlineData("789123456789A", false)]
    public void Valida_digito_do_ean13(string ean, bool valido) => Assert.Equal(valido, CatalogoDeProdutos.Ean13Valido(ean));
}
