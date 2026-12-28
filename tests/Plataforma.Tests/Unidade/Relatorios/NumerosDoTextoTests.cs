using Plataforma.Application.Relatorios;

namespace Plataforma.Tests.Unidade.Relatorios;

public sealed class NumerosDoTextoTests
{
    [Theory]
    [InlineData("Sem número nenhum.", "")]
    [InlineData("Aditivos acima de R$ 50 mil.", "50000")]
    [InlineData("Aditivos acima de R$ 50.000,00.", "50000")]
    [InlineData("Cinquenta mil reais.", "50000")]
    [InlineData("Cento e vinte e três sacos.", "123")]
    [InlineData("Dois e três.", "2 3")]
    [InlineData("Dois milhões e quinhentos mil.", "2500000")]
    [InlineData("Multa de 10% ou de dez por cento.", "10%")]
    [InlineData("Até 15/12/2026.", "12 15 2026")]
    [InlineData("Seção 4.3.", "4.3")]
    [InlineData("São 9**7** casos.", "97")]
    [InlineData("São ９ casos.", "9")]
    [InlineData("Metade delas.", "metade")]
    [InlineData("Um contrato e uma compra.", "")]
    public void Le_o_valor_escrito_de_qualquer_jeito(string texto, string esperados) =>
        Assert.Equal(
            esperados.Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal),
            NumerosDoTexto.Ler(texto).Valores.Order(StringComparer.Ordinal));

    /// <summary>Com 6 propostas, 3 aprovadas, 7 ações, 1 concluída, 2 atrasadas e 2 documentos.</summary>
    [Theory]
    [InlineData("A equipe propôs seis decisões.", "6 decisão")]
    [InlineData("3 decisões foram aprovadas.", "3 aprovada")]
    [InlineData("Foram aprovadas três decisões.", "3 aprovada")]
    [InlineData("Foram aprovadas, no período, três decisões.", "3 aprovada")]
    [InlineData("Aprovadas: 3; rejeitadas: 0.", "3 aprovada|0 rejeitada")]
    [InlineData("Uma foi concluída.", "1 concluída")]
    [InlineData("Só uma ação foi concluída.", "1 concluída")]
    [InlineData("Duas ações já passaram do prazo.", "2 atrasada")]
    [InlineData("Nenhuma decisão foi rejeitada.", "0 rejeitada")]
    [InlineData("Três foram recusadas.", "3 rejeitada")]
    [InlineData("Foram finalizadas duas ações.", "2 concluída")]
    [InlineData("Foram concluídas duas ações.", "2 concluída")]
    [InlineData("Concluídas duas.", "2 concluída")]
    [InlineData("A equipe propôs três decisões.", "3 decisão")]
    [InlineData("Houve duas rejeições.", "2 rejeitada")]
    [InlineData("Houve quatro aprovações no período.", "4 aprovada")]
    [InlineData("Das ações, duas terminaram.", "2 concluída")]
    [InlineData("Foram concluídas, ao todo, duas.", "2 concluída")]
    [InlineData("A equipe aprovou três no período.", "3 aprovada")]
    public void Conta_na_situacao_da_frase_venha_ela_antes_ou_depois(string texto, string esperados) =>
        ConferirContagens(texto, esperados);

    /// <summary>Não há como saber de qual total a frase fala, então ela não é igual a nenhum.</summary>
    [Theory]
    [InlineData("Três decisões engavetadas.", "3 ?")]
    [InlineData("Três engavetadas.", "3 ?")]
    [InlineData("Seis decisões tratam de multas.", "6 ?")]
    [InlineData("Três importantes decisões.", "3 ?")]
    [InlineData("Três das decisões foram revistas.", "3 ?")]
    [InlineData("Três delas tratam de multas.", "3 ?")]
    [InlineData("Três ações foram aprovadas.", "3 ?")]
    [InlineData("Três ações pendentes.", "3 ?")]
    [InlineData("Seis decisões não foram aprovadas.", "6 ?")]
    [InlineData("Das seis decisões, três foram aprovadas.", "3 ?|6 ?")]
    [InlineData("Metade das ações foi concluída.", "metade concluída")]
    [InlineData("10% das ações foram concluídas.", "10% concluída")]
    public void Contagem_que_diz_mais_do_que_um_total_nao_e_entendida(string texto, string esperados) =>
        ConferirContagens(texto, esperados);

    [Theory]
    [InlineData("A exigência de parecer para multa acima de 10% aguarda avaliação.")]
    [InlineData("A multa de dez por cento foi aprovada.")]
    [InlineData("O Relatório de Sondagem do Lote 7 foi enviado.")]
    [InlineData("A equipe aprovou três cotações para compras acima de R$ 10 mil.")]
    [InlineData("Foi aprovada a revisão da cláusula 3.")]
    [InlineData("A migração dos pareceres de 2026 está em andamento.")]
    [InlineData("A ação com prazo em 23/12/2026 está em andamento.")]
    [InlineData("A ação com prazo em 23/12 está em andamento.")]
    [InlineData("A compra do dia 15 foi aprovada.")]
    [InlineData("A compra acima de R$ 50 mil foi aprovada.")]
    [InlineData("A compra de R$ 82 foi aprovada.")]
    [InlineData("O prazo de entrega é de 5 dias úteis.")]
    [InlineData("A decisão aprovada pede três cotações por compra.")]
    [InlineData("A compra aguarda três cotações.")]
    [InlineData("Uma decisão aprovada muda a regra.")]
    [InlineData("Foi aprovada uma regra de compras.")]
    public void Numero_do_assunto_nao_conta_itens(string texto) => ConferirContagens(texto, "");

    private static void ConferirContagens(string texto, string esperadas) => Assert.Equal(
        esperadas.Split('|', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal),
        NumerosDoTexto.Ler(texto).Contagens.Order(StringComparer.Ordinal));
}
