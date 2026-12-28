using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class FonteDecisaoConfiguracao : IEntityTypeConfiguration<FonteDecisao>
{
    public void Configure(EntityTypeBuilder<FonteDecisao> builder)
    {
        builder.ToTable(nameof(FonteDecisao));
        builder.HasKey(x => new { x.DecisaoId, x.TrechoId });
        builder.HasIndex(x => new { x.DecisaoId, x.Ordem }).IsUnique();
        builder.HasIndex(x => x.DocumentoId);
        // A equipe entra nas duas chaves para o banco recusar o trecho de outra.
        builder.HasOne(x => x.Decisao).WithMany(x => x.Fontes)
            .HasForeignKey(x => new { x.DecisaoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Trecho).WithMany()
            .HasForeignKey(x => new { x.TrechoId, x.DocumentoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.DocumentoId, x.EquipeId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
