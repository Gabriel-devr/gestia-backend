using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plataforma.Infrastructure.Banco;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

public sealed class MigrationsTests(ServidorDeTeste servidor)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Modelo_e_migrations_dizem_o_mesmo()
    {
        await using var banco = FabricaDeMigrations.Criar(ApiDeTeste.ConexaoFalsa);

        Assert.False(
            banco.Database.HasPendingModelChanges(),
            "O modelo mudou. Crie uma migration com dotnet ef migrations add.");
    }

    [Fact]
    public async Task Migration_volta_atras_e_e_aplicada_de_novo()
    {
        var nome = await servidor.CriarBancoAsync();
        try
        {
            await using var banco = FabricaDeMigrations.Criar(ServidorDeTeste.ConexaoDoDono(nome));

            await banco.Database.MigrateAsync("0", Cancelamento);
            Assert.Empty(await banco.Database.GetAppliedMigrationsAsync(Cancelamento));

            await banco.Database.MigrateAsync(Cancelamento);
            Assert.Empty(await banco.Database.GetPendingMigrationsAsync(Cancelamento));
        }
        finally
        {
            await servidor.ApagarAsync(nome);
        }
    }
}
