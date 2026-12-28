using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Infrastructure.Arquivos;
using Plataforma.Infrastructure.Banco;
using Plataforma.Infrastructure.Ia;
using Plataforma.Infrastructure.Tempo;

namespace Plataforma.Infrastructure.Seed;

/// <summary>
/// Comando <c>seed</c> da API. Usa a conexão das migrations, que só existe na máquina de quem
/// administra o banco.
/// </summary>
public static class ComandoSeed
{
    public const string Nome = "seed";

    /// <summary>Devolve o código de saída do processo.</summary>
    /// <param name="argumentos">O que veio depois do nome do comando.</param>
    public static async Task<int> ExecutarAsync(
        IReadOnlyList<string> argumentos,
        IConfiguration config,
        IHostEnvironment ambiente,
        TextWriter saida,
        CancellationToken cancelamento = default)
    {
        var relogio = new Relogio(
            TimeProvider.System, Options.Create(config.Get<OpcoesRelogio>() ?? new()));
        string? confirmado;
        switch (argumentos)
        {
            case []:
                confirmado = null;
                break;
            case [DestinoDoSeed.Argumento, var valor] when !string.IsNullOrWhiteSpace(valor):
                confirmado = valor;
                break;
            case [VetoresDoSeed.Argumento, var arquivo] when !string.IsNullOrWhiteSpace(arquivo):
                return await GerarVetoresAsync(arquivo);
            default:
                return Recusar(
                    $"Uso: {Nome} [{DestinoDoSeed.Argumento} host/banco] ou {Nome} "
                        + $"{VetoresDoSeed.Argumento} arquivo");
        }

        if (ambiente.IsProduction())
        {
            return Recusar("O seed não roda em produção.");
        }

        var conexao = config.GetConnectionString("Migracoes");
        if (string.IsNullOrWhiteSpace(conexao))
        {
            return Recusar($"Defina {FabricaDeMigrations.Variavel}.");
        }

        var senha = config["Seed:Senha"];
        if (string.IsNullOrWhiteSpace(senha))
        {
            return Recusar("Defina Seed__Senha, a senha das contas criadas.");
        }

        if (DestinoDoSeed.Recusar(conexao, confirmado) is { } motivoDoDestino)
        {
            return Recusar(motivoDoDestino);
        }

        await saida.WriteLineAsync($"Destino: {DestinoDoSeed.Descrever(conexao)}");

        await using var servicos = new ServiceCollection()
            .AddLogging()
            .AddArmazenamento(config)
            .BuildServiceProvider();
        var arquivos = AbrirArmazenamento(servicos, conexao);
        if (arquivos is null)
        {
            await saida.WriteLineAsync(
                "Os arquivos de demonstração não vão ser enviados: as variáveis Supabase__ não valem, "
                    + "ou o banco é desta máquina e o armazenamento não. O documento que espera a "
                    + "indexação vai dar erro quando a API rodar.");
        }

        var modelo = config["Gemini:ModeloEmbedding"];
        var vetores = VetoresDoSeed.Ler();
        if (vetores is not null && !string.IsNullOrWhiteSpace(modelo) && vetores.Modelo != modelo)
        {
            await saida.WriteLineAsync(
                $"Os vetores guardados são do modelo {vetores.Modelo}, e Gemini__ModeloEmbedding é "
                    + $"{modelo}.");
            vetores = null;
        }

        await using var banco = FabricaDeMigrations.Criar(conexao);
        try
        {
            var semeador = new Semeador(banco, relogio, senha, arquivos, vetores);
            var linhas = await semeador.ExecutarAsync(cancelamento);
            await saida.WriteLineAsync($"Linhas gravadas: {linhas}");
            if (semeador.DocumentosSemBlocos > 0)
            {
                await saida.WriteLineAsync(
                    $"O assistente não vai achar {semeador.DocumentosSemBlocos} documentos: faltam os vetores "
                        + $"deles. Gere-os com {Nome} {VetoresDoSeed.Argumento} "
                        + "../Plataforma.Infrastructure/Seed/vetores.json e rode o seed de novo.");
            }

            return 0;
        }
        catch (SeedRecusadoException recusa)
        {
            return Recusar(recusa.Message);
        }
        catch (ArmazenamentoException)
        {
            return Recusar("O armazenamento recusou um arquivo de demonstração. Nada foi gravado no banco.");
        }

        // Não toca no banco. Só usa o serviço de IA, para escrever o arquivo que vai com o código.
        async Task<int> GerarVetoresAsync(string arquivo)
        {
            await using var ia = new ServiceCollection().AddLogging().AddIa(config).BuildServiceProvider();
            try
            {
                var gerados = await VetoresDoSeed.GerarAsync(
                    ia.GetRequiredService<IOptions<OpcoesGemini>>().Value.ModeloEmbedding,
                    ia.GetRequiredService<IGeradorEmbedding>(), relogio, cancelamento);
                await File.WriteAllTextAsync(arquivo, gerados.Escrever(), cancelamento);
                await saida.WriteLineAsync($"Vetores gerados: {gerados.Vetores.Count}");
                return 0;
            }
            catch (OptionsValidationException erro)
            {
                return Recusar(erro.Message);
            }
            catch (IaException erro)
            {
                return Recusar($"{erro.Message} Nada foi escrito.");
            }
        }

        int Recusar(string motivo)
        {
            saida.WriteLine(motivo);
            return 1;
        }
    }

    private static IArmazenamento? AbrirArmazenamento(IServiceProvider servicos, string conexao)
    {
        try
        {
            var opcoes = servicos.GetRequiredService<IOptions<OpcoesSupabase>>().Value;
            return DestinoDoSeed.PodeEnviarArquivos(conexao, opcoes.Url)
                ? servicos.GetRequiredService<IArmazenamento>()
                : null;
        }
        catch (OptionsValidationException)
        {
            return null;
        }
    }
}
