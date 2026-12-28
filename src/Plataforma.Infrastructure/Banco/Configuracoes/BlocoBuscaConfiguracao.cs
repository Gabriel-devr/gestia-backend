using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pgvector;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class BlocoBuscaConfiguracao : IEntityTypeConfiguration<BlocoBusca>
{
    public void Configure(EntityTypeBuilder<BlocoBusca> builder)
    {
        builder.ToTable(
            nameof(BlocoBusca),
            t => t.HasCheckConstraint(
                "CK_BlocoBusca_OrdemFinal", "\"OrdemFinal\" >= \"OrdemInicial\""));
        builder.Property(x => x.Id).ValueGeneratedNever();
        // Com o schema no nome, a migration não depende do search_path de quem a aplica.
        builder.Property(x => x.Embedding)
            .HasColumnType($"{PlataformaDbContext.EsquemaDeExtensoes}.vector({BlocoBusca.Dimensoes})")
            .HasConversion(
                v => new Vector(v),
                v => v.ToArray(),
                new ValueComparer<float[]>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, HashCode.Combine),
                    v => v.ToArray()));
        builder.HasIndex(x => new { x.DocumentoId, x.OrdemInicial }).IsUnique();
        builder.HasIndex(x => x.EquipeId);
        builder.HasOne(x => x.Documento).WithMany()
            .HasForeignKey(x => new { x.DocumentoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
