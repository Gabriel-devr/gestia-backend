using System.Security.Cryptography;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Documentos;

/// <summary>Recebe um documento novo ou a nova versão de outro. Ele nasce na fila de indexação.</summary>
/// <remarks>
/// O arquivo vai para o armazenamento antes de o documento ir para o banco: se algo falhar no meio, a
/// sobra possível é um arquivo que ninguém vê, e não um documento que não abre.
/// </remarks>
public sealed class ReceberDocumento(
    IBanco banco,
    IUsuarioAtual atual,
    EquipeAtual equipeAtual,
    IArmazenamento armazenamento,
    ConsultarDocumentos consultar,
    IRelogio relogio,
    IValidator<EnvioDeDocumento> validador,
    ILogger<ReceberDocumento> log)
{
    public Task<Result<DocumentoDaEquipe>> EnviarAsync(
        EnvioDeDocumento envio, CancellationToken cancelamento) =>
        ReceberAsync(envio, anterior: null, cancelamento);

    public async Task<Result<DocumentoDaEquipe>> SubstituirAsync(
        Guid documentoId, EnvioDeDocumento envio, CancellationToken cancelamento)
    {
        if (await consultar.AcharAsync(documentoId, cancelamento) is not { } anterior)
        {
            return FalhasDeDocumento.NaoExiste;
        }

        return anterior.Status == StatusDocumento.Vigente
            ? await ReceberAsync(envio, anterior, cancelamento)
            : Repeticoes.Substituicao;
    }

    private async Task<Result<DocumentoDaEquipe>> ReceberAsync(
        EnvioDeDocumento envio, Documento? anterior, CancellationToken cancelamento)
    {
        if (validador.Conferir(envio) is { } invalido)
        {
            return invalido;
        }

        var arquivo = envio.Arquivo!;
        var hash = await CalcularHashAsync(arquivo, cancelamento);
        var equipe = equipeAtual.Equipe;
        if (await banco.ArquivoEmUsoAsync(equipe.Id, hash, cancelamento))
        {
            return Repeticoes.Arquivo;
        }

        var documento = new Documento(
            equipe,
            envio.Titulo!,
            Leitura.Opcao<TipoDocumento>(envio.Tipo)!.Value,
            new ArquivoEnviado(
                arquivo.Nome,
                FormatoDeArquivo.De(arquivo.MimeType)!,
                (int)arquivo.TamanhoBytes,
                hash),
            atual.Id!.Value,
            relogio.Agora);
        if (await GuardarAsync(documento, anterior, arquivo, cancelamento) is { } falha)
        {
            return falha;
        }

        return await consultar.ObterAsync(documento.Id, cancelamento);
    }

    /// <summary>Envia o arquivo e grava o documento. Se não der certo, o arquivo não fica para trás.</summary>
    private async Task<Falha?> GuardarAsync(
        Documento documento,
        Documento? anterior,
        ArquivoRecebido arquivo,
        CancellationToken cancelamento)
    {
        var enviado = false;
        var confirmando = false;
        Falha? falha;
        try
        {
            await using (var conteudo = arquivo.Abrir())
            {
                await armazenamento.EnviarAsync(
                    documento.CaminhoStorage, documento.MimeType, conteudo, cancelamento);
            }

            enviado = true;
            falha = await GravarAsync();
        }
        catch (ArmazenamentoException erro)
        {
            // Mesmo sem resposta, o arquivo pode ter chegado.
            await LimparAsync(documento, confirmando, podeChegarDepois: erro.Demorou);
            return erro.Falha;
        }
        catch (Exception erro)
        {
            await LimparAsync(
                documento, confirmando,
                podeChegarDepois: !enviado && erro is OperationCanceledException);
            throw;
        }

        if (falha is not null)
        {
            await LimparAsync(documento, confirmando, podeChegarDepois: false);
        }

        return falha;

        async Task<Falha?> GravarAsync()
        {
            await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
            if (anterior is not null)
            {
                documento.Substituir(anterior);
            }

            banco.Documentos.Add(documento);
            try
            {
                if (await banco.SalvarOuRecusarAsync(cancelamento) is { } repetido)
                {
                    return repetido;
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                // Durante o envio, outro pedido substituiu ou revogou a versão anterior.
                return Repeticoes.Substituicao;
            }

            // Sem cancelamento: interromper aqui deixaria a dúvida de se o documento foi gravado.
            confirmando = true;
            await transacao.CommitAsync(CancellationToken.None);
            return null;
        }
    }

    /// <summary>Não usa o cancelamento do pedido, que costuma ser o motivo de estar aqui.</summary>
    /// <param name="confirmando">
    /// A gravação falhou no último passo e pode ter valido. O arquivo de um documento gravado fica.
    /// </param>
    /// <param name="podeChegarDepois">
    /// O envio foi interrompido sem resposta, e o serviço ainda pode terminá-lo depois da exclusão.
    /// </param>
    private async Task LimparAsync(Documento documento, bool confirmando, bool podeChegarDepois)
    {
        try
        {
            if (confirmando
                && await banco.Documentos.AnyAsync(d => d.Id == documento.Id, CancellationToken.None))
            {
                return;
            }

            var apagou = await armazenamento.ApagarAsync(
                documento.CaminhoStorage, CancellationToken.None);
            if (!apagou && podeChegarDepois)
            {
                log.LogWarning(
                    "Arquivo sem documento pode aparecer no armazenamento: {Caminho}",
                    documento.CaminhoStorage);
            }
        }
        catch (Exception erro)
        {
            // Quem pediu precisa do erro original, e não deste.
            log.LogError(
                "Arquivo sem documento ficou no armazenamento: {Caminho} ({Motivo})",
                documento.CaminhoStorage, erro.GetType().Name);
        }
    }

    private static async Task<string> CalcularHashAsync(
        ArquivoRecebido arquivo, CancellationToken cancelamento)
    {
        await using var conteudo = arquivo.Abrir();
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(conteudo, cancelamento));
    }
}
