using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Documentos;

/// <summary>Tira o documento das respostas ou o devolve a elas.</summary>
public sealed class AlterarStatusDoDocumento(
    IBanco banco,
    ConsultarDocumentos consultar,
    IRelogio relogio,
    IValidator<MudarStatusDoDocumento> validador)
{
    public async Task<Result<DocumentoDaEquipe>> ExecutarAsync(
        Guid documentoId, MudarStatusDoDocumento dados, CancellationToken cancelamento)
    {
        if (await consultar.AcharAsync(documentoId, cancelamento) is not { } documento)
        {
            return FalhasDeDocumento.NaoExiste;
        }

        if (validador.Conferir(dados) is { } invalido)
        {
            return invalido;
        }

        while (true)
        {
            if (documento.Status == StatusDocumento.Substituido)
            {
                return FalhasDeDocumento.JaSubstituido;
            }

            if (Leitura.Opcao<StatusEditavel>(dados.Status) == StatusEditavel.Vigente)
            {
                documento.Reativar(relogio.Agora);
            }
            else
            {
                documento.Revogar();
            }

            try
            {
                await banco.SaveChangesAsync(cancelamento);
                return await consultar.ObterAsync(documentoId, cancelamento);
            }
            catch (DbUpdateConcurrencyException erro)
            {
                // Outro pedido mudou o status depois da leitura. O que ele gravou decide se este ainda cabe.
                foreach (var entrada in erro.Entries)
                {
                    await entrada.ReloadAsync(cancelamento);
                }
            }
        }
    }
}
