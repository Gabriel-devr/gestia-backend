using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class LogAuditoriaConfiguracao : IEntityTypeConfiguration<LogAuditoria>
{
    public void Configure(EntityTypeBuilder<LogAuditoria> builder)
    {
        builder.ToTable(
            nameof(LogAuditoria), t => t.AceitarSo<AcaoAuditoria>(nameof(LogAuditoria.Acao)));
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Entidade).HasMaxLength(50);
        builder.Property(x => x.Dados).HasColumnType("jsonb");
        builder.HasIndex(x => new { x.OrganizacaoId, x.CriadoEm }).IsDescending(false, true);
        builder.HasIndex(x => new { x.Entidade, x.EntidadeId });
        builder.HasOne<Organizacao>().WithMany()
            .HasForeignKey(x => x.OrganizacaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
