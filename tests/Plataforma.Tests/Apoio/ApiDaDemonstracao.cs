using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Comum;
using Plataforma.Infrastructure.Banco;
using Plataforma.Infrastructure.Seed;

namespace Plataforma.Tests.Apoio;

/// <summary>A API com um banco só dela, já com os dados de demonstração.</summary>
public sealed class ApiDaDemonstracao(ServidorDeTeste servidor)
    : ApiComBanco(BancoDeTeste.Exclusivo(servidor)), IAsyncLifetime
{
    private readonly Dictionary<string, string> _tokens = [];

    async ValueTask IAsyncLifetime.InitializeAsync()
    {
        await InitializeAsync();
        await using var dono = FabricaDeMigrations.Criar(Banco.ConexaoDoDono);
        await new Semeador(
            dono, Api.Services.GetRequiredService<IRelogio>(), Senha, null, VetoresDoSeed.Ler())
            .ExecutarAsync(TestContext.Current.CancellationToken);
    }

    /// <param name="pessoa">O começo do e-mail na Aurora, como <c>rafael.nunes</c>.</param>
    public async Task<string> TokenAsync(string pessoa)
    {
        if (!_tokens.TryGetValue(pessoa, out var token))
        {
            token = (await SessaoDeTeste.LerAsync(await EntrarAsync($"{pessoa}@aurora.com.br"))).Token;
            _tokens[pessoa] = token;
        }

        return token;
    }
}
