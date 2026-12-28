using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Acoes;

/// <summary>Muda o status da ação. Quem dirige muda qualquer uma; o Colaborador, só as próprias.</summary>
public sealed class AlterarStatusDaAcao(
    IBanco banco,
    EquipeAtual equipeAtual,
    IUsuarioAtual atual,
    ConsultarAcoes consultar,
    IRelogio relogio,
    IValidator<MudarStatusDaAcao> validador)
{
    public async Task<Result<AcaoDaEquipe>> ExecutarAsync(
        Guid acaoId, MudarStatusDaAcao dados, CancellationToken cancelamento)
    {
        if (await consultar.AcharAsync(acaoId, cancelamento) is not { } acao)
        {
            return FalhasDeAcao.NaoExiste;
        }

        if (equipeAtual.Papel != PapelEquipe.Diretor && acao.ResponsavelId != atual.Id)
        {
            return FalhasDeAcao.DeOutraPessoa;
        }

        if (validador.Conferir(dados) is { } invalido)
        {
            return invalido;
        }

        var status = Leitura.Opcao<StatusAcao>(dados.Status)!.Value;
        while (true)
        {
            acao.MudarStatus(status, relogio.Agora);
            try
            {
                await banco.SaveChangesAsync(cancelamento);
                return await consultar.ObterAsync(acaoId, cancelamento);
            }
            catch (DbUpdateConcurrencyException erro)
            {
                // Outro pedido mudou o status depois da leitura. Como toda mudança vale, a deste entra depois.
                foreach (var entrada in erro.Entries)
                {
                    await entrada.ReloadAsync(cancelamento);
                }
            }
        }
    }
}
