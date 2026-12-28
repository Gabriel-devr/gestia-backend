using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Plataforma.Application.Acesso;
using Plataforma.Application.Comum;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Api.Seguranca;

internal sealed class EmissorDeToken(IOptions<OpcoesJwt> opcoes, IRelogio relogio) : IEmissorDeToken
{
    private readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    private readonly SigningCredentials _assinatura = new(
        opcoes.Value.ChaveDeAssinatura, SecurityAlgorithms.HmacSha256);

    public string Emitir(Usuario usuario, Guid sessaoId)
    {
        var agora = relogio.Agora.UtcDateTime;
        var declaracoes = new Dictionary<string, object>
        {
            [Declaracoes.Usuario] = usuario.Id.ToString(),
            [Declaracoes.Sessao] = sessaoId.ToString(),
            [Declaracoes.Papel] = usuario.PapelSistema.ToString(),
        };
        if (usuario.OrganizacaoId is { } empresa)
        {
            declaracoes[Declaracoes.Organizacao] = empresa.ToString();
        }

        return _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opcoes.Value.Emissor,
            IssuedAt = agora,
            Expires = agora.AddMinutes(opcoes.Value.ExpiracaoMinutos),
            Claims = declaracoes,
            SigningCredentials = _assinatura,
        });
    }
}
