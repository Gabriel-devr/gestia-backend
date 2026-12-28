using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class PerguntaSugeridaConfiguracao : IEntityTypeConfiguration<PerguntaSugerida>
{
    public void Configure(EntityTypeBuilder<PerguntaSugerida> builder)
    {
        builder.ToTable(nameof(PerguntaSugerida));
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Pergunta).HasMaxLength(PerguntaSugerida.TamanhoPergunta);
        builder.HasIndex(x => x.EquipeId);
        builder.HasOne(x => x.Documento).WithMany()
            .HasForeignKey(x => new { x.DocumentoId, x.EquipeId })
            .HasPrincipalKey(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
