using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Relatorios;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class RelatorioFonteConfiguracao : IEntityTypeConfiguration<RelatorioFonte>
{
    public void Configure(EntityTypeBuilder<RelatorioFonte> builder)
    {
        builder.ToTable(nameof(RelatorioFonte));
        builder.HasKey(x => new { x.RelatorioId, x.TrechoId });
        builder.HasIndex(x => new { x.RelatorioId, x.Ordem }).IsUnique();
        // A equipe entra nas duas chaves para o banco recusar o trecho de outra.
        builder.HasOne(x => x.Relatorio).WithMany(x => x.Fontes)
            .HasForeignKey(x => new { x.RelatorioId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Trecho).WithMany()
            .HasForeignKey(x => new { x.TrechoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
