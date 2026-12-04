using Desconfiometro.Domain;
using Desconfiometro.Laudo.Referencia;
using Desconfiometro.Sinteticos;

namespace Desconfiometro.Laudo.Referencia.Tests;

/// <summary>Casos de exemplo do motor de referência.</summary>
public class MotorDeReferenciaTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly MotorDeReferencia _motor = new();

    /// <summary>Histórico plano de 20 dias a R$ 100 e um preço atual.</summary>
    private Domain.Laudo Avaliar(decimal atual, decimal? de = null, int dias = 20, string moeda = "BRL")
    {
        var serie = new SeriePreco(Enumerable.Range(0, dias).Select(d => new PontoDePreco(new Preco(100m, moeda), T0.AddDays(d), "loja")));
        return _motor.Avaliar(serie, new PontoDePreco(new Preco(atual, moeda), T0.AddDays(dias), "loja"), de);
    }

    [Theory]
    [InlineData(100, Veredito.Normal)]
    [InlineData(95, Veredito.Normal)]
    [InlineData(150, Veredito.Normal)]
    [InlineData(90, Veredito.Boa)]
    [InlineData(85, Veredito.Boa)]
    [InlineData(80, Veredito.Joia)]
    [InlineData(75, Veredito.Joia)]
    [InlineData(70, Veredito.Forte)]
    [InlineData(55, Veredito.Forte)]
    [InlineData(50, Veredito.Suspeito)]
    [InlineData(10, Veredito.Suspeito)]
    public void Faixas_de_desvio_dao_o_veredito(decimal atual, Veredito esperado) =>
        Assert.Equal(esperado, Avaliar(atual).Veredito);

    [Fact]
    public void Faixa_justa_e_a_mediana_mais_ou_menos_dez_por_cento()
    {
        var laudo = Avaliar(100m);

        Assert.Equal(new FaixaDePreco(new Preco(90m), new Preco(110m)), laudo.FaixaJusta);
        Assert.Equal(0m, laudo.Desvio);
    }

    [Fact]
    public void Desvio_e_fracao_com_sinal()
    {
        Assert.Equal(-0.25m, Avaliar(75m).Desvio);
        Assert.Equal(0.5m, Avaliar(150m).Desvio);
    }

    [Fact]
    public void Nove_pontos_nao_bastam_e_dez_bastam()
    {
        Assert.Equal(Veredito.SemLaudo, Avaliar(50m, dias: 9).Veredito);
        Assert.Equal(Veredito.Forte, Avaliar(70m, dias: 10).Veredito);
    }

    [Fact]
    public void Historico_vazio_da_sem_laudo()
    {
        var laudo = _motor.Avaliar(SeriePreco.Vazia, new PontoDePreco(new Preco(10m), T0, "loja"));

        Assert.Equal(Veredito.SemLaudo, laudo.Veredito);
    }

    [Fact]
    public void Desconto_anunciado_bem_maior_que_o_real_e_falsa()
    {
        var laudo = Avaliar(100m, de: 200m);

        Assert.Equal(Veredito.Falsa, laudo.Veredito);
        Assert.Contains("50%", laudo.Motivo, StringComparison.Ordinal);
    }

    [Fact]
    public void Desconto_anunciado_proximo_do_real_nao_e_falsa()
    {
        // anuncia 18% (de 110 por 90), real 10%: a diferença é de 8 pontos, abaixo da folga
        Assert.Equal(Veredito.Boa, Avaliar(90m, de: 110m).Veredito);
    }

    [Fact]
    public void Desconto_anunciado_pequeno_nao_e_falsa()
    {
        // anuncia 9% (de 110 por 100), real 0%: abaixo do mínimo de 15%
        Assert.Equal(Veredito.Normal, Avaliar(100m, de: 110m).Veredito);
    }

    [Fact]
    public void De_menor_ou_igual_ao_preco_atual_e_ignorado() =>
        Assert.Equal(Veredito.Normal, Avaliar(100m, de: 100m).Veredito);

    [Fact]
    public void Suspeito_vale_mais_que_falsa()
    {
        Assert.Equal(Veredito.Suspeito, Avaliar(30m, de: 200m).Veredito);
    }

    [Fact]
    public void Moeda_diferente_no_historico_e_rejeitada()
    {
        var serie = new SeriePreco(Enumerable.Range(0, 20).Select(d => new PontoDePreco(new Preco(100m, "USD"), T0.AddDays(d), "loja")));

        Assert.Throws<ArgumentException>(() => _motor.Avaliar(serie, new PontoDePreco(new Preco(100m), T0.AddDays(20), "loja")));
    }

    [Fact]
    public void Preco_anunciado_nao_positivo_e_rejeitado() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Avaliar(100m, de: 0m));

    [Fact]
    public void Mediana_de_quantidade_par_e_a_media_dos_dois_do_meio() =>
        Assert.Equal(25m, MotorDeReferencia.Mediana([10m, 40m, 20m, 30m]));

    [Theory]
    [InlineData(Cenario.Estavel, Veredito.Normal)]
    [InlineData(Cenario.Sazonal, Veredito.Normal)]
    [InlineData(Cenario.BlackFridayFalsa, Veredito.Falsa)]
    [InlineData(Cenario.QuedaReal, Veredito.Joia)]
    [InlineData(Cenario.OutlierIsolado, Veredito.Normal)]
    [InlineData(Cenario.PrecoDeParcelaNoMeio, Veredito.Normal)]
    public void Cenarios_sinteticos_dao_o_veredito_esperado(Cenario cenario, Veredito esperado)
    {
        foreach (var semente in Enumerable.Range(1, 25))
        {
            var g = GeradorDeSeries.Gerar(cenario, semente);

            var laudo = _motor.Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe);

            Assert.True(esperado == laudo.Veredito, $"{cenario}, semente {semente}: {laudo.Veredito} ({laudo.Motivo})");
        }
    }
}
