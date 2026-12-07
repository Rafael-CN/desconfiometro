using Microsoft.Extensions.Options;

namespace Desconfiometro.Coletor.Catalogo;

/// <summary>
/// Roda o catálogo nos horários da <see cref="AgendaDeColeta"/>. Nunca coleta ao subir: espera o próximo horário,
/// então reinício ou queda em laço não somam coletas. Um contador por dia local é a segunda trava do teto diário.
/// </summary>
public sealed class ColetaDoCatalogoWorker(
    ColetaDoCatalogo coleta,
    IOptions<ColetaDoCatalogoOptions> opcoes,
    TimeProvider relogio,
    ILogger<ColetaDoCatalogoWorker> log,
    IHostApplicationLifetime? vida = null) : BackgroundService
{
    private readonly ColetaDoCatalogoOptions _opcoes = opcoes.Value;
    private readonly Dictionary<DateOnly, int> _rodadasPorDia = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IReadOnlyList<ProdutoDoCatalogo> produtos;
        try
        {
            await AguardarHostIniciarAsync(stoppingToken);
            produtos = CatalogoDeProdutos.Carregar(_opcoes.CaminhoDoArquivo());
        }
        catch (OperationCanceledException)
        {
            return;
        }

        var lojas = produtos.Select(p => p.Url.Host).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        log.CatalogoCarregado(produtos.Count, lojas);
        while (!stoppingToken.IsCancellationRequested)
        {
            var proxima = AgendaDeColeta.Proxima(relogio.GetUtcNow(), _opcoes);
            log.ProximaColeta(proxima);
            try
            {
                var espera = proxima - relogio.GetUtcNow();
                if (espera > TimeSpan.Zero)
                {
                    await Task.Delay(espera, relogio, stoppingToken);
                }

                await RodarSePodeAsync(produtos, proxima, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    /// <summary>Roda uma vez, se o dia do disparo ainda não chegou ao teto. Visível para teste.</summary>
    public async Task<ResumoDaRodada?> RodarSePodeAsync(IReadOnlyList<ProdutoDoCatalogo> produtos, DateTimeOffset disparo, CancellationToken ct)
    {
        var dia = AgendaDeColeta.DiaLocal(disparo, _opcoes);
        var feitas = _rodadasPorDia.GetValueOrDefault(dia);
        if (feitas >= ColetaDoCatalogoOptions.MaximoPorDia)
        {
            log.TetoDiario(dia, feitas);
            return null;
        }

        _rodadasPorDia[dia] = feitas + 1;
        foreach (var antigo in _rodadasPorDia.Keys.Where(d => d < dia.AddDays(-2)).ToList())
        {
            _rodadasPorDia.Remove(antigo);
        }

        var resumo = await coleta.ExecutarAsync(produtos, ct);
        log.RodadaConcluida(resumo.Coletados, resumo.Falhas, resumo.Pulados);
        return resumo;
    }

    private async Task AguardarHostIniciarAsync(CancellationToken ct)
    {
        if (vida is null)
        {
            return;
        }

        var iniciado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var r1 = vida.ApplicationStarted.Register(() => iniciado.TrySetResult());
        await using var r2 = ct.Register(() => iniciado.TrySetCanceled(ct));
        await iniciado.Task;
    }
}
