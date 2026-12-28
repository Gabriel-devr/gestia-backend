using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Equipes;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class MembroEquipeConfiguracao : IEntityTypeConfiguration<MembroEquipe>
{
    public void Configure(EntityTypeBuilder<MembroEquipe> builder)
    {
        builder.ToTable(
            nameof(MembroEquipe), t => t.AceitarSo<PapelEquipe>(nameof(MembroEquipe.Papel)));
        builder.HasKey(x => new { x.EquipeId, x.UsuarioId });
        // De dois pedidos que encerram ou reabrem o mesmo vínculo, só o primeiro grava.
        builder.Property(x => x.SaiuEm).IsConcurrencyToken();
        builder.HasIndex(x => x.UsuarioId).HasFilter("\"SaiuEm\" IS NULL");
        builder.HasOne(x => x.Equipe).WithMany()
            .HasForeignKey(x => x.EquipeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Usuario).WithMany()
            .HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
