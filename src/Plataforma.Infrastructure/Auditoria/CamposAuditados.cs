using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Relatorios;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Auditoria;

/// <summary>
/// O que a auditoria pode gravar de cada entidade. Entidade fora da lista não é auditada, e campo
/// fora dela nunca chega ao log: o log não pode ser corrigido depois.
/// </summary>
/// <param name="ComValor">Campos gravados com o conteúdo.</param>
/// <param name="SoAviso">
/// Campos cuja mudança é registrada sem o conteúdo, com o nome que ela recebe no log.
/// </param>
internal sealed record CamposAuditados(
    string[] ComValor, params (string Campo, string Aviso)[] SoAviso)
{
    public static readonly IReadOnlyDictionary<Type, CamposAuditados> PorEntidade =
        new Dictionary<Type, CamposAuditados>
        {
            [typeof(Organizacao)] = new(
                [nameof(Organizacao.Nome), nameof(Organizacao.Cnpj), nameof(Organizacao.Status)]),
            [typeof(Usuario)] = new(
                [nameof(Usuario.PapelSistema), nameof(Usuario.Ativo)],
                (nameof(Usuario.SenhaHash), "senhaRedefinida")),
            [typeof(Equipe)] = new(
                [nameof(Equipe.Nome), nameof(Equipe.Ativa)],
                (nameof(Equipe.Descricao), "descricaoAlterada")),
            [typeof(MembroEquipe)] = new(
            [
                nameof(MembroEquipe.Papel),
                nameof(MembroEquipe.EntrouEm),
                nameof(MembroEquipe.SaiuEm),
            ]),
            [typeof(Documento)] = new(
            [
                nameof(Documento.EquipeId),
                nameof(Documento.Titulo),
                nameof(Documento.Tipo),
                nameof(Documento.Status),
                nameof(Documento.SubstituiDocumentoId),
            ]),
            [typeof(Decisao)] = new(
            [
                nameof(Decisao.EquipeId),
                nameof(Decisao.Titulo),
                nameof(Decisao.Status),
                nameof(Decisao.PropostaPorId),
                nameof(Decisao.AvaliadaPorId),
                nameof(Decisao.ConsultaOrigemId),
            ]),
            [typeof(Acao)] = new(
            [
                nameof(Acao.EquipeId),
                nameof(Acao.DecisaoId),
                nameof(Acao.Titulo),
                nameof(Acao.ResponsavelId),
                nameof(Acao.Prazo),
                nameof(Acao.Status),
            ]),
            [typeof(Relatorio)] = new(
            [
                nameof(Relatorio.EquipeId),
                nameof(Relatorio.Tipo),
                nameof(Relatorio.PeriodoInicio),
                nameof(Relatorio.PeriodoFim),
            ]),
        };
}
