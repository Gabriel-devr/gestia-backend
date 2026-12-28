using Npgsql;
using Plataforma.Application.Banco;
using Plataforma.Domain.Equipes;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

public sealed class UnicidadeTests(BancoDeTeste banco) : IClassFixture<BancoDeTeste>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("ana@exemplo.com", "ANA@Exemplo.com")]
    [InlineData("joão.ícaro@exemplo.com", "JOÃO.ÍCARO@exemplo.com")]
    public async Task Email_e_unico_entre_empresas_sem_diferenciar_maiusculas(
        string primeiro, string segundo)
    {
        var (uma, outra) = (Exemplos.Empresa(), Exemplos.Empresa());
        await banco.GravarAsync(uma, outra, Exemplos.Pessoa(uma, primeiro));

        await RecusarRepetidoAsync("IX_Usuario_EmailNormalizado", Exemplos.Pessoa(outra, segundo));
    }

    [Fact]
    public async Task Email_que_so_difere_no_acento_e_outro()
    {
        var empresa = Exemplos.Empresa();

        await banco.GravarAsync(
            empresa,
            Exemplos.Pessoa(empresa, "helio@exemplo.com"),
            Exemplos.Pessoa(empresa, "hélio@exemplo.com"));
    }

    [Fact]
    public async Task Cnpj_e_unico_com_ou_sem_pontuacao()
    {
        await banco.GravarAsync(Exemplos.Empresa("12.abc.345/01de-35"));

        await RecusarRepetidoAsync("IX_Organizacao_Cnpj", Exemplos.Empresa("12ABC34501DE35"));
    }

    [Fact]
    public async Task Nome_da_equipe_e_unico_so_dentro_da_empresa()
    {
        var (uma, outra) = (Exemplos.Empresa(), Exemplos.Empresa());
        await banco.GravarAsync(
            uma, outra, Exemplos.Equipe(uma, "Jurídico"), Exemplos.Equipe(outra, "Jurídico"));

        await RecusarRepetidoAsync(
            "IX_Equipe_OrganizacaoId_NomeNormalizado", Exemplos.Equipe(uma, " JURÍDICO "));
    }

    [Fact]
    public async Task Pessoa_tem_um_vinculo_por_equipe()
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        await banco.GravarAsync(
            empresa, equipe, pessoa,
            new MembroEquipe(equipe.Id, pessoa.Id, PapelEquipe.Diretor, Exemplos.Agora));

        await using var escopo = banco.Abrir(empresa.Id);
        escopo.Banco.Add(
            new MembroEquipe(equipe.Id, pessoa.Id, PapelEquipe.Colaborador, Exemplos.Agora));

        await ErrosDoBanco.ConferirRecusaAsync(
            () => escopo.Banco.SaveChangesAsync(TestContext.Current.CancellationToken),
            PostgresErrorCodes.UniqueViolation, "PK_MembroEquipe");
    }

    [Theory]
    [InlineData("na fila", true)]
    [InlineData("indexado", true)]
    [InlineData("revogado", true)]
    [InlineData("com erro", false)]
    [InlineData("substituido", false)]
    public async Task Mesmo_arquivo_so_volta_a_equipe_se_o_anterior_falhou_ou_foi_substituido(
        string situacao, bool recusa)
    {
        var empresa = Exemplos.Empresa();
        var pessoa = Exemplos.Pessoa(empresa);
        var (equipe, outra) = (Exemplos.Equipe(empresa), Exemplos.Equipe(empresa, "Outra"));
        var hash = Exemplos.HashNovo();
        var existente = Exemplos.Documento(equipe, pessoa, hash);
        await banco.GravarAsync(
            empresa, pessoa, equipe, outra, existente, Exemplos.Documento(outra, pessoa, hash));
        await using var escopo = banco.Abrir(empresa.Id);
        escopo.Banco.Attach(existente);
        switch (situacao)
        {
            case "indexado":
                existente.ConcluirIndexacao(1, Exemplos.Agora);
                break;
            case "revogado":
                existente.Revogar();
                break;
            case "com erro":
                existente.RecusarIndexacao("Falhou.");
                break;
            case "substituido":
                var sucessor = Exemplos.Documento(equipe, pessoa);
                sucessor.Substituir(existente);
                escopo.Banco.Add(sucessor);
                break;
        }

        await escopo.Banco.SaveChangesAsync(Cancelamento);

        Assert.Equal(recusa, await escopo.Banco.ArquivoEmUsoAsync(equipe.Id, hash, Cancelamento));
        escopo.Banco.Add(Exemplos.Documento(equipe, pessoa, hash));
        Assert.Equal(
            recusa ? Repeticoes.Arquivo : null,
            await escopo.Banco.SalvarOuRecusarAsync(Cancelamento));
    }

    private Task RecusarRepetidoAsync(string indice, object entidade) =>
        ErrosDoBanco.ConferirRecusaAsync(
            () => banco.GravarAsync(entidade), PostgresErrorCodes.UniqueViolation, indice);
}
