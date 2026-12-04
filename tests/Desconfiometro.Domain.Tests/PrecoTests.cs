using Desconfiometro.Domain;

namespace Desconfiometro.Domain.Tests;

public class PrecoTests
{
    [Fact]
    public void Desconto_de_cem_para_oitenta_e_vinte_por_cento()
    {
        var desconto = new Preco(100m).DescontoPara(new Preco(80m));

        Assert.Equal(20m, desconto);
    }

    [Fact]
    public void Valor_negativo_e_rejeitado()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Preco(-1m));
    }

    [Fact]
    public void Moedas_diferentes_nao_sao_comparaveis()
    {
        Assert.Throws<InvalidOperationException>(() => new Preco(10m, "BRL").DescontoPara(new Preco(5m, "USD")));
    }
}
