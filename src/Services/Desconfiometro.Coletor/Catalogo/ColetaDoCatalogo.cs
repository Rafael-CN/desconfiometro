using Desconfiometro.Coleta;
using Microsoft.Extensions.Options;

namespace Desconfiometro.Coletor.Catalogo;

/// <summary>Resumo de uma rodada do catálogo.</summary>
public sealed record ResumoDaRodada(int Coletados, int Falhas, int Pulados);

/// <summary>
/// Uma rodada sobre o catálogo: cada produto vira <see cref="ItemMonitorado"/>, passa pela fonte de item e as ofertas
/// seguem como <c>OfertaColetada</c>. Os produtos são intercalados por loja e duas requisições à mesma loja ficam
/// separadas por pelo menos <see cref="ColetaDoCatalogoOptions.EspacamentoPorLoja"/>. Loja que bloqueia fica fora do
/// resto da rodada; as outras seguem.
/// </summary>
public sealed class ColetaDoCatalogo
{
    /// <summary>Chave da fonte de item usada pelo catálogo na injeção de dependência.</summary>
    public const string ChaveDaFonte = "catalogo";

    private readonly IItemPriceSource _fonte;
    private readonly IPublicadorDeOfertas _publicador;
    private readonly ColetaDoCatalogoOptions _opcoes;
    private readonly TimeProvider _relogio;
    private readonly ILogger _log;
    private readonly Func<TimeSpan, CancellationToken, Task> _esperar;
    private readonly Func<double> _sorteio;

    public ColetaDoCatalogo(
        IItemPriceSource fonte,
        IPublicadorDeOfertas publicador,
        IOptions<ColetaDoCatalogoOptions> opcoes,
        TimeProvider relogio,
        ILogger<ColetaDoCatalogo> log)
        : this(fonte, publicador, opcoes, relogio, log, esperar: null, sorteio: null)
    {
    }

    /// <summary>Construtor com as costuras de tempo e sorteio, para teste.</summary>
    public ColetaDoCatalogo(
        IItemPriceSource fonte,
        IPublicadorDeOfertas publicador,
        IOptions<ColetaDoCatalogoOptions> opcoes,
        TimeProvider relogio,
        ILogger log,
        Func<TimeSpan, CancellationToken, Task>? esperar,
        Func<double>? sorteio)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        _fonte = fonte ?? throw new ArgumentNullException(nameof(fonte));
        _publicador = publicador ?? throw new ArgumentNullException(nameof(publicador));
        _opcoes = opcoes.Value;
        _relogio = relogio ?? throw new ArgumentNullException(nameof(relogio));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _esperar = esperar ?? ((espera, ct) => Task.Delay(espera, _relogio, ct));
        _sorteio = sorteio ?? Random.Shared.NextDouble;
    }

    public async Task<ResumoDaRodada> ExecutarAsync(IReadOnlyList<ProdutoDoCatalogo> produtos, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(produtos);
        var ultimaPorLoja = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        var bloqueadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int coletados = 0, falhas = 0, pulados = 0;

        foreach (var produto in IntercalarPorLoja(produtos))
        {
            ct.ThrowIfCancellationRequested();
            var loja = produto.Url.Host;
            if (bloqueadas.Contains(loja))
            {
                pulados++;
                continue;
            }

            await EsperarVezDaLojaAsync(loja, ultimaPorLoja, ct);
            ultimaPorLoja[loja] = _relogio.GetUtcNow();
            try
            {
                var resultado = await _fonte.ColetarAsync(produto.ParaItem(), ct);
                if (!resultado.Sucesso)
                {
                    falhas++;
                    _log.FalhaNoItem(_fonte.Id, produto.Id, resultado.Falha, resultado.Detalhe);
                    if (resultado.Falha == FalhaDaFonte.Bloqueada)
                    {
                        bloqueadas.Add(loja); // Insistir piora: o resto desta loja fica para a próxima rodada.
                    }

                    continue;
                }

                foreach (var oferta in resultado.Ofertas)
                {
                    var evento = OfertaMapeamento.ParaEvento(oferta);
                    await _publicador.PublicarAsync(evento, ct);
                    _log.OfertaPublicada(_fonte.Id, evento.Loja, evento.Preco, evento.Moeda);
                }

                coletados++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Exceção que escapa da fonte é bug dela; um produto não derruba a rodada.
                falhas++;
                _log.ExcecaoNoItem(ex, _fonte.Id, produto.Id);
            }
        }

        return new ResumoDaRodada(coletados, falhas, pulados);
    }

    private async Task EsperarVezDaLojaAsync(string loja, Dictionary<string, DateTimeOffset> ultimaPorLoja, CancellationToken ct)
    {
        if (!ultimaPorLoja.TryGetValue(loja, out var ultima))
        {
            return;
        }

        var folga = TimeSpan.FromTicks((long)(_opcoes.VariacaoDoEspacamento.Ticks * Math.Clamp(_sorteio(), 0, 1)));
        var espera = ultima + _opcoes.EspacamentoPorLoja + folga - _relogio.GetUtcNow();
        if (espera > TimeSpan.Zero)
        {
            await _esperar(espera, ct);
        }
    }

    /// <summary>Ordena 1º de cada loja, 2º de cada loja e assim por diante, para as esperas de uma loja correrem enquanto as outras trabalham.</summary>
    public static IEnumerable<ProdutoDoCatalogo> IntercalarPorLoja(IEnumerable<ProdutoDoCatalogo> produtos)
    {
        ArgumentNullException.ThrowIfNull(produtos);
        var filas = produtos.GroupBy(p => p.Url.Host, StringComparer.OrdinalIgnoreCase).Select(g => new Queue<ProdutoDoCatalogo>(g)).ToList();
        while (filas.Any(f => f.Count > 0))
        {
            foreach (var fila in filas.Where(f => f.Count > 0))
            {
                yield return fila.Dequeue();
            }
        }
    }
}
