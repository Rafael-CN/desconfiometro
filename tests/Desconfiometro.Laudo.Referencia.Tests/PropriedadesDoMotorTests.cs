using Desconfiometro.Domain;
using Desconfiometro.Laudo.Referencia;
using Desconfiometro.Sinteticos;
using FsCheck;
using FsCheck.Fluent;

namespace Desconfiometro.Laudo.Referencia.Tests;

/// <summary>
/// Invariantes do motor de referência, sobre séries sintéticas sorteadas pelo FsCheck.
/// Usa o FsCheck puro, chamado de dentro de um teste xunit: o FsCheck.Xunit.v3 publicado
/// ainda não casa com o xunit.v3 4.0.3 que o repositório fixa.
/// </summary>
public class PropriedadesDoMotorTests
{
    private readonly MotorDeReferencia _motor = new();

    private static decimal Mediana(SeriePreco serie)
    {
        var v = serie.Select(p => p.Valor.Valor).Order().ToArray();
        return v.Length % 2 == 1 ? v[v.Length / 2] : (v[(v.Length / 2) - 1] + v[v.Length / 2]) / 2m;
    }

    private static PontoDePreco ComPreco(PontoDePreco modelo, decimal valor) =>
        new(new Preco(valor), modelo.Data, modelo.Loja);

    [Fact]
    public void Preco_acima_da_mediana_nunca_e_boa_joia_ou_forte() =>
        Prop.ForAll<Cenario, int, byte>((cenario, semente, acimaEmPontos) =>
        {
            var g = GeradorDeSeries.Gerar(cenario, semente);
            var preco = Mediana(g.Historico) * (1 + (acimaEmPontos / 100m));

            var laudo = _motor.Avaliar(g.Historico, ComPreco(g.Atual, preco), g.PrecoAnunciadoDe);

            return laudo.Veredito is not (Veredito.Boa or Veredito.Joia or Veredito.Forte);
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void A_ordem_dos_pontos_nao_muda_o_laudo() =>
        Prop.ForAll<Cenario, int, int>((cenario, semente, sementeDaMistura) =>
        {
            var g = GeradorDeSeries.Gerar(cenario, semente);
            var misturados = g.Historico.ToArray();
            new Random(sementeDaMistura).Shuffle(misturados);

            var original = _motor.Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe);
            var embaralhado = _motor.Avaliar(new SeriePreco(misturados), g.Atual, g.PrecoAnunciadoDe);

            return original == embaralhado;
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void O_desvio_tem_o_sinal_certo() =>
        Prop.ForAll<Cenario, int, ushort>((cenario, semente, centavos) =>
        {
            var g = GeradorDeSeries.Gerar(cenario, semente);
            var preco = (centavos + 1) / 10m; // de 0,10 até ~6.553,60

            var laudo = _motor.Avaliar(g.Historico, ComPreco(g.Atual, preco));

            return Math.Sign(laudo.Desvio) == Math.Sign(preco - Mediana(g.Historico));
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Historico_curto_da_sem_laudo() =>
        Prop.ForAll<Cenario, int, byte>((cenario, semente, quantos) =>
        {
            var g = GeradorDeSeries.Gerar(cenario, semente);
            var n = quantos % MotorDeReferencia.MinimoDePontos;

            var laudo = _motor.Avaliar(new SeriePreco(g.Historico.Take(n)), g.Atual, g.PrecoAnunciadoDe);

            return laudo.Veredito == Veredito.SemLaudo && laudo.FaixaJusta is null && laudo.Desvio == 0m;
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void A_faixa_justa_contem_a_mediana_e_o_laudo_tem_motivo() =>
        Prop.ForAll<Cenario, int>((cenario, semente) =>
        {
            var g = GeradorDeSeries.Gerar(cenario, semente);

            var laudo = _motor.Avaliar(g.Historico, g.Atual, g.PrecoAnunciadoDe);

            return laudo.FaixaJusta!.Contem(new Preco(Mediana(g.Historico))) && !string.IsNullOrWhiteSpace(laudo.Motivo);
        }).QuickCheckThrowOnFailure();
}
