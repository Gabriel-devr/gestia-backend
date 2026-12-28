using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Consultas;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class CitacaoConsultaConfiguracao : IEntityTypeConfiguration<CitacaoConsulta>
{
    public void Configure(EntityTypeBuilder<CitacaoConsulta> builder)
    {
        builder.ToTable(nameof(CitacaoConsulta));
        builder.HasKey(x => new { x.ConsultaId, x.TrechoId });
        builder.HasIndex(x => new { x.ConsultaId, x.Ordem }).IsUnique();
        // A equipe entra nas duas chaves para o banco recusar o trecho de outra.
        builder.HasOne(x => x.Consulta).WithMany(x => x.Citacoes)
            .HasForeignKey(x => new { x.ConsultaId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Trecho).WithMany()
            .HasForeignKey(x => new { x.TrechoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
