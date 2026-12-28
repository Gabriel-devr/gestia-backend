using FluentValidation;
using Plataforma.Application.Acesso;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Application.Empresas;

/// <summary>
/// Suspende ou reativa a empresa. A suspensão recusa na hora todas as sessões dela, mas não as encerra:
/// reativada, cada uma volta a valer se ainda estiver no prazo.
/// </summary>
public sealed class AlterarStatusDaEmpresa(
    IBanco banco,
    ConsultarEmpresas consultar,
    CacheDeSessoes cache,
    IValidator<MudarStatusDaEmpresa> validador)
{
    public async Task<Result<EmpresaDaPlataforma>> ExecutarAsync(
        Guid empresaId, MudarStatusDaEmpresa dados, CancellationToken cancelamento)
    {
        if (await consultar.AcharAsync(empresaId, cancelamento) is not { } empresa)
        {
            return FalhasDeEmpresa.NaoExiste;
        }

        if (validador.Conferir(dados) is { } invalido)
        {
            return invalido;
        }

        empresa.AlterarStatus(Leitura.Opcao<StatusOrganizacao>(dados.Status)!.Value);
        try
        {
            await banco.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            // Mesmo com erro, e sem cancelamento acima: se a conexão cair na confirmação, a mudança pode ter
            // valido no banco.
            cache.Esquecer(empresaId);
        }

        return await consultar.ObterAsync(empresaId, cancelamento);
    }
}
