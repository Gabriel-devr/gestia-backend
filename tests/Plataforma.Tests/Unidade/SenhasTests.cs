using System.Buffers.Binary;
using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Acesso;
using Plataforma.Infrastructure;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Unidade;

/// <summary>Com o custo de produção, que o resto da suíte reduz.</summary>
public sealed class SenhasTests
{
    private readonly ISenhas _senhas = new ServiceCollection()
        .AddInfrastructure(new ConfigurationBuilder()
            .AddInMemoryCollection(ApiDeTeste.ConfiguracaoMinima).Build())
        .BuildServiceProvider()
        .GetRequiredService<ISenhas>();

    [Fact]
    public void O_hash_de_producao_tem_ao_menos_100_mil_voltas()
    {
        var hash = Convert.FromBase64String(_senhas.GerarHash("segredo123"));

        // Um byte de versão, quatro do algoritmo e quatro das voltas.
        Assert.InRange(BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(5)), 100_000, int.MaxValue);
    }

    [Fact]
    public void Conta_inexistente_custa_o_mesmo_que_senha_errada()
    {
        var hash = _senhas.GerarHash("segredo123");
        Assert.True(_senhas.Conferir(hash, "segredo123"));
        Assert.False(_senhas.Conferir(null, ""));

        // Alternados, para uma pausa da máquina não pesar só de um lado. Fica o menor tempo de cada um.
        var tempos = Enumerable.Range(0, 7)
            .Select(_ => (Errada: Medir(hash), Inexistente: Medir(null))).ToList();

        // Sem o cálculo, a razão seria quase zero.
        Assert.InRange(tempos.Min(t => t.Inexistente) / tempos.Min(t => t.Errada), 0.3, 3);

        double Medir(string? contra)
        {
            var inicio = Stopwatch.GetTimestamp();
            Assert.False(_senhas.Conferir(contra, "outra1234"));
            return Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
        }
    }
}
