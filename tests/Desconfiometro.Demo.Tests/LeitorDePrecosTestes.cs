using Desconfiometro.Demo;

namespace Desconfiometro.Demo.Tests;

public class LeitorDePrecosTestes
{
    [Theory]
    [InlineData("1.299,90", 1299.90)]
    [InlineData("R$ 1.299,90", 1299.90)]
    [InlineData("899,9", 899.9)]
    [InlineData("1.299", 1299)]
    [InlineData("1299.90", 1299.90)]
    [InlineData("1.234.567", 1234567)]
    [InlineData("  45 ", 45)]
    public void Le_formatos_brasileiro_e_com_ponto(string texto, double esperado)
    {
        Assert.True(LeitorDePrecos.TryLer(texto, out var preco));
        Assert.Equal((decimal)esperado, preco);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-10")]
    [InlineData(null)]
    public void Recusa_o_que_nao_e_preco_positivo(string? texto)
    {
        Assert.False(LeitorDePrecos.TryLer(texto, out _));
    }

    [Fact]
    public void Lista_aceita_linha_espaco_e_ponto_e_virgula()
    {
        var (precos, erro) = LeitorDePrecos.LerLista("R$ 1.299,00\n1299.90; 1.310\r\n1300");

        Assert.Null(erro);
        Assert.Equal([1299.00m, 1299.90m, 1310m, 1300m], precos);
    }

    [Fact]
    public void Lista_aponta_o_primeiro_valor_invalido()
    {
        var (precos, erro) = LeitorDePrecos.LerLista("100\nquarenta\n200");

        Assert.Empty(precos);
        Assert.Contains("quarenta", erro, StringComparison.Ordinal);
    }
}
