using Desconfiometro.Coleta;
using Desconfiometro.Coleta.Fake;
using Desconfiometro.Contracts.V1;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Desconfiometro.Coletor.Tests;

public sealed class ColetaWorkerTests
{
    private static readonly ColetorOptions.ItemConfigurado Item = new() { Id = Guid.NewGuid(), Nome = "Produto" };

    private static ColetaWorker Criar(IPublicadorDeOfertas publicador, params IPriceSource[] fontes) =>
        new(fontes, publicador, Options.Create(new ColetorOptions { Itens = [Item] }), TimeProvider.System, NullLogger<ColetaWorker>.Instance);

    [Fact]
    public async Task Ciclo_publica_as_ofertas_da_fonte_por_item()
    {
        var publicador = new PublicadorEmMemoria();
        await Criar(publicador, new FonteFake()).ExecutarCicloAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, publicador.Ofertas.Count);
        Assert.All(publicador.Ofertas, o =>
        {
            Assert.True(o.Preco > 0);
            Assert.StartsWith("https://", o.Url, StringComparison.Ordinal);
            Assert.NotEqual(Guid.Empty, o.OfertaId);
        });
    }

    [Fact]
    public async Task Fonte_que_falha_ou_lanca_nao_derruba_as_outras()
    {
        var publicador = new PublicadorEmMemoria();
        var worker = Criar(
            publicador,
            new FonteFake(new FonteFakeOpcoes { FalhaSimulada = FalhaDaFonte.Bloqueada }),
            new FonteQueLanca(),
            new FonteFake());

        await worker.ExecutarCicloAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, publicador.Ofertas.Count);
    }

    [Fact]
    public async Task Feed_publica_ofertas_ate_o_cancelamento()
    {
        var publicador = new PublicadorEmMemoria();
        var feed = new FonteFakeFeed(new FonteFakeOpcoes { IntervaloDoFeed = TimeSpan.FromMilliseconds(5) });
        var worker = new ColetaWorker(
            [feed],
            publicador,
            Options.Create(new ColetorOptions { Intervalo = TimeSpan.FromHours(1) }),
            TimeProvider.System,
            NullLogger<ColetaWorker>.Instance);

        await worker.StartAsync(TestContext.Current.CancellationToken);
        await SpinWait(() => publicador.Ofertas.Count >= 3);
        await worker.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(publicador.Ofertas.Count >= 3);
    }

    private static async Task SpinWait(Func<bool> condicao)
    {
        var limite = DateTime.UtcNow.AddSeconds(10);
        while (!condicao() && DateTime.UtcNow < limite)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private sealed class PublicadorEmMemoria : IPublicadorDeOfertas
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<OfertaColetada> _ofertas = new();

        public System.Collections.Concurrent.ConcurrentQueue<OfertaColetada> Ofertas => _ofertas;

        public Task PublicarAsync(OfertaColetada oferta, CancellationToken cancellationToken)
        {
            _ofertas.Enqueue(oferta);
            return Task.CompletedTask;
        }
    }

    private sealed class FonteQueLanca : IItemPriceSource
    {
        public string Id => "lanca";

        public ValueTask<ResultadoColeta> ColetarAsync(ItemMonitorado item, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("bug da fonte");
    }
}

public sealed class OfertaMapeamentoTests
{
    [Fact]
    public void Mapeia_campos_e_gera_id_novo_a_cada_coleta()
    {
        var bruta = new OfertaBruta("Loja", new Uri("https://loja.example/p"), "Produto", 9.9m, "BRL", DateTimeOffset.UnixEpoch.AddDays(1), 19.9m, "7891234567895", "SKU-1");

        var a = OfertaMapeamento.ParaEvento(bruta);
        var b = OfertaMapeamento.ParaEvento(bruta);

        Assert.Equal(("Loja", "https://loja.example/p", "Produto", 9.9m, "BRL"), (a.Loja, a.Url, a.Titulo, a.Preco, a.Moeda));
        Assert.Equal(bruta.ColetadaEm, a.ColetadaEm);
        Assert.Equal((19.9m, "7891234567895", "SKU-1"), (a.PrecoDe, a.Ean, a.Sku));
        Assert.NotEqual(a.OfertaId, b.OfertaId);
    }
}