using FluentValidation;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Documentos;

internal sealed class ValidadorDeEnvio : AbstractValidator<EnvioDeDocumento>
{
    private const string FormatoInvalido = "Envie um arquivo PDF ou DOCX.";

    public ValidadorDeEnvio()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Arquivo).Custom((arquivo, contexto) =>
        {
            if (Recusar(arquivo) is { } motivo)
            {
                contexto.AddFailure("arquivo", motivo);
            }
        });
        RuleFor(x => x.Titulo)
            .Obrigatorio("Informe o título.")
            .NoMaximo(Documento.TamanhoTitulo)
            .OverridePropertyName("titulo");
        RuleFor(x => x.Tipo)
            .Must(t => Leitura.Opcao<TipoDocumento>(t) is not null)
            .WithMessage("Escolha o tipo.")
            .OverridePropertyName("tipo");
    }

    private static string? Recusar(ArquivoRecebido? arquivo)
    {
        if (arquivo is null)
        {
            return "Escolha um arquivo.";
        }

        if (FormatoDeArquivo.De(arquivo.MimeType) is not { } formato)
        {
            return FormatoInvalido;
        }

        if (arquivo.TamanhoBytes == 0)
        {
            return "O arquivo está vazio.";
        }

        if (arquivo.TamanhoBytes > Documento.TamanhoMaximoBytes)
        {
            return FalhasDeDocumento.ArquivoGrande;
        }

        if (arquivo.Nome.Length > Documento.TamanhoNomeArquivo)
        {
            return $"O nome do arquivo passa de {Documento.TamanhoNomeArquivo} caracteres.";
        }

        using var conteudo = arquivo.Abrir();
        return Assinatura.Confere(formato, conteudo) ? null : FormatoInvalido;
    }
}

internal sealed class ValidadorDeStatusDoDocumento : AbstractValidator<MudarStatusDoDocumento>
{
    public ValidadorDeStatusDoDocumento() =>
        RuleFor(x => x.Status)
            .Must(s => Leitura.Opcao<StatusEditavel>(s) is not null)
            .WithMessage("Status inválido.")
            .OverridePropertyName("status");
}
