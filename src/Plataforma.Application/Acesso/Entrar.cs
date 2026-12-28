using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

public sealed class Entrar(
    IBanco banco, ISenhas senhas, Sessoes sessoes, IValidator<Credenciais> validador)
{
    public async Task<Result<SessaoAberta>> ExecutarAsync(
        Credenciais credenciais, CancellationToken cancelamento)
    {
        if (validador.Conferir(credenciais) is { } invalida)
        {
            return invalida;
        }

        var email = Usuario.NormalizarEmail(credenciais.Email);
        var contas = banco.Usuarios.IgnoreQueryFilters([Filtros.Organizacao]).AsNoTracking();
        var conta = await contas
            .Where(u => u.EmailNormalizado == email)
            .Select(u => new { u.Id, u.SenhaHash })
            .SingleOrDefaultAsync(cancelamento);
        if (!senhas.Conferir(conta?.SenhaHash, credenciais.Senha!) || conta is null)
        {
            return FalhasDeAcesso.CredenciaisInvalidas;
        }

        // A conferência da senha é lenta. Se a senha mudou nesse meio-tempo, a sessão aberta com a antiga
        // escaparia do encerramento.
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        await banco.TravarUsuarioAsync(conta.Id, TravaDeUsuario.Compartilhada, cancelamento);
        var usuario = await contas
            .Include(u => u.Organizacao)
            .SingleAsync(u => u.Id == conta.Id, cancelamento);
        if (usuario.SenhaHash != conta.SenhaHash)
        {
            return FalhasDeAcesso.CredenciaisInvalidas;
        }

        if (usuario.Organizacao?.Status == StatusOrganizacao.Suspensa)
        {
            return FalhasDeAcesso.EmpresaSuspensa;
        }

        if (!usuario.Ativo)
        {
            return FalhasDeAcesso.ContaDesativada;
        }

        var sessao = sessoes.Abrir(usuario);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return sessao;
    }
}
