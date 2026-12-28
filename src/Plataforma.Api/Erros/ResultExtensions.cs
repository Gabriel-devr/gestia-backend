using Plataforma.Application.Comum;

namespace Plataforma.Api.Erros;

/// <summary>Único ponto que transforma o desfecho de um caso de uso em resposta HTTP.</summary>
public static class ResultExtensions
{
    /// <summary>204, ou o erro.</summary>
    public static IResult ParaResposta(this Result resultado) =>
        resultado.Falha is { } falha ? Erro(falha) : TypedResults.NoContent();

    /// <summary>200 com o valor, ou o erro.</summary>
    public static IResult ParaResposta<T>(this Result<T> resultado) =>
        resultado.ParaResposta(valor => TypedResults.Ok(valor));

    /// <summary>A resposta escolhida para o valor, ou o erro.</summary>
    public static IResult ParaResposta<T>(this Result<T> resultado, Func<T, IResult> sucesso) =>
        resultado.Falha is { } falha ? Erro(falha) : sucesso(resultado.Valor);

    private static IResult Erro(Falha falha)
    {
        var problema = Problemas.De(falha);
        return TypedResults.Json(
            problema, contentType: Problemas.TipoDeConteudo, statusCode: problema.Status);
    }
}
