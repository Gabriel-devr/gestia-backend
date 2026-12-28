using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

/// <summary>Cadastra a empresa com o seu Admin, que já sai com a sessão aberta.</summary>
public sealed class CriarEmpresa(
    IBanco banco,
    ISenhas senhas,
    Sessoes sessoes,
    IRelogio relogio,
    IValidator<CadastrarEmpresa> validador)
{
    public async Task<Result<SessaoAberta>> ExecutarAsync(
        CadastrarEmpresa dados, CancellationToken cancelamento)
    {
        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        var agora = relogio.Agora;
        var empresa = new Organizacao(dados.Empresa!.Nome!, dados.Empresa.Cnpj!, agora);
        if (await banco.Organizacoes.IgnoreQueryFilters([Filtros.Organizacao])
            .AnyAsync(o => o.Cnpj == empresa.Cnpj, cancelamento))
        {
            return Repeticoes.Cnpj;
        }

        var email = Usuario.NormalizarEmail(dados.Admin!.Email);
        if (await banco.Usuarios.IgnoreQueryFilters([Filtros.Organizacao])
            .AnyAsync(u => u.EmailNormalizado == email, cancelamento))
        {
            return Repeticoes.Email;
        }

        var admin = new Usuario(
            empresa.Id, dados.Admin.Nome!, dados.Admin.Email!, PapelSistema.Admin, agora);
        admin.DefinirSenha(senhas.GerarHash(dados.Admin.Senha!));
        banco.Organizacoes.Add(empresa);
        banco.Usuarios.Add(admin);
        var sessao = sessoes.Abrir(admin);

        // Empresa, Admin e sessão vão em um salvamento só, que já é uma transação.
        return await banco.SalvarOuRecusarAsync(cancelamento) is { } repetido ? repetido : sessao;
    }
}
