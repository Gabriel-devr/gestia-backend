using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class TrechoDocumentoConfiguracao : IEntityTypeConfiguration<TrechoDocumento>
{
    public void Configure(EntityTypeBuilder<TrechoDocumento> builder)
    {
        builder.ToTable(
            nameof(TrechoDocumento),
            t => t.HasCheckConstraint("CK_TrechoDocumento_Pagina", "\"Pagina\" >= 1"));
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Secao).HasMaxLength(TrechoDocumento.TamanhoSecao);
        builder.HasIndex(x => new { x.DocumentoId, x.Ordem }).IsUnique();
        builder.HasOne(x => x.Documento).WithMany()
            .HasForeignKey(x => new { x.DocumentoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
