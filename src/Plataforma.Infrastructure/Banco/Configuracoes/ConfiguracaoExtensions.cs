using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Plataforma.Infrastructure.Banco.Configuracoes;

internal static class ConfiguracaoExtensions
{
    /// <summary>
    /// Ordena como o <c>localeCompare('pt-BR')</c> do site e faz o <c>lower()</c> do banco tratar
    /// letras acentuadas, seja qual for o idioma do servidor.
    /// </summary>
    private const string Portugues = "pt-BR-x-icu";

    public static PropertyBuilder<string> EmPortugues(this PropertyBuilder<string> coluna) =>
        coluna.UseCollation(Portugues);

    /// <summary>Coluna mantida pelo banco, para a unicidade não diferenciar maiúsculas.</summary>
    public static PropertyBuilder<string> MinusculasDe(
        this PropertyBuilder<string> coluna, string origem) =>
        coluna.HasComputedColumnSql($"lower(\"{origem}\")", stored: true);

    /// <summary>Recusa no banco qualquer texto que não seja um valor do enum.</summary>
    public static void AceitarSo<TEnum>(this TableBuilder tabela, string coluna)
        where TEnum : struct, Enum
    {
        var valores = string.Join(", ", Enum.GetNames<TEnum>().Select(v => $"'{v}'"));
        tabela.HasCheckConstraint(
            $"CK_{tabela.Name}_{coluna}", $"\"{coluna}\" IN ({valores})");
    }
}
