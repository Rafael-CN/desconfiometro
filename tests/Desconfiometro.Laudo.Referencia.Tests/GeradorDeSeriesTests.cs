using Desconfiometro.Domain;
using Desconfiometro.Sinteticos;

namespace Desconfiometro.Laudo.Referencia.Tests;

public class GeradorDeSeriesTests
{
    public static TheoryData<Cenario> Cenarios => [.. Enum.GetValues<Cenario>()];

    [Theory]
    [MemberData(nameof(Cenarios))]
    public void A_mesma_semente_gera_a_mesma_serie(Cenario cenario)
    {
        var a = GeradorDeSeries.Gerar(cenario, 42);
        var b = GeradorDeSeries.Gerar(cenario, 42);

        Assert.Equal(a.Historico, b.Historico);
        Assert.Equal(a.Atual, b.Atual);
        Assert.Equal(a.PrecoAnunciadoDe, b.PrecoAnunciadoDe);
    }

    [Theory]
    [MemberData(nameof(Cenarios))]
    public void Sementes_diferentes_geram_series_diferentes(Cenario cenario)
    {
        var a = GeradorDeSeries.Gerar(cenario, 1);
        var b = GeradorDeSeries.Gerar(cenario, 2);

        Assert.NotEqual(a.Historico, b.Historico);
    }

    [Theory]
    [MemberData(nameof(Cenarios))]
    public void A_serie_tem_um_ponto_por_dia_em_ordem_e_o_atual_vem_depois(Cenario cenario)
    {
        var g = GeradorDeSeries.Gerar(cenario, 7, dias: 45);

        Assert.Equal(45, g.Historico.Count);
        Assert.Equal(g.Historico.Select(p => p.Data).Order(), g.Historico.Select(p => p.Data));
        Assert.True(g.Atual.Data > g.Historico[^1].Data);
    }

    [Fact]
    public void Black_friday_falsa_anuncia_um_de_inflado()
    {
        var g = GeradorDeSeries.Gerar(Cenario.BlackFridayFalsa, 3);

        Assert.NotNull(g.PrecoAnunciadoDe);
        Assert.True(g.PrecoAnunciadoDe > g.Atual.Valor.Valor * 1.3m);
        Assert.Contains(g.Historico, p => p.Valor.Valor > 1300m);
    }

    [Fact]
    public void Outlier_isolado_tem_exatamente_um_ponto_absurdo()
    {
        var g = GeradorDeSeries.Gerar(Cenario.OutlierIsolado, 3);

        Assert.Single(g.Historico, p => p.Valor.Valor < 200m);
    }

    [Fact]
    public void Preco_de_parcela_fica_no_meio_da_serie()
    {
        var g = GeradorDeSeries.Gerar(Cenario.PrecoDeParcelaNoMeio, 3, dias: 60);

        var baixos = g.Historico.Select((p, i) => (p, i)).Where(x => x.p.Valor.Valor < 200m).Select(x => x.i).ToArray();
        Assert.Equal([30, 31, 32], baixos);
    }

    [Fact]
    public void Parametros_invalidos_sao_rejeitados()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GeradorDeSeries.Gerar(Cenario.Estavel, 1, dias: 29));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeradorDeSeries.Gerar(Cenario.Estavel, 1, precoBase: 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeradorDeSeries.Gerar((Cenario)99, 1));
    }
}
