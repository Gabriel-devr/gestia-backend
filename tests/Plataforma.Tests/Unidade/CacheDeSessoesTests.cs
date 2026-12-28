using Microsoft.Extensions.Options;
using Plataforma.Application.Acesso;
using Plataforma.Infrastructure.Tempo;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Unidade;

public sealed class CacheDeSessoesTests
{
    private readonly RelogioDeTeste _tempo = new();
    private readonly CacheDeSessoes _cache;

    public CacheDeSessoesTests() =>
        _cache = new CacheDeSessoes(new Relogio(_tempo, Options.Create(new OpcoesRelogio())));

    [Fact]
    public void Guarda_por_um_minuto()
    {
        var id = Guid.NewGuid();
        _cache.Guardar(_cache.Versao, [id]);
        Assert.True(_cache.Contem(id));

        _tempo.Adiantar(TimeSpan.FromMinutes(1));

        Assert.False(_cache.Contem(id));
    }

    [Fact]
    public void Esquece_so_o_que_mudou()
    {
        var (mudou, outro) = (Guid.NewGuid(), Guid.NewGuid());
        _cache.Guardar(_cache.Versao, [mudou, outro]);

        _cache.Esquecer(mudou);

        Assert.False(_cache.Contem(mudou));
        Assert.True(_cache.Contem(outro));
    }

    [Fact]
    public void Leitura_feita_antes_da_mudanca_nao_volta_para_a_memoria()
    {
        var id = Guid.NewGuid();
        var versao = _cache.Versao;
        _cache.Esquecer(id);

        _cache.Guardar(versao, [id]);

        Assert.False(_cache.Contem(id));
    }
}
