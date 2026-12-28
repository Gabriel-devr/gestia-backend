using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Consultas;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class ConsultaConfiguracao : IEntityTypeConfiguration<Consulta>
{
    public void Configure(EntityTypeBuilder<Consulta> builder)
    {
        builder.ToTable(nameof(Consulta));
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Pergunta).HasMaxLength(Consulta.TamanhoPergunta);
        builder.HasIndex(x => new { x.EquipeId, x.CriadoEm }).IsDescending(false, true);
        builder.HasIndex(x => new { x.UsuarioId, x.EquipeId, x.CriadoEm })
            .IsDescending(false, false, true);
        builder.HasOne(x => x.Equipe).WithMany()
            .HasForeignKey(x => x.EquipeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Usuario).WithMany()
            .HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
