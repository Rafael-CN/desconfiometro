using Desconfiometro.Coleta;
using Microsoft.Extensions.Options;

namespace Desconfiometro.Coletor;

/// <summary>
/// Laço do Coletor: a cada intervalo roda as fontes por item sobre os itens monitorados, e mantém um consumidor
/// por fonte de feed. Cada oferta válida vira <c>OfertaColetada</c>. Uma fonte que falha ou lança não derruba o serviço
/// nem as outras fontes.
/// </summary>
public sealed class ColetaWorker(
    IEnumerable<IPriceSource> fontes,
    IPublicadorDeOfertas publicador,
    IOptions<ColetorOptions> opcoes,
    TimeProvider relogio,
    ILogger<ColetaWorker> log,
    IHostApplicationLifetime? vida = null) : BackgroundService
{
    private readonly IPriceSource[] _fontes = [.. fontes];
    private readonly ColetorOptions _opcoes = opcoes.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // O Wolverine é um serviço hospedado como este; publicar antes de o host terminar de subir falha.
        try
        {
            await AguardarHostIniciarAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        var ids = string.Join(", ", _fontes.Select(f => f.Id));
        log.Iniciado(_fontes.Length, ids, _opcoes.Itens.Count, _opcoes.Intervalo);

        var feeds = _fontes.OfType<IFeedPriceSource>().Select(f => Task.Run(() => ConsumirFeedAsync(f, stoppingToken), stoppingToken)).ToList();

        try
        {
            using var timer = new PeriodicTimer(_opcoes.Intervalo, relogio);
            do
            {
                await ExecutarCicloAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Parada normal do host.
        }

        await Task.WhenAll(feeds);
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

    /// <summary>Um ciclo: cada fonte por item, cada item monitorado. Visível para teste.</summary>
    public async Task ExecutarCicloAsync(CancellationToken ct)
    {
        var itens = _opcoes.Itens.Select(i => i.ParaItem()).ToList();
        foreach (var fonte in _fontes.OfType<IItemPriceSource>())
        {
            foreach (var item in itens)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var resultado = await fonte.ColetarAsync(item, ct);
                    if (!resultado.Sucesso)
                    {
                        log.FalhaNoItem(fonte.Id, item.Id, resultado.Falha, resultado.Detalhe);
                        if (resultado.Falha == FalhaDaFonte.Bloqueada)
                        {
                            break; // Insistir piora: pula o resto dos itens desta fonte neste ciclo.
                        }

                        continue;
                    }

                    foreach (var oferta in resultado.Ofertas)
                    {
                        await PublicarAsync(fonte, oferta, ct);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Exceção que escapa de uma fonte é bug dela (o contrato manda devolver ResultadoColeta). Isola.
                    log.ExcecaoNoItem(ex, fonte.Id, item.Id);
                }
            }
        }
    }

    private async Task ConsumirFeedAsync(IFeedPriceSource fonte, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var espera = _opcoes.EsperaAposFalhaDoFeed;
            try
            {
                await foreach (var oferta in fonte.OfertasAsync(ct))
                {
                    await PublicarAsync(fonte, oferta, ct);
                }

                return; // O feed terminou por conta própria.
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (FonteException ex)
            {
                espera = ex.TentarNovamenteApos ?? espera;
                log.FeedFalhou(ex, fonte.Id, ex.Falha, espera);
            }
            catch (Exception ex)
            {
                log.FeedExcecao(ex, fonte.Id, espera);
            }

            try
            {
                await Task.Delay(espera, relogio, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task PublicarAsync(IPriceSource fonte, OfertaBruta oferta, CancellationToken ct)
    {
        var evento = OfertaMapeamento.ParaEvento(oferta);
        await publicador.PublicarAsync(evento, ct);
        log.OfertaPublicada(fonte.Id, evento.Loja, evento.Preco, evento.Moeda);
    }
}