using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class DecisaoConfiguracao : IEntityTypeConfiguration<Decisao>
{
    private const string Avaliada = "\"Status\" IN ('Aprovada', 'Rejeitada', 'EmRevisao')";

    public void Configure(EntityTypeBuilder<Decisao> builder)
    {
        builder.ToTable(nameof(Decisao), t =>
        {
            t.AceitarSo<StatusDecisao>(nameof(Decisao.Status));
            t.HasCheckConstraint(
                "CK_Decisao_AvaliadaPorId", $"({Avaliada}) = (\"AvaliadaPorId\" IS NOT NULL)");
            t.HasCheckConstraint(
                "CK_Decisao_AvaliadaEm", $"({Avaliada}) = (\"AvaliadaEm\" IS NOT NULL)");
            t.HasCheckConstraint(
                "CK_Decisao_PropostaPorId", "\"AvaliadaPorId\" <> \"PropostaPorId\"");
            t.HasCheckConstraint(
                "CK_Decisao_ComentarioAvaliacao",
                "\"Status\" <> 'Rejeitada' OR \"ComentarioAvaliacao\" IS NOT NULL");
        });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Titulo).HasMaxLength(Decisao.TamanhoTitulo);
        // De duas avaliações simultâneas, só a primeira grava.
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.HasIndex(x => new { x.EquipeId, x.CriadoEm }).IsDescending(false, true);
        builder.HasIndex(x => new { x.EquipeId, x.Status });

        builder.HasOne(x => x.Equipe).WithMany()
            .HasForeignKey(x => x.EquipeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PropostaPor).WithMany()
            .HasForeignKey(x => x.PropostaPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.AvaliadaPor).WithMany()
            .HasForeignKey(x => x.AvaliadaPorId).OnDelete(DeleteBehavior.Restrict);
        // A equipe entra na chave para o banco recusar a pergunta de outra.
        builder.HasOne(x => x.ConsultaOrigem).WithMany()
            .HasForeignKey(x => new { x.ConsultaOrigemId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
