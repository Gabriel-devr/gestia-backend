using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class UsuarioConfiguracao : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable(nameof(Usuario), t =>
        {
            t.AceitarSo<PapelSistema>(nameof(Usuario.PapelSistema));
            t.HasCheckConstraint(
                "CK_Usuario_OrganizacaoId",
                "(\"PapelSistema\" = 'SuperAdmin') = (\"OrganizacaoId\" IS NULL)");
        });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Nome).HasMaxLength(Usuario.TamanhoNome).EmPortugues();
        builder.Property(x => x.Email).HasMaxLength(Usuario.TamanhoEmail).EmPortugues();
        builder.Property(x => x.EmailNormalizado).MinusculasDe(nameof(Usuario.Email));
        builder.Property(x => x.SenhaHash).HasMaxLength(200);
        builder.HasIndex(x => x.EmailNormalizado).IsUnique();
        builder.HasIndex(x => new { x.OrganizacaoId, x.Nome });
        builder.HasOne(x => x.Organizacao).WithMany()
            .HasForeignKey(x => x.OrganizacaoId).OnDelete(DeleteBehavior.Restrict);
    }
}
