extern alias LaudoServico;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LaudoServico::Desconfiometro.Laudo;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Veredito = Desconfiometro.Domain.Veredito;

namespace Desconfiometro.IntegrationTests;

/// <summary>
/// API de watchlist e laudo sob demanda, com Postgres real em container. A API lê laudos pelo HTTP do serviço de laudo
/// (aqui um host real em Kestrel, achado pela API por service discovery configurado), nunca pelo schema dele.
/// </summary>
public sealed class WatchlistApiTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();
    private WebApplicationFactory<Program> _fabrica = null!;
    private WebApplication _laudoServico = null!;
    private HttpClient _cliente = null!;
    private HttpClient _clienteLaudo = null!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);

        var laudo = WebApplication.CreateBuilder();
        laudo.WebHost.UseUrls("http://127.0.0.1:0");
        laudo.Services.AddDbContext<LaudoDbContext>(o => o.UseNpgsql(_postgres.GetConnectionString()));
        _laudoServico = laudo.Build();
        _laudoServico.MapLaudo();
        await _laudoServico.StartAsync(TestContext.Current.CancellationToken);
        var enderecoLaudo = _laudoServico.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _clienteLaudo = new HttpClient { BaseAddress = new Uri(enderecoLaudo) };

        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:desconfiometro", _postgres.GetConnectionString());
            b.UseSetting("services:laudo:http:0", enderecoLaudo);
        });
        _cliente = _fabrica.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        _clienteLaudo.Dispose();
        await _laudoServico.DisposeAsync();
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Cadastra_item_e_devolve_o_laudo_guardado()
    {
        var ct = TestContext.Current.CancellationToken;
        var criado = await _cliente.PostAsJsonAsync("/itens", new { nome = "  Placa de vídeo X  " }, ct);
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        var corpo = await criado.Content.ReadFromJsonAsync<JsonElement>(ct);
        var id = corpo.GetProperty("itemId").GetGuid();
        Assert.Equal("Placa de vídeo X", corpo.GetProperty("nome").GetString());
        Assert.Equal($"/itens/{id}", criado.Headers.Location?.ToString());

        // Ainda sem laudo: 404 com explicação.
        Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync($"/itens/{id}/laudo", ct)).StatusCode);

        // O serviço de laudo guarda dois laudos; a API devolve o mais recente, lido pelo HTTP do serviço de laudo.
        await GuardarLaudosAsync(id, ct);
        var resposta = await _cliente.GetAsync($"/itens/{id}/laudo", ct);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var laudo = await resposta.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Joia", laudo.GetProperty("veredito").GetString());
        Assert.Equal(750m, laudo.GetProperty("precoAtual").GetDecimal());
        Assert.Equal("mais recente", laudo.GetProperty("motivo").GetString());
    }

    [Fact]
    public async Task Servico_de_laudo_da_404_sem_laudo_e_o_mais_recente_com_laudo()
    {
        var ct = TestContext.Current.CancellationToken;
        var item = Guid.NewGuid();
        await CriarTabelasDoLaudoAsync(ct);
        Assert.Equal(HttpStatusCode.NotFound, (await _clienteLaudo.GetAsync($"/laudos/itens/{item}/ultimo", ct)).StatusCode);

        await GuardarLaudosAsync(item, ct);
        var resposta = await _clienteLaudo.GetFromJsonAsync<JsonElement>($"/laudos/itens/{item}/ultimo", ct);

        Assert.Equal("Joia", resposta.GetProperty("veredito").GetString());
        Assert.Equal("mais recente", resposta.GetProperty("motivo").GetString());
    }

    [Fact]
    public async Task Laudo_de_item_desconhecido_da_404()
    {
        var resposta = await _cliente.GetAsync($"/itens/{Guid.NewGuid()}/laudo", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Item_sem_nome_e_rejeitado(string nome)
    {
        var resposta = await _cliente.PostAsJsonAsync("/itens", new { nome }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task OpenApi_descreve_os_dois_endpoints()
    {
        var ct = TestContext.Current.CancellationToken;
        var documento = await _cliente.GetFromJsonAsync<JsonElement>("/openapi/v1.json", ct);

        var caminhos = documento.GetProperty("paths");
        Assert.True(caminhos.TryGetProperty("/itens", out _));
        Assert.True(caminhos.TryGetProperty("/itens/{id}/laudo", out _));
    }

    private LaudoDbContext NovoBancoDoLaudo()
        => new(new DbContextOptionsBuilder<LaudoDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    private async Task CriarTabelasDoLaudoAsync(CancellationToken ct)
    {
        await using var banco = NovoBancoDoLaudo();
        // O banco já existe (a API criou o schema dela), então EnsureCreated não faria nada: cria só as tabelas do laudo.
        await ((IInfrastructure<IServiceProvider>)banco).Instance.GetRequiredService<IRelationalDatabaseCreator>().CreateTablesAsync(ct);
    }

    private async Task GuardarLaudosAsync(Guid item, CancellationToken ct)
    {
        try
        {
            await CriarTabelasDoLaudoAsync(ct);
        }
        catch (Npgsql.PostgresException e) when (e.SqlState == Npgsql.PostgresErrorCodes.DuplicateTable)
        {
            // Já criadas no mesmo teste.
        }

        await using var banco = NovoBancoDoLaudo();
        var agora = DateTimeOffset.UtcNow;
        banco.Laudos.Add(Laudo(item, Veredito.Normal, 1000m, "antigo", agora.AddHours(-2)));
        banco.Laudos.Add(Laudo(item, Veredito.Joia, 750m, "mais recente", agora));
        await banco.SaveChangesAsync(ct);
    }

    private static LaudoGuardado Laudo(Guid item, Veredito veredito, decimal preco, string motivo, DateTimeOffset em) => new()
    {
        LaudoId = Guid.NewGuid(),
        OfertaId = Guid.NewGuid(),
        ItemId = item,
        Veredito = veredito,
        PrecoAtual = preco,
        Moeda = "BRL",
        Motivo = motivo,
        EmitidoEm = em,
    };
}
