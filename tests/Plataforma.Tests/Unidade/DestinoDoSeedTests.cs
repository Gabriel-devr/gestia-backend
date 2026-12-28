using Plataforma.Infrastructure.Seed;

namespace Plataforma.Tests.Unidade;

public sealed class DestinoDoSeedTests
{
    [Theory]
    [InlineData("localhost", null, true)]
    [InlineData("127.0.0.1", null, true)]
    [InlineData("::1", null, true)]
    [InlineData("127.0.0.1", "127.0.0.1/postgres", true)]
    [InlineData("127.0.0.1", "banco.exemplo/postgres", false)]
    [InlineData("banco.exemplo", null, false)]
    [InlineData("banco.exemplo", "banco.exemplo/outro", false)]
    [InlineData("banco.exemplo", "banco.exemplo/postgres", true)]
    [InlineData("localhost.exemplo", null, false)]
    [InlineData("127.0.0.1,banco.exemplo", null, false)]
    public void Fora_desta_maquina_so_grava_com_o_destino_repetido(
        string host, string? confirmado, bool grava)
    {
        var recusa = DestinoDoSeed.Recusar(
            $"Host={host};Database=postgres;Username=conta;Password=senha", confirmado);

        Assert.Equal(grava, recusa is null);
    }
}
