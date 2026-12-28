using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Documentos;

/// <summary>Lê os documentos da equipe do endereço e abre o arquivo deles.</summary>
public sealed class ConsultarDocumentos(
    IBanco banco, EquipeAtual equipeAtual, IArmazenamento armazenamento)
{
    public static readonly TimeSpan ValidadeDoLink = TimeSpan.FromMinutes(5);

    /// <summary>Do mais recente para o mais antigo.</summary>
    public async Task<IReadOnlyList<DocumentoDaEquipe>> ListarAsync(CancellationToken cancelamento) =>
        await Ver(DaEquipe().OrderByDescending(d => d.CriadoEm).ThenBy(d => d.Id))
            .ToListAsync(cancelamento);

    public Task<DocumentoDaEquipe> ObterAsync(Guid documentoId, CancellationToken cancelamento) =>
        Ver(DaEquipe().Where(d => d.Id == documentoId)).SingleAsync(cancelamento);

    /// <summary>Todo documento é procurado dentro da equipe, para o id sozinho não abrir o de outra.</summary>
    public Task<Documento?> AcharAsync(Guid documentoId, CancellationToken cancelamento) =>
        DaEquipe().SingleOrDefaultAsync(d => d.Id == documentoId, cancelamento);

    public async Task<Result<ArquivoDocumento>> CriarLinkAsync(
        Guid documentoId, CancellationToken cancelamento)
    {
        var arquivo = await DaEquipe()
            .Where(d => d.Id == documentoId)
            .Select(d => new { d.CaminhoStorage, d.MimeType, d.NomeArquivo })
            .SingleOrDefaultAsync(cancelamento);
        if (arquivo is null)
        {
            return FalhasDeDocumento.NaoExiste;
        }

        // O PDF abre na página citada, dentro do navegador. O DOCX só dá para baixar, e sem isto viria com
        // o id no lugar do nome.
        var baixarComo = arquivo.MimeType == FormatoDeArquivo.Pdf.MimeType ? null : arquivo.NomeArquivo;
        try
        {
            var link = await armazenamento.CriarLinkAsync(
                arquivo.CaminhoStorage, ValidadeDoLink, baixarComo, cancelamento);
            return link is null ? FalhasDeDocumento.SemArquivo : new ArquivoDocumento(link);
        }
        catch (ArmazenamentoException erro)
        {
            return erro.Falha;
        }
    }

    private IQueryable<Documento> DaEquipe()
    {
        var equipeId = equipeAtual.Equipe.Id;
        return banco.Documentos.Where(d => d.EquipeId == equipeId);
    }

    internal static IQueryable<DocumentoDaEquipe> Ver(IQueryable<Documento> documentos) =>
        documentos.Select(d => new DocumentoDaEquipe(
            d.Id,
            d.EquipeId,
            d.Equipe.Nome,
            d.Titulo,
            d.Tipo,
            d.Status,
            d.StatusIndexacao,
            d.ErroIndexacao,
            d.SubstituiDocumentoId,
            d.NomeArquivo,
            d.MimeType,
            d.TamanhoBytes,
            new Pessoa(d.EnviadoPorId, d.EnviadoPor.Nome),
            d.CriadoEm));
}
