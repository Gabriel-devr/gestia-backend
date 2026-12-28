using FluentValidation;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Application.Decisoes;

internal sealed class ValidadorDeProposta : AbstractValidator<PropostaConferida>
{
    public ValidadorDeProposta()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Dados.Titulo)
            .Obrigatorio("Informe o título.")
            .NoMaximo(Decisao.TamanhoTitulo)
            .OverridePropertyName("titulo");
        RuleFor(x => x.Dados.Contexto)
            .Obrigatorio("Descreva o contexto.")
            .NoMaximo(Decisao.TamanhoTexto)
            .OverridePropertyName("contexto");
        RuleFor(x => x.Dados.Alternativas)
            .NoMaximo(Decisao.TamanhoTexto)
            .OverridePropertyName("alternativas");
        RuleFor(x => x.Dados.Justificativa)
            .Obrigatorio("Explique a justificativa.")
            .NoMaximo(Decisao.TamanhoTexto)
            .OverridePropertyName("justificativa");
        RuleFor(x => x.FontesDaEquipe)
            .Equal(true)
            .WithMessage("Uma das fontes não pertence a esta equipe.")
            .OverridePropertyName("trechoIds");
        RuleFor(x => x.OrigemDaEquipe)
            .Equal(true)
            .WithMessage("A pergunta de origem não existe nesta equipe.")
            .OverridePropertyName("consultaOrigemId");
    }
}

internal sealed class ValidadorDeAprovacao : AbstractValidator<AprovarDecisao>
{
    public ValidadorDeAprovacao() =>
        RuleFor(x => x.Comentario)
            .NoMaximo(Decisao.TamanhoComentario)
            .OverridePropertyName("comentario");
}

internal sealed class ValidadorDeRejeicao : AbstractValidator<RejeitarDecisao>
{
    public ValidadorDeRejeicao() =>
        RuleFor(x => x.Comentario)
            .Cascade(CascadeMode.Stop)
            .Obrigatorio("Explique o motivo da rejeição.")
            .NoMaximo(Decisao.TamanhoComentario)
            .OverridePropertyName("comentario");
}
