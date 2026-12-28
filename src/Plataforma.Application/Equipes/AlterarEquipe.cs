using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;

namespace Plataforma.Application.Equipes;

/// <summary>Muda o nome e a descrição da equipe.</summary>
public sealed class AlterarEquipe(
    IBanco banco, ConsultarEquipes consultar, IValidator<EditarEquipe> validador)
{
    public async Task<Result<EquipeDetalhe>> ExecutarAsync(
        Guid equipeId, EditarEquipe dados, CancellationToken cancelamento)
    {
        var equipe = await banco.Equipes.SingleOrDefaultAsync(e => e.Id == equipeId, cancelamento);
        if (equipe is null)
        {
            return FalhasDeEquipe.NaoExiste;
        }

        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        if (await banco.NomeDeEquipeEmUsoAsync(dados.Nome, exceto: equipeId, cancelamento))
        {
            return Repeticoes.NomeDeEquipe;
        }

        equipe.Editar(dados.Nome!, dados.Descricao);
        if (await banco.SalvarOuRecusarAsync(cancelamento) is { } repetido)
        {
            return repetido;
        }

        return await consultar.DetalharAsync(equipe, cancelamento);
    }
}
