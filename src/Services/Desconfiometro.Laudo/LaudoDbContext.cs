using Desconfiometro.Domain;
using Microsoft.EntityFrameworkCore;

namespace Desconfiometro.Laudo;

/// <summary>Banco do serviço de laudo: schema <c>laudo</c>, junto com a outbox e a inbox do Wolverine.</summary>
public sealed class LaudoDbContext(DbContextOptions<LaudoDbContext> opcoes) : DbContext(opcoes)
{
    public const string Schema = "laudo";

    public DbSet<PontoGuardado> Pontos => Set<PontoGuardado>();

    public DbSet<LaudoGuardado> Laudos => Set<LaudoGuardado>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<PontoGuardado>(e =>
        {
            e.ToTable("pontos_de_preco");
            e.HasKey(p => p.OfertaId);
            e.Property(p => p.OfertaId).ValueGeneratedNever();
            e.Property(p => p.Moeda).IsRequired();
            e.Property(p => p.Loja).IsRequired();
            e.HasIndex(p => new { p.ItemId, p.Data });
        });
        modelBuilder.Entity<LaudoGuardado>(e =>
        {
            e.ToTable("laudos_emitidos");
            e.HasKey(l => l.LaudoId);
            e.Property(l => l.LaudoId).ValueGeneratedNever();
            e.Property(l => l.Veredito).HasConversion<string>().IsRequired();
            e.Property(l => l.Motivo).IsRequired();
            e.Property(l => l.Moeda).IsRequired();
            e.HasIndex(l => l.OfertaId).IsUnique();
            e.HasIndex(l => new { l.ItemId, l.EmitidoEm });
        });
    }
}

/// <summary>
/// Um preço registrado de um item. A chave é o id da oferta: é ela que impede o mesmo
/// <c>PrecoRegistrado</c> de entrar duas vezes no histórico.
/// </summary>
public sealed class PontoGuardado
{
    public Guid OfertaId { get; set; }

    public Guid ItemId { get; set; }

    public decimal Valor { get; set; }

    public string Moeda { get; set; } = "";

    public string Loja { get; set; } = "";

    public DateTimeOffset Data { get; set; }
}

/// <summary>Laudo emitido para um preço. Um por oferta (índice único em <see cref="OfertaId"/>).</summary>
public sealed class LaudoGuardado
{
    public Guid LaudoId { get; set; }

    public Guid OfertaId { get; set; }

    public Guid ItemId { get; set; }

    public Veredito Veredito { get; set; }

    public decimal PrecoAtual { get; set; }

    public string Moeda { get; set; } = "";

    public decimal? FaixaMinima { get; set; }

    public decimal? FaixaMaxima { get; set; }

    public decimal Desvio { get; set; }

    public string Motivo { get; set; } = "";

    public DateTimeOffset EmitidoEm { get; set; }

    /// <summary>Se o laudo virou <c>LaudoEmitido</c> na fila (ver <see cref="PrecoRegistradoHandler.DeveAlertar"/>).</summary>
    public bool Publicado { get; set; }
}
