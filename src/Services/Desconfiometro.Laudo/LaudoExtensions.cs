using Desconfiometro.BuildingBlocks.Mensageria;
using Desconfiometro.Contracts.V1;
using Desconfiometro.Domain;
using Desconfiometro.Laudo.Referencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Wolverine.EntityFrameworkCore;

namespace Desconfiometro.Laudo;

public static class LaudoExtensions
{
    /// <summary>
    /// Liga banco (schema <c>laudo</c>), motor e mensageria do serviço de laudo. O <see cref="ILaudoEngine"/> padrão é o
    /// <see cref="MotorDeReferencia"/> (ADR 0004); para trocar, registre outro <see cref="ILaudoEngine"/> no DI
    /// (antes ou depois desta chamada).
    /// </summary>
    public static IHostApplicationBuilder AddLaudo(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var banco = builder.Configuration.GetConnectionString(MensageriaExtensions.ConexaoBanco)
            ?? throw new InvalidOperationException($"Connection string '{MensageriaExtensions.ConexaoBanco}' ausente.");

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<ILaudoEngine, MotorDeReferencia>();
        builder.Services.AddDbContextWithWolverineIntegration<LaudoDbContext>(
            o => o.UseNpgsql(banco), LaudoDbContext.Schema);

        return builder.AddMensageria(
            "laudo",
            typeof(LaudoExtensions).Assembly,
            m => m.Consome<PrecoRegistrado>().Publica<LaudoEmitido>());
    }

    /// <summary>
    /// Rotas HTTP somente leitura do serviço de laudo. É por aqui que os outros serviços leem laudos: o schema
    /// <c>laudo</c> é só deste serviço.
    /// </summary>
    public static void MapLaudo(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapGet("/laudos/itens/{itemId:guid}/ultimo", async (Guid itemId, LaudoDbContext banco, CancellationToken ct) =>
        {
            LaudoGuardado? laudo;
            try
            {
                laudo = await banco.Laudos.AsNoTracking()
                    .Where(l => l.ItemId == itemId)
                    .OrderByDescending(l => l.EmitidoEm)
                    .FirstOrDefaultAsync(ct);
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                // Ainda não chegou nenhum preço, então a tabela não existe: equivale a "sem laudo".
                laudo = null;
            }

            return laudo is null
                ? Results.NotFound()
                : Results.Ok(new LaudoResposta(
                    laudo.LaudoId, laudo.ItemId, laudo.Veredito.ToString(), laudo.PrecoAtual, laudo.Moeda,
                    laudo.FaixaMinima, laudo.FaixaMaxima, laudo.Desvio, laudo.Motivo, laudo.EmitidoEm));
        })
        .WithName("UltimoLaudoDoItem");
    }
}

/// <summary>Corpo do <c>GET /laudos/itens/{itemId}/ultimo</c>.</summary>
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
