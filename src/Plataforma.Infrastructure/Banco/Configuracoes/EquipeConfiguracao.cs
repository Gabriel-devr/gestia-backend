using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Equipes;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class EquipeConfiguracao : IEntityTypeConfiguration<Equipe>
{
    public void Configure(EntityTypeBuilder<Equipe> builder)
    {
        builder.ToTable(nameof(Equipe));
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Nome).HasMaxLength(Equipe.TamanhoNome).EmPortugues();
        builder.Property(x => x.NomeNormalizado).MinusculasDe(nameof(Equipe.Nome));
        builder.Property(x => x.Descricao).HasMaxLength(Equipe.TamanhoDescricao);
        builder.HasIndex(x => new { x.OrganizacaoId, x.NomeNormalizado }).IsUnique();
        builder.HasOne(x => x.Organizacao).WithMany()
            .HasForeignKey(x => x.OrganizacaoId).OnDelete(DeleteBehavior.Restrict);
    }
}
