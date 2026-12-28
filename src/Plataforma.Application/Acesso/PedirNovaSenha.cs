using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

/// <summary>"Esqueci a senha". A resposta é a mesma para qualquer e-mail válido.</summary>
public sealed class PedirNovaSenha(
    PedidosDeNovaSenha pedidos,
    IValidator<EsqueciSenha> validador,
    ILogger<PedirNovaSenha> log)
{
    public Result Executar(EsqueciSenha dados)
    {
        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        if (!pedidos.Registrar(dados.Email!))
        {
            log.LogWarning("Fila de nova senha cheia: um pedido foi descartado.");
        }

        return Result.Ok;
    }
}

/// <summary>Cria o token e envia o link. Só vale para conta ativa, e nunca para o SuperAdmin.</summary>
public sealed class EnviarLinkDeNovaSenha(IBanco banco, IEnviadorEmail enviador, IRelogio relogio)
{
    public async Task ExecutarAsync(string email, CancellationToken cancelamento)
    {
        var normalizado = Usuario.NormalizarEmail(email);
        var conta = await banco.Usuarios.IgnoreQueryFilters([Filtros.Organizacao])
            .Where(u => u.EmailNormalizado == normalizado
                && u.Ativo
                && u.PapelSistema != PapelSistema.SuperAdmin)
            .Select(u => new { u.Id, u.Email })
            .SingleOrDefaultAsync(cancelamento);
        if (conta is null)
        {
            return;
        }

        var token = TokenOpaco.Gerar();
        banco.TokensRedefinicaoSenha.Add(
            new TokenRedefinicaoSenha(conta.Id, TokenOpaco.Resumir(token), relogio.Agora));
        await banco.SaveChangesAsync(cancelamento);
        await enviador.EnviarNovaSenhaAsync(conta.Id, conta.Email, token, cancelamento);
    }
}
