using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;

namespace Plataforma.Api.Erros;

/// <summary>Monta todos os corpos de erro da API.</summary>
public static class Problemas
{
    public const string TipoDeConteudo = "application/problem+json";

    public static Problema De(Falha falha) => (falha.Tipo switch
    {
        TipoFalha.Validacao => Criar(StatusCodes.Status400BadRequest, falha.Detalhe),
        TipoFalha.NaoAutenticado => Criar(StatusCodes.Status401Unauthorized, falha.Detalhe),
        TipoFalha.SemPermissao => Criar(StatusCodes.Status403Forbidden, falha.Detalhe),
        TipoFalha.NaoEncontrado => Criar(StatusCodes.Status404NotFound, falha.Detalhe),
        TipoFalha.Conflito => Criar(StatusCodes.Status409Conflict, falha.Detalhe),
        TipoFalha.ArmazenamentoIndisponivel => ForaDoAr("Armazenamento indisponível", falha.Detalhe),
        TipoFalha.AssistenteIndisponivel => ForaDoAr("Assistente indisponível", falha.Detalhe),
        TipoFalha.TempoEsgotado => Criar(StatusCodes.Status504GatewayTimeout, falha.Detalhe),
        _ => throw new ArgumentOutOfRangeException(nameof(falha), falha.Tipo, null),
    }) with
    {
        Errors = falha.Erros,
        Codigo = falha.Codigo,
    };

    /// <summary>Erro que veio do framework, e não de um caso de uso.</summary>
    public static Problema DoFramework(int status, HttpRequest pedido) => status switch
    {
        // A tela de envio só trata 400 e 409, por isso o 413 não sai daqui.
        StatusCodes.Status413PayloadTooLarge when pedido.HasFormContentType =>
            De(Falha.DeCampos(("arquivo", FalhasDeDocumento.ArquivoGrande))),
        StatusCodes.Status400BadRequest or StatusCodes.Status413PayloadTooLarge =>
            Criar(StatusCodes.Status400BadRequest, "Dados inválidos."),
        StatusCodes.Status401Unauthorized => Criar(status, "Entre de novo para continuar."),
        StatusCodes.Status403Forbidden => Criar(status, "Seu papel não permite esta ação."),
        StatusCodes.Status404NotFound => Criar(status, "Este endereço não existe."),
        StatusCodes.Status429TooManyRequests =>
            Criar(status, "Muitas tentativas. Aguarde um minuto e tente de novo."),
        StatusCodes.Status500InternalServerError =>
            Criar(status, "Algo deu errado. Tente de novo em instantes."),
        _ => Criar(status, null),
    };

    public static Task EscreverAsync(HttpContext contexto, Problema problema)
    {
        contexto.Response.StatusCode = problema.Status;
        return contexto.Response.WriteAsJsonAsync(
            problema, options: null, TipoDeConteudo, contexto.RequestAborted);
    }

    private static Problema Criar(int status, string? detalhe) => new(status, Titulo(status))
    {
        Detail = detalhe,
    };

    /// <summary>O título diz qual dos serviços externos falhou: o status é o mesmo.</summary>
    private static Problema ForaDoAr(string titulo, string detalhe) =>
        new(StatusCodes.Status503ServiceUnavailable, titulo) { Detail = detalhe };

    private static string Titulo(int status) => status switch
    {
        400 => "Dados inválidos",
        401 => "Não autenticado",
        403 => "Sem permissão",
        404 => "Não encontrado",
        405 => "Método não permitido",
        409 => "Conflito",
        415 => "Formato não aceito",
        429 => "Muitas tentativas",
        500 => "Erro interno",
        504 => "Tempo esgotado",
        _ => "Erro",
    };
}
