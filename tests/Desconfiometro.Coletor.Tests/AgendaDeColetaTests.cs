using Desconfiometro.Coletor.Catalogo;

namespace Desconfiometro.Coletor.Tests;

public sealed class AgendaDeColetaTests
{
    private static readonly ColetaDoCatalogoOptions Padrao = new() { Horarios = [.. ColetaDoCatalogoOptions.HorariosPadrao] };
    // Meia-noite local: cada dia simulado é um dia local inteiro.
    private static readonly DateTimeOffset Inicio = new(2026, 12, 7, 0, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Nunca_passa_de_duas_coletas_por_dia_local_em_um_ano()
    {
        var porDia = SimularDisparos(Padrao, Inicio, dias: 365)
            .GroupBy(t => AgendaDeColeta.DiaLocal(t, Padrao))
            .ToList();

        Assert.All(porDia, dia => Assert.Equal(ColetaDoCatalogoOptions.MaximoPorDia, dia.Count()));
        Assert.Equal(365, porDia.Count);
    }

    [Fact]
    public void Disparo_cai_entre_o_horario_e_o_horario_mais_a_variacao()
    {
        foreach (var disparo in SimularDisparos(Padrao, Inicio, dias: 60))
        {
            var local = TimeOnly.FromDateTime(disparo.ToOffset(Padrao.DiferencaUtc).DateTime).ToTimeSpan();
            Assert.Contains(Padrao.Horarios, h => local >= h.ToTimeSpan() && local <= h.ToTimeSpan() + Padrao.VariacaoMaxima);
        }
    }

    [Fact]
    public void A_variacao_muda_de_um_dia_para_outro()
    {
        var minutos = SimularDisparos(Padrao, Inicio, dias: 30).Select(t => t.ToOffset(Padrao.DiferencaUtc).Minute).Distinct();

        Assert.True(minutos.Count() > 5);
    }

    [Fact]
    public void Reinicio_logo_depois_de_um_disparo_nao_repete_o_disparo()
    {
        var disparo = AgendaDeColeta.Proxima(Inicio, Padrao);

        // Serviço reiniciado um minuto depois (ou em laço): a próxima é sempre outro horário.
        var depoisDoReinicio = AgendaDeColeta.Proxima(disparo.AddMinutes(1), Padrao);

        Assert.NotEqual(disparo, depoisDoReinicio);
        Assert.True(depoisDoReinicio - disparo > TimeSpan.FromHours(10));
    }

    [Fact]
    public void Reinicio_antes_do_disparo_chega_ao_mesmo_instante()
    {
        var disparo = AgendaDeColeta.Proxima(Inicio, Padrao);

        Assert.Equal(disparo, AgendaDeColeta.Proxima(disparo.AddSeconds(-1), Padrao));
        Assert.Equal(disparo, AgendaDeColeta.Proxima(Inicio.AddMinutes(30), Padrao));
    }

    [Fact]
    public void Um_horario_so_da_uma_coleta_por_dia()
    {
        var opcoes = new ColetaDoCatalogoOptions { Horarios = [new(6, 30)] };

        var porDia = SimularDisparos(opcoes, Inicio, dias: 30).GroupBy(t => AgendaDeColeta.DiaLocal(t, opcoes));

        Assert.All(porDia, dia => Assert.Single(dia));
    }

    [Theory]
    [MemberData(nameof(ConfiguracoesInvalidas))]
    public void Configuracao_que_furaria_o_teto_e_recusada(ColetaDoCatalogoOptions opcoes)
    {
        Assert.True(new ValidarColetaDoCatalogoOptions().Validate(null, opcoes).Failed);
    }

    [Fact]
    public void Configuracao_padrao_e_valida()
    {
        Assert.True(new ValidarColetaDoCatalogoOptions().Validate(null, Padrao).Succeeded);
    }

    public static TheoryData<ColetaDoCatalogoOptions> ConfiguracoesInvalidas() =>
    [
        new ColetaDoCatalogoOptions { Horarios = [new(6, 0), new(12, 0), new(18, 0)] },
        new ColetaDoCatalogoOptions { Horarios = [] },
        new ColetaDoCatalogoOptions { Horarios = [new(9, 0), new(9, 0)] },
        new ColetaDoCatalogoOptions { Horarios = [new(23, 50)], VariacaoMaxima = TimeSpan.FromMinutes(20) },
        new ColetaDoCatalogoOptions { VariacaoMaxima = TimeSpan.FromHours(3) },
    ];

    /// <summary>Anda pela agenda como o worker anda: dispara, pede a próxima a partir do disparo.</summary>
    private static List<DateTimeOffset> SimularDisparos(ColetaDoCatalogoOptions opcoes, DateTimeOffset inicio, int dias)
    {
        var fim = inicio.AddDays(dias);
        var disparos = new List<DateTimeOffset>();
        var agora = inicio;
        while (true)
        {
            var proxima = AgendaDeColeta.Proxima(agora, opcoes);
            Assert.True(proxima > agora);
            if (proxima >= fim)
            {
                return disparos;
            }

            disparos.Add(proxima);
            agora = proxima;
        }
    }
}
