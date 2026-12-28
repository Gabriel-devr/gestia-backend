using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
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

        var relogio = new Relogio(
            TimeProvider.System, Options.Create(config.Get<OpcoesRelogio>() ?? new()));
        await using var banco = FabricaDeMigrations.Criar(conexao);
        try
        {
            var linhas = await new Semeador(banco, relogio, senha).ExecutarAsync(cancelamento);
            await saida.WriteLineAsync($"Linhas gravadas: {linhas}");
            return 0;
        }
        catch (SeedRecusadoException recusa)
        {
            return Recusar(recusa.Message);
        }

        int Recusar(string motivo)
        {
            saida.WriteLine(motivo);
            return 1;
        }
    }
}
