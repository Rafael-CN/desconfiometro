using Microsoft.EntityFrameworkCore;

namespace Desconfiometro.Agregador;

/// <summary>Banco do Agregador: schema <c>agregador</c>, junto com as tabelas de outbox e inbox do Wolverine.</summary>
public sealed class AgregadorDbContext(DbContextOptions<AgregadorDbContext> opcoes) : DbContext(opcoes)
{
    public const string Schema = "agregador";

    public DbSet<OfertaRecebida> OfertasRecebidas => Set<OfertaRecebida>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<OfertaRecebida>(e =>
        {
            e.ToTable("ofertas_recebidas");
            e.HasKey(o => o.OfertaId);
            e.Property(o => o.OfertaId).ValueGeneratedNever();
            e.Property(o => o.Loja).IsRequired();
            e.Property(o => o.Url).IsRequired();
            e.Property(o => o.Titulo).IsRequired();
            e.Property(o => o.Moeda).IsRequired();
        });
    }
}

/// <summary>Oferta já processada. A chave é o id da oferta: é ela que torna o consumidor idempotente.</summary>
public sealed class OfertaRecebida
{
    public Guid OfertaId { get; set; }

    public string Loja { get; set; } = "";

    public string Url { get; set; } = "";

    public string Titulo { get; set; } = "";

    public decimal Preco { get; set; }

    public string Moeda { get; set; } = "";

    public DateTimeOffset ColetadaEm { get; set; }

    /// <summary>Preço "de" anunciado (o riscado), quando a fonte informa.</summary>
    public decimal? PrecoDe { get; set; }

    public string? Ean { get; set; }

    public string? Sku { get; set; }

    public DateTimeOffset RecebidaEm { get; set; }
}
