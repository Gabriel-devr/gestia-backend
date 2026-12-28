using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao;

/// <summary>
/// O que a API expõe. Rota nova entra nas duas tabelas de propósito: assim, ninguém a publica sem dizer
/// quem pode usá-la.
/// </summary>
public sealed class RotasTests
{
    private const string Publica = "pública";

    private static readonly string[] Esperadas =
    [
        $"DELETE /api/equipes/{{equipeId:guid}}/membros/{{usuarioId:guid}}: GestaoDaEquipe",
        $"GET /api/acoes/minhas: DaEmpresa",
        $"GET /api/empresa/painel: AdminDaEmpresa",
        $"GET /api/equipes/{{equipeId:guid}}/acoes: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/consultas/sugestoes: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/consultas/trechos-citados: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/consultas/{{id:guid}}: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/consultas: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/decisoes/{{id:guid}}: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/decisoes: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/documentos/{{id:guid}}/arquivo: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/documentos: LeituraDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/membros: GestaoDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/painel: DiretorDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/relatorios/{{id:guid}}: GestaoDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}/relatorios: GestaoDaEquipe",
        $"GET /api/equipes/{{equipeId:guid}}: GestaoDaEquipe",
        $"GET /api/equipes: DirecaoOuAdmin",
        $"GET /api/me: Logado",
        $"GET /api/plataforma/empresas: SuperAdmin",
        $"GET /api/usuarios/opcoes: DirecaoOuAdmin",
        $"GET /api/usuarios: AdminDaEmpresa",
        $"PATCH /api/equipes/{{equipeId:guid}}/acoes/{{id:guid}}/status: MembroDaEquipe",
        $"PATCH /api/equipes/{{equipeId:guid}}/documentos/{{id:guid}}/status: GestaoDaEquipe",
        $"PATCH /api/plataforma/empresas/{{id:guid}}/status: SuperAdmin",
        $"PATCH /api/usuarios/{{id:guid}}/senha: DaEmpresa",
        $"PATCH /api/usuarios/{{id:guid}}/status: AdminDaEmpresa",
        $"POST /api/auth/esqueci-senha: {Publica}",
        $"POST /api/auth/login: {Publica}",
        $"POST /api/auth/redefinir-senha: {Publica}",
        $"POST /api/auth/renovar: {Publica}",
        $"POST /api/auth/sair: {Publica}",
        $"POST /api/empresas/cadastro: {Publica}",
        $"POST /api/equipes/{{equipeId:guid}}/acoes: DiretorDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/consultas: LeituraDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/decisoes/{{id:guid}}/aprovar: DiretorDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/decisoes/{{id:guid}}/rejeitar: DiretorDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/decisoes: MembroDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/documentos/{{id:guid}}/substituir: GestaoDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/documentos: GestaoDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/membros: GestaoDaEquipe",
        $"POST /api/equipes/{{equipeId:guid}}/relatorios: DiretorDaEquipe",
        $"POST /api/equipes: DirecaoOuAdmin",
        $"POST /api/usuarios: DirecaoOuAdmin",
        $"PUT /api/equipes/{{equipeId:guid}}: AdminDaEmpresa",
    ];

    [Theory]
    [InlineData("Testes")]
    [InlineData("Development", "GET /openapi/{documentName}.json: " + Publica)]
    public async Task Toda_rota_declara_quem_pode_usa_la(string ambiente, params string[] outras)
    {
        await using var api = new ApiDeTeste(ambiente);
        // Um pedido garante que as rotas já foram montadas.
        await api.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        var rotas = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Cast<RouteEndpoint>()
            .Where(e => !e.RoutePattern.RawText!.StartsWith(
                RotasDeTeste.Prefixo, StringComparison.Ordinal))
            .SelectMany(Descrever)
            .Distinct();

        Assert.Equal(
            Esperadas.Append($"* /health: {Publica}").Concat(outras).Order(StringComparer.Ordinal),
            rotas.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Documento_descreve_as_respostas_e_a_autenticacao_de_cada_rota()
    {
        var documento = await LerDocumentoAsync();

        var rotas = documento.GetProperty("paths").EnumerateObject()
            .Where(p => !p.Name.StartsWith(RotasDeTeste.Prefixo, StringComparison.Ordinal))
            .SelectMany(p => p.Value.EnumerateObject().Select(o =>
                $"{o.Name} {p.Name} {string.Join(',', o.Value.GetProperty("responses")
                    .EnumerateObject().Select(r => r.Name))}"
                    + (o.Value.TryGetProperty("security", out _) ? " com token" : "")));

        Assert.Equal(
            [
                "delete /api/equipes/{equipeId}/membros/{usuarioId} 204,401,403,404,409 com token",
                "get /api/acoes/minhas 200,401,403 com token",
                "get /api/empresa/painel 200,401,403 com token",
                "get /api/equipes 200,401,403 com token",
                "get /api/equipes/{equipeId} 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/acoes 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/consultas 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/consultas/sugestoes 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/consultas/trechos-citados 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/consultas/{id} 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/decisoes 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/decisoes/{id} 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/documentos 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/documentos/{id}/arquivo 200,401,403,404,503,504 com token",
                "get /api/equipes/{equipeId}/membros 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/painel 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/relatorios 200,401,403,404 com token",
                "get /api/equipes/{equipeId}/relatorios/{id} 200,401,403,404 com token",
                "get /api/me 200,401 com token",
                "get /api/plataforma/empresas 200,401,403 com token",
                "get /api/usuarios 200,401,403 com token",
                "get /api/usuarios/opcoes 200,401,403 com token",
                "patch /api/equipes/{equipeId}/acoes/{id}/status 200,400,401,403,404 com token",
                "patch /api/equipes/{equipeId}/documentos/{id}/status 200,400,401,403,404,409 com token",
                "patch /api/plataforma/empresas/{id}/status 200,400,401,403,404 com token",
                "patch /api/usuarios/{id}/senha 204,400,401,403,404,409 com token",
                "patch /api/usuarios/{id}/status 200,400,401,403,404,409 com token",
                "post /api/auth/esqueci-senha 204,400,429",
                "post /api/auth/login 200,400,401,403,429",
                "post /api/auth/redefinir-senha 204,400,429",
                "post /api/auth/renovar 200,401,429",
                "post /api/auth/sair 204",
                "post /api/empresas/cadastro 201,400,409,429",
                "post /api/equipes 201,400,401,403,409 com token",
                "post /api/equipes/{equipeId}/acoes 201,400,401,403,404 com token",
                "post /api/equipes/{equipeId}/consultas 201,400,401,403,404,429,503,504 com token",
                "post /api/equipes/{equipeId}/decisoes 201,400,401,403,404 com token",
                "post /api/equipes/{equipeId}/decisoes/{id}/aprovar "
                    + "200,400,401,403,404,409 com token",
                "post /api/equipes/{equipeId}/decisoes/{id}/rejeitar "
                    + "200,400,401,403,404,409 com token",
                "post /api/equipes/{equipeId}/documentos 202,400,401,403,404,409,503,504 com token",
                "post /api/equipes/{equipeId}/documentos/{id}/substituir "
                    + "202,400,401,403,404,409,503,504 com token",
                "post /api/equipes/{equipeId}/membros 201,400,401,403,404,409 com token",
                "post /api/equipes/{equipeId}/relatorios 201,400,401,403,404,429,503,504 com token",
                "post /api/usuarios 201,400,401,403,404,409 com token",
                "put /api/equipes/{equipeId} 200,400,401,403,404,409 com token",
            ],
            rotas.Order(StringComparer.Ordinal));
        Assert.Equal(
            """{"type":"http","scheme":"bearer","bearerFormat":"JWT"}""",
            JsonSerializer.Serialize(
                documento.GetProperty("components").GetProperty("securitySchemes")
                    .GetProperty("bearer")));
    }

    [Fact]
    public async Task Documento_descreve_os_campos_como_o_site_os_conhece()
    {
        var documento = await LerDocumentoAsync();
        var esquemas = documento.GetProperty("components").GetProperty("schemas");

        Assert.Equal(
            "Credenciais",
            Tipo(documento.GetProperty("paths").GetProperty("/api/auth/login").GetProperty("post")
                .GetProperty("requestBody").GetProperty("content").GetProperty("application/json")
                .GetProperty("schema")));
        Assert.Equal(["email:string", "senha:string"], Campos("Credenciais"));
        Assert.Equal(["admin:NovoAdmin", "empresa:NovaEmpresa"], Campos("CadastrarEmpresa"));
        Assert.Equal(["token:string", "usuario:Usuario"], Campos("RespostaLogin"));
        Assert.Equal(
            [
                "email:string", "id:string", "nome:string", "organizacaoId:null|string",
                "papelSistema:PapelSistema",
            ],
            Campos("Usuario"));
        Assert.Equal(
            ["equipeId:string", "nome:string", "papel:PapelEquipe", "totalMembros:integer"],
            Campos("MinhaEquipe"));
        Assert.Equal(
            [
                "codigo:string", "detail:string", "errors:object", "status:integer", "title:string",
                "traceId:string",
            ],
            Campos("ProblemDetails"));
        Assert.Equal(
            [
                "ativo:boolean", "email:string", "entrouEm:string", "nome:string",
                "papel:PapelEquipe", "podeRedefinirSenha:boolean", "usuarioId:string",
            ],
            Campos("MembroEquipe"));
        Assert.Equal(["descricao:string", "membros:array", "nome:string"], Campos("CriarEquipe"));
        Assert.Equal(["ativo:boolean"], Campos("MudarSituacao"));
        Assert.Equal(
            [
                "criadoEm:string", "enviadoPor:Pessoa", "equipeId:string", "equipeNome:string",
                "erroIndexacao:null|string", "id:string", "mimeType:string", "nomeArquivo:string",
                "status:StatusDocumento", "statusIndexacao:StatusIndexacao",
                "substituiDocumentoId:null|string", "tamanhoBytes:integer", "tipo:TipoDocumento",
                "titulo:string",
            ],
            Campos("Documento"));
        Assert.Equal(["url:string"], Campos("ArquivoDocumento"));
        Assert.Equal(["pergunta:string"], Campos("Perguntar"));
        Assert.Equal(["pergunta"], Obrigatorios("Perguntar"));
        Assert.Equal(
            [
                "citacoes:array", "criadoEm:string", "encontrouEvidencia:boolean", "equipeId:string",
                "equipeNome:string", "id:string", "pergunta:string", "resposta:string", "usuario:Pessoa",
            ],
            Campos("Consulta"));
        Assert.Equal(
            [
                "alternativas:string", "avaliadaEm:null|string", "avaliadaPor:Pessoa|null",
                "comentarioAvaliacao:null|string", "consultaOrigemId:null|string", "contexto:string",
                "criadoEm:string", "equipeId:string", "equipeNome:string", "fontes:array", "id:string",
                "justificativa:string", "propostaPor:Pessoa", "status:StatusDecisao", "titulo:string",
            ],
            Campos("Decisao"));
        Assert.Equal(
            [
                "alternativas:string", "consultaOrigemId:string", "contexto:string",
                "justificativa:string", "titulo:string", "trechoIds:array de string",
            ],
            Campos("ProporDecisao"));
        Assert.Equal(["contexto", "justificativa", "titulo"], Obrigatorios("ProporDecisao"));
        Assert.Equal(
            "uuid",
            esquemas.GetProperty("ProporDecisao").GetProperty("properties").GetProperty("trechoIds")
                .GetProperty("items").GetProperty("format").GetString());
        Assert.Equal(["comentario:string"], Campos("AprovarDecisao"));
        Assert.Equal(["comentario"], Obrigatorios("RejeitarDecisao"));
        Assert.Equal(
            [
                "concluidaEm:null|string", "criadaPor:Pessoa", "criadoEm:string",
                "decisao:DecisaoDeOrigem|null", "descricao:string", "equipeId:string", "equipeNome:string",
                "id:string", "prazo:string", "responsavel:Pessoa", "status:StatusAcao", "titulo:string",
            ],
            Campos("Acao"));
        Assert.Equal(["prazo", "responsavelId", "titulo"], Obrigatorios("CriarAcao"));
        Assert.Equal(
            "date",
            esquemas.GetProperty("CriarAcao").GetProperty("properties").GetProperty("prazo")
                .GetProperty("format").GetString());
        Assert.Equal(
            ["Aberta", "EmAndamento", "Concluida", "Cancelada"],
            Valores(esquemas.GetProperty("MudarStatusDaAcao").GetProperty("properties")
                .GetProperty("status")));
        Assert.Equal(
            [
                "consultasNoMes:integer", "decisoesNoMes:integer", "documentos:integer",
                "documentosNoMes:integer", "equipes:integer", "usuarios:integer",
            ],
            Campos("TotaisDaEmpresa"));
        Assert.Equal(
            [
                "acoesAtrasadas:array", "acoesEmAndamento:array", "decisoesPendentes:array",
                "documentosComErro:array", "equipeId:string", "equipeNome:string", "totais:TotaisDaEquipe",
            ],
            Campos("PainelEquipe"));
        string[] doResumo =
        [
            "criadoEm:string", "equipeId:string", "equipeNome:string", "geradoPor:Pessoa", "id:string",
            "periodoFim:string", "periodoInicio:string", "tipo:TipoRelatorio",
        ];
        Assert.Equal(doResumo, Campos("RelatorioResumo"));
        Assert.Equal(
            doResumo.Concat(["conteudoMarkdown:string", "fontes:array", "numeros:NumerosDoPeriodo"])
                .Order(StringComparer.Ordinal),
            Campos("Relatorio"));
        Assert.Equal(
            [
                "acoes:integer", "acoesAtrasadas:integer", "acoesConcluidas:integer",
                "decisoesAguardando:integer", "decisoesAprovadas:integer", "decisoesPropostas:integer",
                "documentosEnviados:integer",
            ],
            Campos("NumerosDoPeriodo"));
        Assert.Equal(["periodoFim:string", "periodoInicio:string"], Campos("GerarRelatorio"));
        Assert.Equal(["periodoFim", "periodoInicio"], Obrigatorios("GerarRelatorio"));
        Assert.Equal(["Periodo"], Valores(esquemas.GetProperty("TipoRelatorio")));
        Assert.Equal(
            [
                "cnpj:string", "consultasNoMes:integer", "criadoEm:string", "id:string", "nome:string",
                "status:StatusOrganizacao", "totalDocumentos:integer", "totalUsuarios:integer",
            ],
            Campos("EmpresaDaPlataforma"));
        Assert.Equal(["status"], Obrigatorios("MudarStatusDaEmpresa"));
        Assert.Equal(
            ["Ativa", "Suspensa"],
            Valores(esquemas.GetProperty("MudarStatusDaEmpresa").GetProperty("properties")
                .GetProperty("status")));
        string[] doTrecho =
        [
            "antes:array de string", "depois:array de string", "documentoId:string", "documentoTitulo:string",
            "enviadoEm:string", "enviadoPor:Pessoa", "pagina:integer", "secao:null|string",
            "substituidoPor:Substituicao|null", "tipo:TipoDocumento", "totalPaginas:integer",
            "trecho:string", "trechoId:string", "vigencia:StatusDocumento",
        ];
        Assert.Equal(doTrecho, Campos("TrechoFonte"));
        Assert.Equal(doTrecho.Append("ordem:integer").Order(StringComparer.Ordinal), Campos("Citacao"));
        Assert.Equal(
            ["Vigente", "Revogado"],
            Valores(esquemas.GetProperty("MudarStatusDoDocumento").GetProperty("properties")
                .GetProperty("status")));
        Assert.Equal(["Admin", "Usuario"], Valores(esquemas.GetProperty("PapelNaEmpresa")));
        Assert.Equal(
            ["Diretor", "Colaborador"],
            Valores(esquemas.GetProperty("AdicionarMembro").GetProperty("properties")
                .GetProperty("papel")));
        Assert.Equal(["nome"], Obrigatorios("CriarEquipe"));
        Assert.Equal("string", Tipo(esquemas.GetProperty("PapelSistema")));
        Assert.Equal(["status", "title"], Obrigatorios("ProblemDetails"));
        Assert.Equal(["email", "senha"], Obrigatorios("Credenciais"));

        IEnumerable<string> Campos(string nome) => esquemas.GetProperty(nome)
            .GetProperty("properties").EnumerateObject()
            .Select(p => $"{p.Name}:{Tipo(p.Value)}").Order(StringComparer.Ordinal);

        static IEnumerable<string?> Valores(JsonElement esquema) =>
            esquema.GetProperty("enum").EnumerateArray().Select(v => v.GetString());

        IEnumerable<string?> Obrigatorios(string nome) => esquemas.GetProperty(nome)
            .GetProperty("required").EnumerateArray().Select(r => r.GetString()).Order();
    }

    [Fact]
    public async Task Documento_descreve_os_filtros_e_o_corpo_que_pode_faltar()
    {
        var rotas = (await LerDocumentoAsync()).GetProperty("paths");

        Assert.Equal(["propostaPorId:string", "status:StatusDecisao"], Filtros("equipes/{equipeId}/decisoes"));
        Assert.Equal(["responsavelId:string", "status:StatusAcao"], Filtros("equipes/{equipeId}/acoes"));
        Assert.Equal(["busca:string", "status:StatusOrganizacao"], Filtros("plataforma/empresas"));
        Assert.False(CorpoObrigatorio("aprovar"));
        Assert.True(CorpoObrigatorio("rejeitar"));

        IEnumerable<string> Filtros(string lista) => rotas
            .GetProperty($"/api/{lista}").GetProperty("get")
            .GetProperty("parameters").EnumerateArray()
            .Where(p => p.GetProperty("in").GetString() == "query")
            .Select(p => $"{p.GetProperty("name").GetString()}:{Tipo(p.GetProperty("schema"))}").Order();

        bool CorpoObrigatorio(string avaliacao) => rotas
            .GetProperty($"/api/equipes/{{equipeId}}/decisoes/{{id}}/{avaliacao}").GetProperty("post")
            .GetProperty("requestBody").TryGetProperty("required", out var valor) && valor.GetBoolean();
    }

    [Theory]
    [InlineData("/api/equipes/{equipeId}/documentos")]
    [InlineData("/api/equipes/{equipeId}/documentos/{id}/substituir")]
    public async Task Documento_descreve_o_formulario_do_arquivo(string rota)
    {
        var documento = await LerDocumentoAsync();

        var corpo = documento.GetProperty("paths").GetProperty(rota).GetProperty("post")
            .GetProperty("requestBody");

        Assert.True(JsonElement.DeepEquals(
            JsonDocument.Parse("""
                {
                  "content": {
                    "multipart/form-data": {
                      "schema": {
                        "required": ["arquivo", "titulo", "tipo"],
                        "type": "object",
                        "properties": {
                          "arquivo": {
                            "type": "string",
                            "description": "PDF ou DOCX, de até 20 MB",
                            "contentMediaType": "application/octet-stream"
                          },
                          "titulo": { "maxLength": 200, "type": "string" },
                          "tipo": { "$ref": "#/components/schemas/TipoDocumento" }
                        }
                      },
                      "encoding": {
                        "arquivo": {
                          "contentType": "application/pdf, application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                        }
                      }
                    }
                  },
                  "required": true
                }
                """).RootElement,
            corpo), corpo.ToString());
    }

    private static string Tipo(JsonElement campo)
    {
        if (campo.TryGetProperty("$ref", out var referencia))
        {
            return referencia.GetString()!.Split('/')[^1];
        }

        if (campo.TryGetProperty("oneOf", out var opcoes))
        {
            return string.Join('|', opcoes.EnumerateArray().Select(Tipo).Order(StringComparer.Ordinal));
        }

        if (!campo.TryGetProperty("type", out var tipo))
        {
            return $"sem tipo {campo}";
        }

        if (tipo.ValueKind == JsonValueKind.String && tipo.ValueEquals("array")
            && campo.TryGetProperty("items", out var itens)
            && Tipo(itens) == "string")
        {
            return "array de string";
        }

        return tipo.ValueKind == JsonValueKind.Array
            ? string.Join('|', tipo.EnumerateArray().Select(t => t.GetString()).Order())
            : tipo.GetString()!;
    }

    private static async Task<JsonElement> LerDocumentoAsync()
    {
        await using var api = new ApiDeTeste("Development");
        var texto = await api.CreateClient().GetStringAsync(
            "/openapi/v1.json", TestContext.Current.CancellationToken);
        return JsonDocument.Parse(texto).RootElement;
    }

    private static IEnumerable<string> Descrever(RouteEndpoint rota)
    {
        var metodos = rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["*"];
        var politicas = rota.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(a => a.Policy ?? "sem nome");
        var acesso = rota.Metadata.GetMetadata<IAllowAnonymous>() is not null
            ? Publica
            : string.Join(" e ", politicas.DefaultIfEmpty("SEM POLÍTICA"));
        // A raiz de um grupo vem com barra no fim, que não faz parte do endereço.
        var endereco = rota.RoutePattern.RawText!.TrimEnd('/');
        return metodos.Select(m => $"{m} {endereco}: {acesso}");
    }
}
