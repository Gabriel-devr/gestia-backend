using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Relatorios;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class RelatorioConfiguracao : IEntityTypeConfiguration<Relatorio>
{
    public void Configure(EntityTypeBuilder<Relatorio> builder)
    {
        builder.ToTable(nameof(Relatorio), t =>
        {
            t.AceitarSo<TipoRelatorio>(nameof(Relatorio.Tipo));
            t.HasCheckConstraint("CK_Relatorio_PeriodoFim", "\"PeriodoFim\" >= \"PeriodoInicio\"");
        });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.ComplexProperty(x => x.Numeros, numeros =>
        {
            numeros.ToJson();
            foreach (var campo in typeof(NumerosDoPeriodo).GetProperties())
            {
                numeros.Property(campo.PropertyType, campo.Name)
                    .HasJsonPropertyName(JsonNamingPolicy.CamelCase.ConvertName(campo.Name));
            }
        });
        builder.HasIndex(x => new { x.EquipeId, x.CriadoEm }).IsDescending(false, true);

        builder.HasOne(x => x.Equipe).WithMany()
            .HasForeignKey(x => x.EquipeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.GeradoPor).WithMany()
            .HasForeignKey(x => x.GeradoPorId).OnDelete(DeleteBehavior.Restrict);
    }
}
