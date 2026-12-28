using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Acoes;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class AcaoConfiguracao : IEntityTypeConfiguration<Acao>
{
    public void Configure(EntityTypeBuilder<Acao> builder)
    {
        builder.ToTable(nameof(Acao), t =>
        {
            t.AceitarSo<StatusAcao>(nameof(Acao.Status));
            t.HasCheckConstraint(
                "CK_Acao_ConcluidaEm", "(\"Status\" = 'Concluida') = (\"ConcluidaEm\" IS NOT NULL)");
        });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Titulo).HasMaxLength(Acao.TamanhoTitulo);
        // Sem isto, concluir e cancelar ao mesmo tempo misturaria o status de um com a data do outro.
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.HasIndex(x => new { x.EquipeId, x.Prazo });
        builder.HasIndex(x => new { x.ResponsavelId, x.Prazo });

        builder.HasOne(x => x.Equipe).WithMany()
            .HasForeignKey(x => x.EquipeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Responsavel).WithMany()
            .HasForeignKey(x => x.ResponsavelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CriadaPor).WithMany()
            .HasForeignKey(x => x.CriadaPorId).OnDelete(DeleteBehavior.Restrict);
        // A equipe entra na chave para o banco recusar a decisão de outra.
        builder.HasOne(x => x.Decisao).WithMany()
            .HasForeignKey(x => new { x.DecisaoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
