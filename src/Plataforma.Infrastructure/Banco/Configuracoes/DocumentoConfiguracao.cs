using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class DocumentoConfiguracao : IEntityTypeConfiguration<Documento>
{
    public void Configure(EntityTypeBuilder<Documento> builder)
    {
        builder.ToTable(nameof(Documento), t =>
        {
            t.AceitarSo<TipoDocumento>(nameof(Documento.Tipo));
            t.AceitarSo<StatusDocumento>(nameof(Documento.Status));
            t.AceitarSo<StatusIndexacao>(nameof(Documento.StatusIndexacao));
            t.HasCheckConstraint(
                "CK_Documento_TamanhoBytes",
                $"\"TamanhoBytes\" BETWEEN 1 AND {Documento.TamanhoMaximoBytes}");
            t.HasCheckConstraint(
                "CK_Documento_TotalPaginas",
                "\"StatusIndexacao\" <> 'Indexado' OR (\"TotalPaginas\" IS NOT NULL AND \"TotalPaginas\" >= 1)");
            t.HasCheckConstraint(
                "CK_Documento_ErroIndexacao",
                "(\"StatusIndexacao\" = 'Erro') = (\"ErroIndexacao\" IS NOT NULL)");
            t.HasCheckConstraint(
                "CK_Documento_IndexadoEm",
                "(\"StatusIndexacao\" = 'Indexado') = (\"IndexadoEm\" IS NOT NULL)");
            t.HasCheckConstraint(
                "CK_Documento_IndexarAPartirDe",
                "(\"StatusIndexacao\" IN ('Pendente', 'Processando')) = (\"IndexarAPartirDe\" IS NOT NULL)");
        });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Titulo).HasMaxLength(Documento.TamanhoTitulo);
        // De dois pedidos que substituem, revogam ou reativam o mesmo documento, só o primeiro grava. A
        // indexação não mexe nesta coluna e segue sem conflito.
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.Property(x => x.NomeArquivo).HasMaxLength(Documento.TamanhoNomeArquivo);
        builder.Property(x => x.CaminhoStorage).HasMaxLength(300);
        builder.Property(x => x.MimeType).HasMaxLength(100);
        builder.Property(x => x.HashSha256).HasMaxLength(64);
        builder.Property(x => x.ErroIndexacao).HasMaxLength(Documento.TamanhoErro);

        // Um arquivo que falhou ou foi substituído pode ser enviado de novo.
        builder.HasIndex(x => new { x.EquipeId, x.HashSha256 }).IsUnique()
            .HasFilter("\"Status\" <> 'Substituido' AND \"StatusIndexacao\" <> 'Erro'");
        builder.HasIndex(x => x.SubstituiDocumentoId).IsUnique();
        builder.HasIndex(x => new { x.EquipeId, x.CriadoEm }).IsDescending(false, true);
        builder.HasIndex(x => x.IndexarAPartirDe)
            .HasFilter("\"StatusIndexacao\" IN ('Pendente', 'Processando')");

        builder.HasOne(x => x.Equipe).WithMany()
            .HasForeignKey(x => x.EquipeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.EnviadoPor).WithMany()
            .HasForeignKey(x => x.EnviadoPorId).OnDelete(DeleteBehavior.Restrict);
        // A equipe entra na chave para o banco recusar a troca por um documento de outra.
        builder.HasOne<Documento>().WithOne()
            .HasForeignKey<Documento>(x => new { x.SubstituiDocumentoId, x.EquipeId })
            .HasPrincipalKey<Documento>(x => new { x.Id, x.EquipeId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
