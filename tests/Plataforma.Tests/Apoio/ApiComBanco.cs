using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Acesso;
using Plataforma.Application.Banco;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Tests.Apoio;

/// <summary>A API ligada ao banco comum da suíte. Cada teste cria as próprias contas.</summary>
public class ApiComBanco : IAsyncLifetime
{
    public const string Senha = "segredo123";

    // Uma volta só: o teste não precisa do custo que protege as senhas de verdade.
    private static readonly string HashDaSenha = new PasswordHasher<Usuario>(
        Options.Create(new PasswordHasherOptions { IterationCount = 1 })).HashPassword(null!, Senha);

    private HttpClient? _cliente;

    public ApiComBanco(ServidorDeTeste servidor) : this(new BancoDeTeste(servidor))
    {
    }

    protected ApiComBanco(BancoDeTeste banco) => Banco = banco;

    public BancoDeTeste Banco { get; }

    public ApiDeTeste Api { get; private set; } = null!;

    public RelogioDeTeste Relogio => Api.Relogio;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await Banco.InitializeAsync();
        Api = new ApiDeTeste(Banco);
        _cliente = ClienteDe(Api);
    }

    public async ValueTask DisposeAsync()
    {
        await Api.DisposeAsync();
        await Banco.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>O cookie fica por conta do teste, para ele poder repetir um token antigo.</summary>
    public static HttpClient ClienteDe(ApiDeTeste api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    public async Task<Usuario> CriarPessoaAsync(
        PapelSistema papel = PapelSistema.Usuario,
        bool ativa = true,
        bool empresaSuspensa = false)
    {
        var empresa = Exemplos.Empresa();
        if (empresaSuspensa)
        {
            empresa.AlterarStatus(StatusOrganizacao.Suspensa);
        }

        var superAdmin = papel == PapelSistema.SuperAdmin;
        var pessoa = new Usuario(
            superAdmin ? null : empresa.Id, "Pessoa", Exemplos.EmailNovo(), papel, Exemplos.Agora);
        pessoa.DefinirSenha(HashDaSenha);
        if (!ativa)
        {
            pessoa.Desativar();
        }

        await Banco.GravarAsync(superAdmin ? [pessoa] : [empresa, pessoa]);
        return pessoa;
    }

    /// <summary>Empresa nova, só com o Admin.</summary>
    public async Task<EmpresaDeTeste> CriarEmpresaAsync() =>
        new(this, await CriarPessoaAsync(PapelSistema.Admin));

    public static Usuario NovaPessoa(Guid empresa, string nome, bool ativa = true)
    {
        var pessoa = new Usuario(
            empresa, nome, Exemplos.EmailNovo(), PapelSistema.Usuario, Exemplos.Agora);
        pessoa.DefinirSenha(HashDaSenha);
        if (!ativa)
        {
            pessoa.Desativar();
        }

        return pessoa;
    }

    public Task<HttpResponseMessage> EntrarAsync(string email, string senha = Senha) =>
        PostarAsync("/api/auth/login", new { email, senha });

    public async Task<SessaoDeTeste> AbrirSessaoAsync(Usuario pessoa) =>
        await SessaoDeTeste.LerAsync(await EntrarAsync(pessoa.Email));

    public Task<HttpResponseMessage> PostarAsync(
        string endereco, object? corpo = null, string? cookie = null, string? token = null) =>
        EnviarAsync(HttpMethod.Post, endereco, corpo, cookie, token);

    public Task<HttpResponseMessage> RenovarAsync(string? cookie) =>
        PostarAsync("/api/auth/renovar", cookie: cookie);

    public Task<HttpResponseMessage> LerAsync(string endereco, string? token) =>
        EnviarAsync(HttpMethod.Get, endereco, token: token);

    /// <summary>Muda o banco por fora da API, como faria outro processo.</summary>
    public Task MudarAsync(Func<IBanco, Task> mudar) => MudarComoAsync(empresa: null, mudar);

    /// <summary>Igual a <see cref="MudarAsync"/>, no escopo de uma empresa.</summary>
    public async Task MudarComoAsync(Guid? empresa, Func<IBanco, Task> mudar)
    {
        await using var escopo = Banco.Abrir(empresa);
        await mudar(escopo.Banco);
        await escopo.Banco.SaveChangesAsync(Cancelamento);
    }

    /// <summary>Avisa a API de uma mudança, como faz quem a grava.</summary>
    public void Esquecer(params Guid[] ids) =>
        Api.Services.GetRequiredService<CacheDeSessoes>().Esquecer(ids);

    /// <param name="corpo">Vai como JSON, a não ser que já seja um conteúdo HTTP.</param>
    public async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo,
        string endereco,
        object? corpo = null,
        string? cookie = null,
        string? token = null,
        CancellationToken? cancelamento = null)
    {
        using var pedido = new HttpRequestMessage(metodo, endereco);
        if (corpo is not null)
        {
            pedido.Content = corpo as HttpContent ?? JsonContent.Create(corpo);
        }

        if (cookie is not null)
        {
            pedido.Headers.Add("Cookie", $"{CookieDeRenovacao.Nome}={cookie}");
        }

        if (token is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await _cliente!.SendAsync(pedido, cancelamento ?? Cancelamento);
    }
}
