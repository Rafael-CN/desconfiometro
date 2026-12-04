using Desconfiometro.Domain;
using Desconfiometro.Sinteticos;

namespace Desconfiometro.Laudo.Contrato;

/// <summary>
/// Teste de contrato do <see cref="ILaudoEngine"/> (ADR 0004). Herde desta classe, devolva o motor em
/// <see cref="CriarMotor"/> e o xunit roda tudo que qualquer motor precisa cumprir. Nada aqui depende de faixas,
/// limites ou do tamanho mínimo de histórico de um motor específico: só das promessas da interface.
/// </summary>
public abstract class LaudoEngineContratoTestes
{
    private static readonly Veredito[] VereditosDeDesconto = [Veredito.Boa, Veredito.Joia, Veredito.Forte];

    /// <summary>Uma instância nova do motor sob teste.</summary>
    protected abstract ILaudoEngine CriarMotor();

    public static TheoryData<Cenario, int> Series
    {
        get
        {
            var dados = new TheoryData<Cenario, int>();
            foreach (var cenario in Enum.GetValues<Cenario>())
            {
                foreach (var semente in new[] { 1, 2, 3 })
                {
                    dados.Add(cenario, semente);
                }
            }

            return dados;
        }
    }

    [Fact]
    public void Historico_vazio_da_SemLaudo_com_faixa_nula()
    {
        var laudo = CriarMotor().Avaliar(SeriePreco.Vazia, Ponto(100m, GeradorDeSeries.Inicio));

        Assert.Equal(Veredito.SemLaudo, laudo.Veredito);
        Assert.Null(laudo.FaixaJusta);
        Assert.Equal(0m, laudo.Desvio);
    }

    [Fact]
    public void Historico_curto_da_SemLaudo_com_faixa_nula()
    {
        var historico = new SeriePreco([Ponto(100m, GeradorDeSeries.Inicio), Ponto(101m, GeradorDeSeries.Inicio.AddDays(1))]);

        var laudo = CriarMotor().Avaliar(historico, Ponto(60m, GeradorDeSeries.Inicio.AddDays(2)));

        Assert.Equal(Veredito.SemLaudo, laudo.Veredito);
        Assert.Null(laudo.FaixaJusta);
    }

    [Theory]
    [MemberData(nameof(Series))]
    public void Preco_acima_de_todo_o_historico_nunca_e_desconto(Cenario cenario, int semente)
    {
        var g = GeradorDeSeries.Gerar(cenario, semente);
        var maior = g.Historico.Max(p => p.Valor.Valor);
        var motor = CriarMotor();

        foreach (var fator in new[] { 1.01m, 1.5m, 3m })
        {
            var laudo = motor.Avaliar(g.Historico, Ponto(maior * fator, g.Atual.Data));

            Assert.DoesNotContain(laudo.Veredito, VereditosDeDesconto);
            Assert.True(laudo.Desvio >= 0m, $"Preço {fator}x acima do histórico veio com desvio negativo ({laudo.Desvio}).");
        }
    }

    [Theory]
    [MemberData(nameof(Series))]
    public void Preco_acima_da_faixa_justa_nunca_e_desconto(Cenario cenario, int semente)
    {
        var g = GeradorDeSeries.Gerar(cenario, semente);
        var motor = CriarMotor();
        var faixa = motor.Avaliar(g.Historico, g.Atual).FaixaJusta;
        if (faixa is null)
        {
            return; // o motor não opinou nesta série; os casos de histórico vazio e curto cobrem esse caminho
        }

        var acima = Ponto(faixa.Maximo.Valor * 1.01m, g.Atual.Data);

        var laudo = motor.Avaliar(g.Historico, acima);

        Assert.DoesNotContain(laudo.Veredito, VereditosDeDesconto);
    }

    [Theory]
    [MemberData(nameof(Series))]
    public void Todo_laudo_tem_motivo(Cenario cenario, int semente)
    {
        var g = GeradorDeSeries.Gerar(cenario, semente);
        var motor = CriarMotor();

        Assert.False(string.IsNullOrWhiteSpace(motor.Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe).Motivo));
        Assert.False(string.IsNullOrWhiteSpace(motor.Avaliar(SeriePreco.Vazia, g.Atual).Motivo));
    }

    [Theory]
    [MemberData(nameof(Series))]
    public void A_ordem_dos_pontos_nao_muda_o_laudo(Cenario cenario, int semente)
    {
        var g = GeradorDeSeries.Gerar(cenario, semente);
        var motor = CriarMotor();
        var embaralhada = new SeriePreco(Embaralhar(g.Historico, semente));
        var invertida = new SeriePreco(g.Historico.Reverse());

        var esperado = motor.Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe);

        Assert.Equal(esperado, motor.Avaliar(embaralhada, g.Atual, g.PrecoAnunciadoDe));
        Assert.Equal(esperado, motor.Avaliar(invertida, g.Atual, g.PrecoAnunciadoDe));
    }

    [Theory]
    [MemberData(nameof(Series))]
    public void O_motor_e_deterministico(Cenario cenario, int semente)
    {
        var g = GeradorDeSeries.Gerar(cenario, semente);
        var motor = CriarMotor();

        var primeiro = motor.Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe);

        Assert.Equal(primeiro, motor.Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe));
        Assert.Equal(primeiro, CriarMotor().Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe));
    }

    [Fact]
    public void Moeda_diferente_no_historico_e_recusada()
    {
        var g = GeradorDeSeries.Gerar(Cenario.Estavel, 1);
        var emDolar = new PontoDePreco(new Preco(g.Atual.Valor.Valor, "USD"), g.Atual.Data, g.Atual.Loja);

        Assert.Throws<ArgumentException>(() => CriarMotor().Avaliar(g.Historico, emDolar));
    }

    private static PontoDePreco Ponto(decimal valor, DateTimeOffset data) => new(new Preco(valor), data, "loja-teste");

    // Embaralhamento reproduzível (Fisher-Yates com Random semeado): o teste não pode depender de sorte.
    private static List<PontoDePreco> Embaralhar(IEnumerable<PontoDePreco> pontos, int semente)
    {
        var lista = pontos.ToList();
        var rng = new Random(semente);
        for (var i = lista.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (lista[i], lista[j]) = (lista[j], lista[i]);
        }

        return lista;
    }
}
