namespace Desconfiometro.Domain.Tests;

public class DominioTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static PontoDePreco Ponto(decimal valor, int dia, string moeda = "BRL") =>
        new(new Preco(valor, moeda), T0.AddDays(dia), "loja-a");

    [Fact]
    public void Ponto_com_preco_zero_e_rejeitado() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Ponto(0m, 0));

    [Fact]
    public void Ponto_sem_loja_e_rejeitado() =>
        Assert.Throws<ArgumentException>(() => new PontoDePreco(new Preco(10m), T0, " "));

    [Fact]
    public void Serie_ordena_os_pontos_por_data()
    {
        var serie = new SeriePreco([Ponto(30m, 3), Ponto(10m, 1), Ponto(20m, 2)]);

        Assert.Equal([10m, 20m, 30m], serie.Select(p => p.Valor.Valor));
    }

    [Fact]
    public void Serie_rejeita_moedas_misturadas() =>
        Assert.Throws<ArgumentException>(() => new SeriePreco([Ponto(10m, 1), Ponto(10m, 2, "USD")]));

    [Fact]
    public void Serie_rejeita_ponto_nulo() =>
        Assert.Throws<ArgumentException>(() => new SeriePreco([Ponto(10m, 1), null!]));

    [Fact]
    public void Serie_rejeita_colecao_nula() =>
        Assert.Throws<ArgumentNullException>(() => new SeriePreco(null!));

    [Fact]
    public void Serie_vazia_e_valida_e_sem_moeda()
    {
        Assert.Empty(SeriePreco.Vazia);
        Assert.Null(SeriePreco.Vazia.Moeda);
    }

    [Fact]
    public void Serie_nao_muda_se_a_origem_mudar()
    {
        var origem = new List<PontoDePreco> { Ponto(10m, 1) };
        var serie = new SeriePreco(origem);

        origem.Add(Ponto(20m, 2));

        Assert.Single(serie);
    }

    [Fact]
    public void Faixa_com_minimo_acima_do_maximo_e_rejeitada() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaixaDePreco(new Preco(20m), new Preco(10m)));

    [Fact]
    public void Faixa_com_moedas_diferentes_e_rejeitada() =>
        Assert.Throws<ArgumentException>(() => new FaixaDePreco(new Preco(1m, "BRL"), new Preco(2m, "USD")));

    [Theory]
    [InlineData(10, true)]
    [InlineData(15, true)]
    [InlineData(20, true)]
    [InlineData(9.99, false)]
    [InlineData(20.01, false)]
    public void Faixa_contem_inclui_as_pontas(double valor, bool esperado)
    {
        var faixa = new FaixaDePreco(new Preco(10m), new Preco(20m));

        Assert.Equal(esperado, faixa.Contem(new Preco((decimal)valor)));
    }

    [Fact]
    public void Laudo_sem_laudo_nao_tem_faixa_nem_desvio()
    {
        var laudo = Laudo.SemLaudo(new Preco(10m), "Histórico curto.");

        Assert.Equal(Veredito.SemLaudo, laudo.Veredito);
        Assert.Null(laudo.FaixaJusta);
        Assert.Equal(0m, laudo.Desvio);
    }

    [Fact]
    public void Laudo_sem_laudo_com_desvio_e_rejeitado() =>
        Assert.Throws<ArgumentException>(() => new Laudo(Veredito.SemLaudo, new Preco(10m), null, 0.1m, "x"));

    [Fact]
    public void Laudo_com_veredito_exige_faixa() =>
        Assert.Throws<ArgumentNullException>(() => new Laudo(Veredito.Normal, new Preco(10m), null, 0m, "x"));

    [Fact]
    public void Laudo_exige_motivo_de_uma_linha()
    {
        var faixa = new FaixaDePreco(new Preco(9m), new Preco(11m));

        Assert.Throws<ArgumentException>(() => new Laudo(Veredito.Normal, new Preco(10m), faixa, 0m, " "));
        Assert.Throws<ArgumentException>(() => new Laudo(Veredito.Normal, new Preco(10m), faixa, 0m, "a\nb"));
    }

    [Fact]
    public void Laudo_rejeita_veredito_fora_do_enum() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Laudo((Veredito)99, new Preco(1m), null, 0m, "x"));

    [Fact]
    public void Laudo_rejeita_faixa_em_outra_moeda()
    {
        var faixa = new FaixaDePreco(new Preco(9m, "USD"), new Preco(11m, "USD"));

        Assert.Throws<ArgumentException>(() => new Laudo(Veredito.Normal, new Preco(10m, "BRL"), faixa, 0m, "x"));
    }
}
