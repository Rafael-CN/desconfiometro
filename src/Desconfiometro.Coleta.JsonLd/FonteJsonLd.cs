using System.Net;
using System.Net.Http.Headers;

namespace Desconfiometro.Coleta.JsonLd;

/// <summary>
/// Fonte por item que lê a URL cadastrada do produto e extrai o JSON-LD schema.org (Product/Offer).
/// Oferta fora de estoque não vira <see cref="OfertaBruta"/>: o contrato (ADR 0005) não carrega disponibilidade.
/// </summary>
public sealed class FonteJsonLd : IItemPriceSource
{
    public const string IdDaFonte = "jsonld";

    private readonly HttpClient _http;
    private readonly FonteJsonLdOpcoes _opcoes;
    private readonly TimeProvider _relogio;

    public FonteJsonLd(HttpClient http, FonteJsonLdOpcoes? opcoes = null, TimeProvider? relogio = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        _http = http;
        _opcoes = opcoes ?? new FonteJsonLdOpcoes();
        _relogio = relogio ?? TimeProvider.System;
    }

    public string Id => IdDaFonte;

    public async ValueTask<ResultadoColeta> ColetarAsync(ItemMonitorado item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        cancellationToken.ThrowIfCancellationRequested();

        if (item.Url is not { IsAbsoluteUri: true } url || url.Scheme != Uri.UriSchemeHttps)
        {
            return ResultadoColeta.Falhou(FalhaDaFonte.ItemIndisponivel, "item sem URL https cadastrada");
        }

        var (html, falha) = await BaixarAsync(url, cancellationToken).ConfigureAwait(false);
        if (falha is not null)
        {
            return falha;
        }

        var lidas = JsonLdParser.Extrair(html!);
        var vendaveis = lidas.Where(o => o.Disponibilidade != Disponibilidade.ForaDeEstoque).ToList();
        if (vendaveis.Count == 0)
        {
            return ResultadoColeta.Falhou(
                FalhaDaFonte.ItemIndisponivel,
                lidas.Count == 0 ? "página sem Product/Offer em JSON-LD" : "oferta fora de estoque");
        }

        var agora = _relogio.GetUtcNow();
        return ResultadoColeta.Ok(vendaveis.Select(o => new OfertaBruta(
            url.Host, url, o.Nome, o.Preco, o.Moeda, agora, o.PrecoDe, o.Ean ?? item.Ean, o.Sku ?? item.Sku)));
    }

    private async Task<(string? Html, ResultadoColeta? Falha)> BaixarAsync(Uri url, CancellationToken ct)
    {
        var tentativas = Math.Max(1, _opcoes.MaxTentativas);
        var espera = _opcoes.EsperaInicial;
        var falhaFinal = ResultadoColeta.Falhou(FalhaDaFonte.FonteIndisponivel);

        for (var tentativa = 1; tentativa <= tentativas; tentativa++)
        {
            TimeSpan? retryAfter = null;
            try
            {
                using var requisicao = new HttpRequestMessage(HttpMethod.Get, url);
                requisicao.Headers.UserAgent.ParseAdd(_opcoes.UserAgent);
                requisicao.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));

                using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limite.CancelAfter(_opcoes.TimeoutPorRequisicao);
                using var resposta = await _http.SendAsync(requisicao, HttpCompletionOption.ResponseHeadersRead, limite.Token)
                    .ConfigureAwait(false);

                var status = resposta.StatusCode;
                if (resposta.IsSuccessStatusCode)
                {
                    if (resposta.Content.Headers.ContentLength > _opcoes.TamanhoMaximoDaPagina)
                    {
                        return (null, ResultadoColeta.Falhou(FalhaDaFonte.ItemIndisponivel, "página grande demais"));
                    }

                    return (await resposta.Content.ReadAsStringAsync(limite.Token).ConfigureAwait(false), null);
                }

                retryAfter = LerRetryAfter(resposta);
                switch (status)
                {
                    case HttpStatusCode.NotFound or HttpStatusCode.Gone:
                        return (null, ResultadoColeta.Falhou(FalhaDaFonte.ItemIndisponivel, $"HTTP {(int)status}"));
                    case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                        return (null, ResultadoColeta.Falhou(FalhaDaFonte.Bloqueada, $"HTTP {(int)status}"));
                    case HttpStatusCode.TooManyRequests:
                        falhaFinal = ResultadoColeta.Falhou(FalhaDaFonte.Bloqueada, "HTTP 429", retryAfter);
                        break;
                    default:
                        if ((int)status < 500 && status != HttpStatusCode.RequestTimeout)
                        {
                            return (null, ResultadoColeta.Falhou(FalhaDaFonte.ItemIndisponivel, $"HTTP {(int)status}"));
                        }

                        falhaFinal = ResultadoColeta.Falhou(FalhaDaFonte.FonteIndisponivel, $"HTTP {(int)status}", retryAfter);
                        break;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                falhaFinal = ResultadoColeta.Falhou(FalhaDaFonte.FonteIndisponivel, "tempo esgotado");
            }
            catch (HttpRequestException ex)
            {
                falhaFinal = ResultadoColeta.Falhou(FalhaDaFonte.FonteIndisponivel, ex.GetType().Name);
            }

            // Espera longa pedida pelo servidor fica com o Coletor (TentarNovamenteApos), não com a coleta.
            if (tentativa == tentativas || retryAfter > _opcoes.EsperaMaxima)
            {
                break;
            }

            var pausa = retryAfter ?? espera;
            if (pausa > TimeSpan.Zero)
            {
                await Task.Delay(pausa, _relogio, ct).ConfigureAwait(false);
            }

            espera *= 2;
        }

        return (null, falhaFinal);
    }

    private TimeSpan? LerRetryAfter(HttpResponseMessage resposta)
    {
        var header = resposta.Headers.RetryAfter;
        if (header?.Delta is { } delta)
        {
            return delta;
        }

        if (header?.Date is { } data)
        {
            var resto = data - _relogio.GetUtcNow();
            return resto > TimeSpan.Zero ? resto : null;
        }

        return null;
    }
}
