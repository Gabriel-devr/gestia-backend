using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal sealed class OrganizacaoConfiguracao : IEntityTypeConfiguration<Organizacao>
{
    public void Configure(EntityTypeBuilder<Organizacao> builder)
    {
        builder.ToTable(nameof(Organizacao), t =>
        {
            t.HasCheckConstraint("CK_Organizacao_Cnpj", "\"Cnpj\" ~ '^[A-Z0-9]{12}[0-9]{2}$'");
            t.AceitarSo<StatusOrganizacao>(nameof(Organizacao.Status));
        });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Nome).HasMaxLength(Organizacao.TamanhoNome).EmPortugues();
        builder.Property(x => x.Cnpj).HasMaxLength(Cnpj.Tamanho);
        builder.HasIndex(x => x.Cnpj).IsUnique();
    }
}
