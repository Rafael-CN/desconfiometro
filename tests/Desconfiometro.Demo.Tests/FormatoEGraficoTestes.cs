using Desconfiometro.Demo;
using Desconfiometro.Domain;
using Desconfiometro.Laudo.Referencia;
using Desconfiometro.Sinteticos;

namespace Desconfiometro.Demo.Tests;

public class FormatoEGraficoTestes
{
    [Theory]
    [InlineData(1234.5, "R$ 1.234,50")]
    [InlineData(0.99, "R$ 0,99")]
    [InlineData(1234567.891, "R$ 1.234.567,89")]
    public void Dinheiro_sai_no_formato_brasileiro(double valor, string esperado)
    {
        Assert.Equal(esperado, Formato.Dinheiro((decimal)valor));
    }

    [Theory]
    [InlineData(-0.254, "−25%")]
    [InlineData(0.1, "+10%")]
    [InlineData(0.001, "0%")]
    public void Desvio_tem_sinal(double fracao, string esperado)
    {
        Assert.Equal(esperado, Formato.Desvio((decimal)fracao));
    }

    [Fact]
    public void Todos_os_casos_de_exemplo_dao_laudo_e_a_black_friday_falsa_da_falsa()
    {
        var motor = new MotorDeReferencia();

        foreach (var caso in CasosDeExemplo.Todos)
        {
            var serie = GeradorDeSeries.Gerar(caso.Cenario, 7, 90, caso.PrecoBase);
            var laudo = motor.Avaliar(serie.Historico, serie.Atual, serie.PrecoAnunciadoDe);

            Assert.NotEqual(Veredito.SemLaudo, laudo.Veredito);
            if (caso.Cenario == Cenario.BlackFridayFalsa)
            {
                Assert.Equal(Veredito.Falsa, laudo.Veredito);
            }
        }
    }

    [Fact]
    public void Grafico_fica_dentro_da_area_e_tem_um_ponto_por_dia()
    {
        var serie = GeradorDeSeries.Gerar(Cenario.OutlierIsolado, 3, 60, 500m);
        var laudo = new MotorDeReferencia().Avaliar(serie.Historico, serie.Atual, serie.PrecoAnunciadoDe);

        var grafico = Grafico.Montar(serie.Historico, serie.Atual.Valor, laudo.FaixaJusta, serie.PrecoAnunciadoDe);

        var pontos = grafico.Linha.Split(' ');
        Assert.Equal(60, pontos.Length);
        foreach (var ponto in pontos)
        {
            var xy = ponto.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.InRange(xy[0], Grafico.MargemEsquerda, Grafico.Largura - Grafico.MargemDireita);
            Assert.InRange(xy[1], Grafico.MargemTopo, Grafico.Altura - Grafico.MargemBase);
        }

        Assert.NotNull(grafico.FaixaTopo);
        Assert.True(grafico.FaixaTopo < grafico.FaixaBase);
    }

    [Fact]
    public void Motivo_do_motor_usa_real_no_formato_brasileiro()
    {
        var serie = GeradorDeSeries.Gerar(Cenario.Estavel, 1, 30, 2500m);
        var laudo = new MotorDeReferencia().Avaliar(serie.Historico, serie.Atual);

        Assert.Matches(@"R\$ \d\.\d{3},\d{2}", laudo.Motivo);
    }
}
