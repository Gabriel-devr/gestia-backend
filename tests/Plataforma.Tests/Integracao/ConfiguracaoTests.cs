using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Plataforma.Api;
using Plataforma.Application;
using Plataforma.Infrastructure;
using Plataforma.Infrastructure.Configuracao;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao;

public sealed class ConfiguracaoTests
{
    [Theory]
    [InlineData("Testes", "Cors:Origens", "*", "Cors__Origens")]
    [InlineData("Testes", "Cors:Origens", "https://site.exemplo/", "Cors__Origens")]
    [InlineData("Testes", "ConnectionStrings:Default", " ", "ConnectionStrings__Default")]
    [InlineData("Testes", "Fuso", "Marte/Olimpo", "Fuso")]
    [InlineData("Testes", "Jwt:Chave", "", "Jwt__Chave")]
    [InlineData("Testes", "Jwt:Chave", "31 bytes nao chegam ao tamanho.", "Jwt__Chave")]
    [InlineData("Testes", "Jwt:Emissor", " ", "Jwt__Emissor")]
    [InlineData("Testes", "Jwt:ExpiracaoMinutos", "0", "Jwt__ExpiracaoMinutos")]
    [InlineData("Testes", "Sessao:DiasRenovacao", "0", "Sessao__DiasRenovacao")]
    [InlineData("Testes", "Front:Url", "gestia.exemplo", "Front__Url")]
    [InlineData("Testes", "Email:Remetente", "gestia@exemplo.com", "Email__Remetente")]
    [InlineData("Testes", "Limites:Login", "0", "Limites__")]
    [InlineData("Testes", "Supabase:Url", "", "Supabase__Url")]
    [InlineData("Testes", "Supabase:Url", "http://projeto.exemplo", "Supabase__Url")]
    [InlineData("Testes", "Supabase:Url", "https://projeto.exemplo/storage", "Supabase__Url")]
    [InlineData("Testes", "Supabase:ServiceKey", "", "Supabase__ServiceKey")]
    [InlineData("Testes", "Supabase:ServiceKey", "chave-sigilosa\n", "Supabase__ServiceKey")]
    [InlineData("Testes", "Supabase:Bucket", " ", "Supabase__Bucket")]
    [InlineData("Testes", "Gemini:ApiKey", "", "Gemini__ApiKey")]
    [InlineData("Testes", "Gemini:ApiKey", "chave-sigilosa\n", "Gemini__ApiKey")]
    [InlineData("Testes", "Gemini:ModeloChat", "", "Gemini__ModeloChat")]
    [InlineData("Testes", "Gemini:ModeloEmbedding", "../outro", "Gemini__ModeloEmbedding")]
    [InlineData("Testes", "Gemini:PrazoDoChat", "00:05:01", "Gemini__PrazoDoChat")]
    [InlineData("Testes", "Gemini:PrazoDoChat", "00:00:00", "Gemini__PrazoDoChat")]
    [InlineData("Testes", "Gemini:Url", "http://ia.exemplo", "Gemini__Url")]
    [InlineData("Testes", "Indexacao:PaginasDoPdf", "0", "Indexacao__")]
    [InlineData("Testes", "Indexacao:PedidosPorMinuto", "0", "Indexacao__")]
    [InlineData("Testes", "Indexacao:TempoDeExtracao", "00:05:01", "Indexacao__")]
    [InlineData("Testes", "Limites:Pergunta", "0", "Limites__")]
    [InlineData("Testes", "Limites:Relatorio", "0", "Limites__")]
    [InlineData("Testes", "Assistente:LimiteDeDistancia", "0", "Assistente__")]
    [InlineData("Testes", "Assistente:Prazo", "00:00:00", "Assistente__")]
    [InlineData("Testes", "Assistente:PrazoDoRelatorio", "00:05:01", "Assistente__")]
    [InlineData("Production", "Proxy:Segredo", " ", "Proxy__Segredo")]
    public async Task Valor_invalido_impede_a_inicializacao_e_diz_a_variavel(
        string ambiente, string chave, string valor, string variavel)
    {
        // Sem a fábrica de testes: quando a API não sobe, ela descarta o host em paralelo e às vezes
        // esconde o erro original.
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = ambiente });
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>(ApiDeTeste.ConfiguracaoMinima) { [chave] = valor });
        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddApi(builder.Configuration);
        await using var app = builder.Build();

        var erro = Assert.Throws<OptionsValidationException>(
            app.Services.GetRequiredService<IStartupValidator>().Validate);

        Assert.Contains(variavel, erro.Message);
        Assert.DoesNotContain("sigilosa", erro.Message);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Demonstracao", true)]
    [InlineData("Production", false)]
    [InlineData(null, false)]
    public void Env_so_e_lido_nos_ambientes_locais(string? ambiente, bool lido)
    {
        var variavel = $"Teste__Ambiente{Guid.NewGuid():N}";
        var pasta = Directory.CreateTempSubdirectory();
        try
        {
            var caminho = Path.Combine(pasta.FullName, ".env");
            File.WriteAllText(caminho, $"{variavel}=do-arquivo\n");

            ArquivoEnv.CarregarSeLocal(ambiente, caminho);

            Assert.Equal(
                lido ? "do-arquivo" : null, Environment.GetEnvironmentVariable(variavel));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variavel, null);
            pasta.Delete(recursive: true);
        }
    }

    [Fact]
    public void Variavel_real_vence_o_env_achado_em_uma_pasta_acima()
    {
        var id = Guid.NewGuid().ToString("N");
        var (existente, nova) = ($"Teste__Existente{id}", $"Teste__Nova{id}");
        var raiz = Directory.CreateTempSubdirectory();
        try
        {
            var projeto = raiz.CreateSubdirectory("src").CreateSubdirectory("projeto");
            File.WriteAllText(
                Path.Combine(raiz.FullName, ".env"),
                $"{existente}=do-arquivo\n{nova}='com $cifrao # e espaço'\n");
            Environment.SetEnvironmentVariable(existente, "real");

            ArquivoEnv.Carregar(Path.Combine(projeto.FullName, ".env"));

            Assert.Equal("real", Environment.GetEnvironmentVariable(existente));
            Assert.Equal("com $cifrao # e espaço", Environment.GetEnvironmentVariable(nova));
        }
        finally
        {
            Environment.SetEnvironmentVariable(existente, null);
            Environment.SetEnvironmentVariable(nova, null);
            raiz.Delete(recursive: true);
        }
    }
}
