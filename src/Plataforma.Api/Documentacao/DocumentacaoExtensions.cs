using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Plataforma.Api.Erros;
using Plataforma.Application.Acesso;
using Plataforma.Application.Acoes;
using Plataforma.Application.Assistente;
using Plataforma.Application.Decisoes;
using Plataforma.Application.Documentos;
using Plataforma.Application.Empresas;
using Plataforma.Application.Equipes;
using Plataforma.Application.Relatorios;
using Plataforma.Application.Usuarios;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Api.Documentacao;

/// <summary>Deixa o documento gerado igual ao que a API faz de verdade.</summary>
internal static class DocumentacaoExtensions
{
    private const string Esquema = "bearer";
    private const string Erro = "ProblemDetails";

    /// <summary>Tipos que na documentação têm outro nome, o mesmo que o site usa.</summary>
    private static readonly Dictionary<Type, string> Nomes = new()
    {
        [typeof(Problema)] = Erro,
        [typeof(UsuarioLogado)] = "Usuario",
        [typeof(Membro)] = "MembroEquipe",
        [typeof(DocumentoDaEquipe)] = "Documento",
        [typeof(ConsultaDaEquipe)] = "Consulta",
        [typeof(DecisaoDaEquipe)] = "Decisao",
        [typeof(AcaoDaEquipe)] = "Acao",
        [typeof(RelatorioDaEquipe)] = "Relatorio",
        [typeof(ResumoDeRelatorio)] = "RelatorioResumo",
        [typeof(NumerosDoRelatorio)] = "NumerosDoPeriodo",
    };

    /// <summary>
    /// Esquemas sem campo nulo no JSON. Os de entrada são anuláveis no código para a falta deles virar a
    /// mensagem do campo, mas para quem chama são obrigatórios. No erro, o que é nulo não é escrito.
    /// </summary>
    private static readonly HashSet<string> SemNulos =
    [
        Erro,
        nameof(Credenciais),
        nameof(CadastrarEmpresa),
        nameof(NovaEmpresa),
        nameof(NovoAdmin),
        nameof(EsqueciSenha),
        nameof(RedefinirSenhaComToken),
        nameof(CriarEquipe),
        nameof(EditarEquipe),
        nameof(AdicionarMembro),
        nameof(CadastrarMembro),
        nameof(TrocarSenha),
        nameof(MudarSituacao),
        nameof(MudarStatusDoDocumento),
        nameof(Perguntar),
        nameof(ProporDecisao),
        nameof(AprovarDecisao),
        nameof(RejeitarDecisao),
        nameof(CriarAcao),
        nameof(MudarStatusDaAcao),
        nameof(GerarRelatorio),
        nameof(MudarStatusDaEmpresa),
    ];

    /// <summary>
    /// Ids, dias e enums de entrada, com o tipo que têm de verdade. No código são texto, para um valor inválido
    /// virar a mensagem do campo.
    /// </summary>
    private static readonly Dictionary<(Type Entrada, string Campo), Type> TiposDeEntrada = new()
    {
        [(typeof(AdicionarMembro), "usuarioId")] = typeof(Guid),
        [(typeof(AdicionarMembro), "papel")] = typeof(PapelEquipe),
        [(typeof(CadastrarMembro), "equipeId")] = typeof(Guid),
        [(typeof(CadastrarMembro), "papel")] = typeof(PapelEquipe),
        [(typeof(MudarStatusDoDocumento), "status")] = typeof(StatusEditavel),
        [(typeof(ProporDecisao), "trechoIds")] = typeof(Guid),
        [(typeof(ProporDecisao), "consultaOrigemId")] = typeof(Guid),
        [(typeof(CriarAcao), "responsavelId")] = typeof(Guid),
        [(typeof(CriarAcao), "prazo")] = typeof(DateOnly),
        [(typeof(CriarAcao), "decisaoId")] = typeof(Guid),
        [(typeof(MudarStatusDaAcao), "status")] = typeof(StatusAcao),
        [(typeof(GerarRelatorio), "periodoInicio")] = typeof(DateOnly),
        [(typeof(GerarRelatorio), "periodoFim")] = typeof(DateOnly),
        [(typeof(MudarStatusDaEmpresa), "status")] = typeof(StatusOrganizacao),
    };

    public static TBuilder ComErros<TBuilder>(this TBuilder rota, params int[] status)
        where TBuilder : IEndpointConventionBuilder
    {
        foreach (var codigo in status)
        {
            rota.WithMetadata(new ProducesResponseTypeMetadata(
                codigo, typeof(Problema), [Problemas.TipoDeConteudo]));
        }

        return rota;
    }

    /// <summary>
    /// Descreve um filtro do endereço com o tipo que ele tem de verdade. No código ele é texto, porque um
    /// valor desconhecido devolve a lista vazia, e não um erro.
    /// </summary>
    public static RouteHandlerBuilder ComFiltro<T>(this RouteHandlerBuilder rota, string nome) =>
        rota.AddOpenApiOperationTransformer((operacao, contexto, _) =>
        {
            var filtro = (OpenApiParameter)operacao.Parameters!.Single(p => p.Name == nome);
            filtro.Schema = typeof(T).IsEnum
                ? new OpenApiSchemaReference(typeof(T).Name, contexto.Document)
                : new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" };
            return Task.CompletedTask;
        });

    /// <summary>
    /// Descreve o formulário de envio de arquivo e dispensa o token antifalsificação: quem autentica o
    /// pedido é o cabeçalho, que outro site não consegue mandar.
    /// </summary>
    public static RouteHandlerBuilder ComArquivo(this RouteHandlerBuilder rota) =>
        rota.DisableAntiforgery().AddOpenApiOperationTransformer((operacao, contexto, _) =>
        {
            operacao.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["multipart/form-data"] = new()
                    {
                        Schema = new OpenApiSchema
                        {
                            Type = JsonSchemaType.Object,
                            Required = new HashSet<string> { "arquivo", "titulo", "tipo" },
                            Properties = new Dictionary<string, IOpenApiSchema>
                            {
                                ["arquivo"] = new OpenApiSchema
                                {
                                    Type = JsonSchemaType.String,
                                    // A biblioteca ainda não tem este campo, que é como o OpenAPI 3.1 marca um arquivo.
                                    Extensions = new Dictionary<string, IOpenApiExtension>
                                    {
                                        ["contentMediaType"] =
                                            new JsonNodeExtension("application/octet-stream"),
                                    },
                                    Description = "PDF ou DOCX, de até 20 MB",
                                },
                                ["titulo"] = new OpenApiSchema
                                {
                                    Type = JsonSchemaType.String,
                                    MaxLength = Documento.TamanhoTitulo,
                                },
                                ["tipo"] = new OpenApiSchemaReference(
                                    nameof(TipoDocumento), contexto.Document),
                            },
                        },
                        Encoding = new Dictionary<string, OpenApiEncoding>
                        {
                            ["arquivo"] = new()
                            {
                                ContentType =
                                    $"{FormatoDeArquivo.Pdf.MimeType}, {FormatoDeArquivo.Docx.MimeType}",
                            },
                        },
                    },
                },
            };
            return Task.CompletedTask;
        });

    public static IServiceCollection AddDocumentacao(this IServiceCollection services) =>
        services.AddOpenApi(o =>
        {
            o.CreateSchemaReferenceId = tipo => Nomes.TryGetValue(tipo.Type, out var nome)
                ? nome
                : OpenApiOptions.CreateDefaultSchemaReferenceId(tipo);
            o.AddDocumentTransformer((documento, _, _) =>
            {
                documento.Info.Title = "API da Gestia";
                documento.Components ??= new OpenApiComponents();
                documento.Components.SecuritySchemes ??=
                    new Dictionary<string, IOpenApiSecurityScheme>();
                documento.Components.SecuritySchemes[Esquema] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = Esquema,
                    BearerFormat = "JWT",
                };
                TirarNulos(documento);
                return Task.CompletedTask;
            });
            o.AddOperationTransformer(DescreverOperacao);
            o.AddSchemaTransformer(DescreverCampo);
        });

    private static Task DescreverOperacao(
        OpenApiOperation operacao,
        OpenApiOperationTransformerContext contexto,
        CancellationToken cancelamento)
    {
        if (!contexto.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            operacao.Security =
            [
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(Esquema, contexto.Document)] = [],
                },
            ];
        }

        // O corpo é opcional só para a leitura: sem ele, a resposta aponta os campos que faltam. Só o que
        // não tem campo obrigatório pode mesmo faltar.
        if (operacao.RequestBody is OpenApiRequestBody corpo)
        {
            foreach (var formato in corpo.Content?.Values ?? [])
            {
                formato.Schema = formato.Schema is { } esquema ? SemNulo(esquema) : null;
            }

            corpo.Required = corpo.Content?.Values.Any(f => f.Schema?.Required is { Count: > 0 }) == true;
        }

        if (operacao.Responses?.TryGetValue("429", out var recusa) == true
            && recusa is OpenApiResponse resposta)
        {
            resposta.Headers = new Dictionary<string, IOpenApiHeader>
            {
                ["Retry-After"] = new OpenApiHeader
                {
                    Description = "Segundos até poder tentar de novo",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.Integer },
                },
            };
        }

        return Task.CompletedTask;
    }

    private static Task DescreverCampo(
        OpenApiSchema esquema, OpenApiSchemaTransformerContext contexto, CancellationToken cancelamento)
    {
        // Os conversores de texto, de enum e de instante escondem o tipo de quem gera o documento.
        var tipo = contexto.JsonTypeInfo.Type;
        if (tipo.IsEnum || (esquema.Type is null
            && (tipo == typeof(string)
                || (Nullable.GetUnderlyingType(tipo) ?? tipo) == typeof(DateTimeOffset))))
        {
            esquema.Type = contexto.JsonPropertyInfo?.IsGetNullable == true
                ? JsonSchemaType.String | JsonSchemaType.Null
                : JsonSchemaType.String;
        }
        else if (tipo == typeof(IReadOnlyDictionary<string, string[]>))
        {
            esquema.AdditionalProperties = new OpenApiSchema
            {
                Type = JsonSchemaType.Array,
                Items = new OpenApiSchema { Type = JsonSchemaType.String },
            };
        }
        else if (tipo.IsAssignableTo(typeof(IEnumerable<string>)))
        {
            esquema.Items = new OpenApiSchema { Type = JsonSchemaType.String };
        }

        if (contexto.JsonPropertyInfo is { } campo
            && TiposDeEntrada.TryGetValue((campo.DeclaringType, campo.Name), out var real))
        {
            if (!real.IsEnum)
            {
                var valor = esquema.Items as OpenApiSchema ?? esquema;
                valor.Format = real == typeof(Guid) ? "uuid" : "date";
            }
            else
            {
                esquema.Enum = [.. Enum.GetNames(real).Select(nome => (JsonNode)nome)];
            }
        }

        return Task.CompletedTask;
    }

    private static void TirarNulos(OpenApiDocument documento)
    {
        var esquemas = documento.Components?.Schemas ?? new Dictionary<string, IOpenApiSchema>();
        foreach (var campos in esquemas
            .Where(e => SemNulos.Contains(e.Key))
            .Select(e => e.Value.Properties)
            .OfType<IDictionary<string, IOpenApiSchema>>())
        {
            foreach (var (nome, campo) in campos.ToList())
            {
                campos[nome] = SemNulo(campo);
            }
        }
    }

    private static IOpenApiSchema SemNulo(IOpenApiSchema esquema)
    {
        if (esquema is OpenApiSchema { OneOf: { } opcoes })
        {
            return opcoes.OfType<OpenApiSchemaReference>().Single();
        }

        if (esquema is OpenApiSchema simples)
        {
            simples.Type &= ~JsonSchemaType.Null;
        }

        return esquema;
    }
}
