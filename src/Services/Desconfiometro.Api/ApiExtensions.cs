using Desconfiometro.BuildingBlocks.Mensageria;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace Desconfiometro.Api;

public static class ApiExtensions
{
    /// <summary>
    /// Liga o banco da API. A connection string é lida só quando o contexto é usado, então o host sobe (e responde
    /// <c>/health</c>) mesmo sem banco configurado.
    /// </summary>
    public static IHostApplicationBuilder AddApi(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddDbContext<ApiDbContext>((sp, o) => o.UseNpgsql(
            sp.GetRequiredService<IConfiguration>().GetConnectionString(MensageriaExtensions.ConexaoBanco)
                ?? throw new InvalidOperationException($"Connection string '{MensageriaExtensions.ConexaoBanco}' ausente.")));
        builder.Services.AddHostedService<InicializadorDoBanco>();
        // "laudo" é resolvido pelo service discovery do Aspire (AddServiceDefaults); nos testes, por configuração.
        builder.Services.AddHttpClient<LaudoClient>(c => c.BaseAddress = new Uri("http://laudo"));
        builder.Services.AddOpenApi();
        return builder;
    }

    public static void MapApi(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapOpenApi();

        app.MapPost("/itens", async (NovoItem pedido, ApiDbContext banco, TimeProvider relogio, CancellationToken ct) =>
        {
            var nome = pedido.Nome?.Trim();
            if (string.IsNullOrEmpty(nome) || nome.Length > 200)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["nome"] = ["Informe um nome de até 200 caracteres."],
                });
            }

            var item = new ItemObservado { ItemId = Guid.NewGuid(), Nome = nome, CadastradoEm = relogio.GetUtcNow() };
            banco.Itens.Add(item);
            await banco.SaveChangesAsync(ct);
            return Results.Created($"/itens/{item.ItemId}", new ItemResposta(item.ItemId, item.Nome, item.CadastradoEm));
        })
        .WithName("CadastrarItem")
        .WithSummary("Põe um item na watchlist.")
        .Produces<ItemResposta>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        app.MapGet("/itens/{id:guid}/laudo", async (Guid id, ApiDbContext banco, LaudoClient laudos, CancellationToken ct) =>
        {
            if (!await banco.Itens.AnyAsync(i => i.ItemId == id, ct))
            {
                return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Item não está na watchlist.");
            }

            var laudo = await laudos.UltimoAsync(id, ct);
            return laudo is null
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Ainda não há laudo para este item.")
                : Results.Ok(laudo);
        })
        .WithName("ObterLaudo")
        .WithSummary("Laudo mais recente do item.")
        .Produces<LaudoResposta>()
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

/// <summary>Cria o schema e a tabela da watchlist se faltarem (a API ainda não usa migrations).</summary>
internal sealed class InicializadorDoBanco(IServiceProvider servicos, IConfiguration configuracao) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (configuracao.GetConnectionString(MensageriaExtensions.ConexaoBanco) is null)
        {
            return;
        }

        await using var escopo = servicos.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<ApiDbContext>();
        await banco.Database.ExecuteSqlRawAsync(
            """
            CREATE SCHEMA IF NOT EXISTS api;
            CREATE TABLE IF NOT EXISTS api.itens_observados (
                "ItemId" uuid PRIMARY KEY,
                "Nome" text NOT NULL,
                "CadastradoEm" timestamptz NOT NULL);
            """,
            cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Cliente HTTP do serviço de laudo (<c>GET /laudos/itens/{itemId}/ultimo</c>).</summary>
public sealed class LaudoClient(HttpClient http)
{
    /// <summary>Laudo mais recente do item, ou <c>null</c> se o serviço de laudo ainda não emitiu nenhum.</summary>
    public async Task<LaudoResposta?> UltimoAsync(Guid itemId, CancellationToken ct)
    {
        using var resposta = await http.GetAsync(new Uri($"/laudos/itens/{itemId}/ultimo", UriKind.Relative), ct);
        if (resposta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        resposta.EnsureSuccessStatusCode();
        return await resposta.Content.ReadFromJsonAsync<LaudoResposta>(ct);
    }
}

/// <summary>Corpo do <c>POST /itens</c>.</summary>
public sealed record NovoItem(string? Nome);

public sealed record ItemResposta(Guid ItemId, string Nome, DateTimeOffset CadastradoEm);

public sealed record LaudoResposta(
    Guid LaudoId,
    Guid ItemId,
    string Veredito,
    decimal PrecoAtual,
    string Moeda,
    decimal? FaixaMinima,
    decimal? FaixaMaxima,
    decimal Desvio,
    string Motivo,
    DateTimeOffset EmitidoEm);
