using System.Diagnostics;

namespace Desconfiometro.Coleta.Contrato;

/// <summary>
/// As regras do contrato de fontes, como funções. As classes base <see cref="ContratoDeFonteDeItem"/> e
/// <see cref="ContratoDeFonteDeFeed"/> as chamam; os testes da própria suite (fonte quebrada) as chamam direto.
/// Cada método lança <see cref="ContratoVioladoException"/> ao achar violação.
/// </summary>
public static class VerificadorDeContrato
{
    /// <summary>Quanto tempo uma fonte tem para reagir ao cancelamento.</summary>
    public static readonly TimeSpan PrazoDeCancelamento = TimeSpan.FromSeconds(5);

    /// <summary>Quantas ofertas de um feed a suite lê antes de parar.</summary>
    public const int OfertasDoFeedLidas = 5;

    // ---- regras de oferta ----

    /// <summary>Lista as violações de uma oferta. Vazia quando a oferta é válida.</summary>
    public static IReadOnlyList<string> ValidarOferta(OfertaBruta? oferta)
    {
        if (oferta is null)
        {
            return ["oferta nula"];
        }

        var violacoes = new List<string>();
        if (oferta.Preco <= 0)
        {
            violacoes.Add($"preço deve ser positivo (veio {oferta.Preco})");
        }

        if (string.IsNullOrWhiteSpace(oferta.Moeda))
        {
            violacoes.Add("moeda vazia");
        }

        if (oferta.Url is null || !oferta.Url.IsAbsoluteUri || oferta.Url.Scheme != Uri.UriSchemeHttps)
        {
            violacoes.Add($"URL deve ser absoluta e https (veio '{oferta.Url}')");
        }

        if (oferta.ColetadaEm == default)
        {
            violacoes.Add("momento da coleta não preenchido");
        }

        if (string.IsNullOrWhiteSpace(oferta.Loja))
        {
            violacoes.Add("loja vazia");
        }

        if (string.IsNullOrWhiteSpace(oferta.Titulo))
        {
            violacoes.Add("título vazio");
        }

        if (oferta.PrecoDe is <= 0)
        {
            violacoes.Add($"preço 'de' informado deve ser positivo (veio {oferta.PrecoDe})");
        }

        return violacoes;
    }

    public static void VerificarOfertas(string fonte, IReadOnlyCollection<OfertaBruta> ofertas)
    {
        ArgumentNullException.ThrowIfNull(ofertas);
        var violacoes = ofertas
            .SelectMany((o, i) => ValidarOferta(o).Select(v => $"oferta #{i}: {v}"))
            .ToList();
        if (violacoes.Count > 0)
        {
            throw ContratoVioladoException.De(fonte, violacoes);
        }
    }

    public static void VerificarId(IPriceSource fonte)
    {
        ArgumentNullException.ThrowIfNull(fonte);
        var id = fonte.Id;
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || id.Any(char.IsUpper) || id.Any(char.IsWhiteSpace))
        {
            throw ContratoVioladoException.De(id ?? "(nulo)", ["Id deve ser não vazio, minúsculo e sem espaços"]);
        }

        if (fonte.Id != id)
        {
            throw ContratoVioladoException.De(id, ["Id deve ser estável entre leituras"]);
        }
    }

    // ---- fonte por item ----

    /// <summary>Coleta um item que a fonte conhece: tem de dar sucesso, com ofertas válidas.</summary>
    public static async Task VerificarColetaDeItemAsync(IItemPriceSource fonte, ItemMonitorado itemConhecido)
    {
        ArgumentNullException.ThrowIfNull(fonte);
        var resultado = await ColetarSemVazarAsync(fonte, itemConhecido, CancellationToken.None);
        if (!resultado.Sucesso)
        {
            throw ContratoVioladoException.De(fonte.Id, [$"item conhecido deveria coletar, veio falha {resultado.Falha}"]);
        }

        if (resultado.Ofertas.Count == 0)
        {
            throw ContratoVioladoException.De(fonte.Id, ["item conhecido deveria devolver ao menos uma oferta"]);
        }

        VerificarOfertas(fonte.Id, resultado.Ofertas);
    }

    /// <summary>Com o token já cancelado, a fonte lança <see cref="OperationCanceledException"/> e não faz o trabalho.</summary>
    public static async Task VerificarCancelamentoDeItemAsync(IItemPriceSource fonte, ItemMonitorado item)
    {
        ArgumentNullException.ThrowIfNull(fonte);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        try
        {
            await fonte.ColetarAsync(item, cts.Token).AsTask().WaitAsync(PrazoDeCancelamento);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (TimeoutException)
        {
            throw ContratoVioladoException.De(fonte.Id, [$"não reagiu ao cancelamento em {PrazoDeCancelamento.TotalSeconds}s"]);
        }
        catch (Exception ex)
        {
            throw ContratoVioladoException.De(fonte.Id, [$"cancelamento deve lançar OperationCanceledException, lançou {ex.GetType().Name}"]);
        }

        throw ContratoVioladoException.De(fonte.Id, ["token cancelado deveria lançar OperationCanceledException, mas a coleta terminou normalmente"]);
    }

    /// <summary>
    /// Fonte configurada para falhar com <paramref name="esperada"/>: tem de devolver <see cref="ResultadoColeta"/>
    /// com essa falha, sem ofertas e sem exceção.
    /// </summary>
    public static async Task VerificarFalhaDeItemAsync(IItemPriceSource fonteComFalha, ItemMonitorado item, FalhaDaFonte esperada)
    {
        ArgumentNullException.ThrowIfNull(fonteComFalha);
        var resultado = await ColetarSemVazarAsync(fonteComFalha, item, CancellationToken.None);
        var violacoes = new List<string>();
        if (resultado.Falha != esperada)
        {
            violacoes.Add($"esperava falha {esperada}, veio {resultado.Falha?.ToString() ?? "sucesso"}");
        }

        if (resultado.Ofertas.Count > 0)
        {
            violacoes.Add("resultado com falha não pode trazer ofertas");
        }

        if (violacoes.Count > 0)
        {
            throw ContratoVioladoException.De(fonteComFalha.Id, violacoes);
        }
    }

    private static async Task<ResultadoColeta> ColetarSemVazarAsync(IItemPriceSource fonte, ItemMonitorado item, CancellationToken ct)
    {
        try
        {
            var resultado = await fonte.ColetarAsync(item, ct).AsTask().WaitAsync(TimeSpan.FromSeconds(30), ct);
            return resultado ?? throw ContratoVioladoException.De(fonte.Id, ["ColetarAsync devolveu nulo"]);
        }
        catch (ContratoVioladoException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new ContratoVioladoException(
                $"Fonte '{fonte.Id}' deixou escapar {ex.GetType().Name}: falha esperada volta em ResultadoColeta, nunca como exceção.", ex);
        }
    }

    // ---- fonte de feed ----

    /// <summary>Lê as primeiras ofertas do feed: todas válidas, e ao menos uma.</summary>
    public static async Task VerificarOfertasDoFeedAsync(IFeedPriceSource fonte)
    {
        ArgumentNullException.ThrowIfNull(fonte);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var lidas = new List<OfertaBruta>();
        try
        {
            await foreach (var oferta in fonte.OfertasAsync(cts.Token))
            {
                lidas.Add(oferta);
                if (lidas.Count >= OfertasDoFeedLidas)
                {
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is not ContratoVioladoException)
        {
            throw new ContratoVioladoException($"Fonte '{fonte.Id}' falhou ao ler o feed com {ex.GetType().Name}.", ex);
        }

        if (lidas.Count == 0)
        {
            throw ContratoVioladoException.De(fonte.Id, ["feed saudável deveria emitir ao menos uma oferta"]);
        }

        VerificarOfertas(fonte.Id, lidas);
    }

    /// <summary>Cancelar no meio do fluxo encerra o feed dentro do prazo, por término ou por <see cref="OperationCanceledException"/>.</summary>
    public static async Task VerificarCancelamentoDoFeedAsync(IFeedPriceSource fonte)
    {
        ArgumentNullException.ThrowIfNull(fonte);
        using var cts = new CancellationTokenSource();
        var leitura = LerAteCancelarAsync(fonte, cts);
        try
        {
            await leitura.WaitAsync(TimeSpan.FromSeconds(30) + PrazoDeCancelamento);
        }
        catch (TimeoutException)
        {
            throw ContratoVioladoException.De(fonte.Id, ["feed não parou depois do cancelamento"]);
        }
        catch (Exception ex) when (ex is not (ContratoVioladoException or OperationCanceledException))
        {
            throw new ContratoVioladoException(
                $"Fonte '{fonte.Id}' lançou {ex.GetType().Name} ao ser cancelada; deveria lançar OperationCanceledException ou terminar.", ex);
        }
        catch (OperationCanceledException)
        {
            // Esperado.
        }
    }

    private static async Task LerAteCancelarAsync(IFeedPriceSource fonte, CancellationTokenSource cts)
    {
        Stopwatch? desdeOCancelamento = null;
        try
        {
            await foreach (var _ in fonte.OfertasAsync(cts.Token))
            {
                if (desdeOCancelamento is null)
                {
                    desdeOCancelamento = Stopwatch.StartNew();
                    await cts.CancelAsync();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Esperado: o feed parou por cancelamento.
        }

        if (desdeOCancelamento is { Elapsed: var gasto } && gasto > PrazoDeCancelamento)
        {
            throw ContratoVioladoException.De(fonte.Id, [$"feed levou {gasto.TotalSeconds:F1}s para parar depois do cancelamento"]);
        }
    }

    /// <summary>
    /// Feed configurado para falhar com <paramref name="esperada"/>: só <see cref="FonteException"/> com essa falha é aceita.
    /// </summary>
    public static async Task VerificarFalhaDoFeedAsync(IFeedPriceSource fonteComFalha, FalhaDaFonte esperada)
    {
        ArgumentNullException.ThrowIfNull(fonteComFalha);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await foreach (var _ in fonteComFalha.OfertasAsync(cts.Token))
            {
            }
        }
        catch (FonteException ex)
        {
            if (ex.Falha != esperada)
            {
                throw ContratoVioladoException.De(fonteComFalha.Id, [$"esperava falha {esperada}, veio {ex.Falha}"]);
            }

            return;
        }
        catch (Exception ex) when (ex is not ContratoVioladoException)
        {
            throw new ContratoVioladoException(
                $"Fonte '{fonteComFalha.Id}' deixou escapar {ex.GetType().Name}: falha esperada de feed é FonteException.", ex);
        }

        throw ContratoVioladoException.De(fonteComFalha.Id, [$"esperava FonteException({esperada}), mas o feed terminou sem falhar"]);
    }
}