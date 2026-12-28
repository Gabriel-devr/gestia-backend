using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Plataforma.Application.Documentos;
using Plataforma.Infrastructure.Arquivos;
using Plataforma.Infrastructure.Banco;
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
        string? confirmado;
        switch (argumentos)
        {
            case []:
                confirmado = null;
                break;
            case [DestinoDoSeed.Argumento, var valor] when !string.IsNullOrWhiteSpace(valor):
                confirmado = valor;
                break;
            default:
                return Recusar($"Uso: {Nome} [{DestinoDoSeed.Argumento} host/banco]");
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
                "O arquivo de demonstração não vai ser enviado: as variáveis Supabase__ não valem, ou o banco "
                    + "é desta máquina e o armazenamento não. O documento que espera a "
                    + "indexação vai dar erro quando a API rodar.");
        }

        var relogio = new Relogio(
            TimeProvider.System, Options.Create(config.Get<OpcoesRelogio>() ?? new()));
        await using var banco = FabricaDeMigrations.Criar(conexao);
        try
        {
            var linhas = await new Semeador(banco, relogio, senha, arquivos)
                .ExecutarAsync(cancelamento);
            await saida.WriteLineAsync($"Linhas gravadas: {linhas}");
            return 0;
        }
        catch (SeedRecusadoException recusa)
        {
            return Recusar(recusa.Message);
        }
        catch (ArmazenamentoException)
        {
            return Recusar("O armazenamento recusou o arquivo de demonstração. Nada foi gravado no banco.");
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
