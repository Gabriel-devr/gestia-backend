using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Usuarios;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Equipes;

/// <summary>Põe a pessoa na equipe. Quem já saiu reabre o mesmo vínculo, com papel e entrada novos.</summary>
public sealed class IncluirMembro(
    IBanco banco, EquipeAtual equipeAtual, ConsultarEquipes consultar, IRelogio relogio)
{
    public async Task<Result<Membro>> ExecutarAsync(
        AdicionarMembro dados, CancellationToken cancelamento)
    {
        var equipeId = equipeAtual.Equipe.Id;
        var usuarioId = Leitura.Id(dados.UsuarioId);
        var papelPedido = Leitura.Opcao<PapelEquipe>(dados.Papel);

        var falhas = new List<(string, string)>();
        if (usuarioId is null
            || !await banco.PodemEntrarEmEquipe().AnyAsync(u => u.Id == usuarioId, cancelamento))
        {
            falhas.Add(("usuarioId", "Escolha uma pessoa ativa da empresa."));
        }

        if (papelPedido is null)
        {
            falhas.Add(("papel", "Escolha o papel."));
        }

        if (falhas.Count > 0 || usuarioId is not { } pessoa || papelPedido is not { } papel)
        {
            return Falha.DeCampos(falhas);
        }

        var vinculo = await banco.MembrosEquipe.SingleOrDefaultAsync(
            m => m.EquipeId == equipeId && m.UsuarioId == pessoa, cancelamento);
        switch (vinculo)
        {
            case null:
                banco.MembrosEquipe.Add(new MembroEquipe(equipeId, pessoa, papel, relogio.Agora));
                break;
            case { SaiuEm: null }:
                return Repeticoes.Membro;
            default:
                vinculo.Reabrir(papel, relogio.Agora);
                break;
        }

        try
        {
            if (await banco.SalvarOuRecusarAsync(cancelamento) is { } repetido)
            {
                return repetido;
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            // Outro pedido reabriu o vínculo depois da leitura acima.
            return Repeticoes.Membro;
        }

        return await consultar.ObterMembroAsync(equipeId, pessoa, cancelamento);
    }
}
