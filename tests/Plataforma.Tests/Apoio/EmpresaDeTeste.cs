using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Tests.Apoio;

/// <summary>Uma empresa só do teste, com pessoas que conseguem entrar.</summary>
public sealed class EmpresaDeTeste(ApiComBanco api, Usuario admin)
{
    public Guid Id { get; } = admin.OrganizacaoId!.Value;

    public Usuario Admin { get; } = admin;

    public async Task<Usuario> PessoaAsync(string nome, bool ativa = true)
    {
        var pessoa = ApiComBanco.NovaPessoa(Id, nome, ativa);
        await api.Banco.GravarAsync(pessoa);
        return pessoa;
    }

    /// <summary>Equipe com os membros informados, todos com a entrada em <see cref="Exemplos.Agora"/>.</summary>
    public async Task<Guid> EquipeAsync(
        string nome, params (Usuario Pessoa, PapelEquipe Papel)[] membros)
    {
        var equipe = new Equipe(Id, nome, null, Exemplos.Agora);
        await api.Banco.GravarAsync(
        [
            equipe,
            .. membros.Select(
                m => new MembroEquipe(equipe.Id, m.Pessoa.Id, m.Papel, Exemplos.Agora)),
        ]);
        return equipe.Id;
    }

    /// <summary>Documento vigente, com o arquivo guardado.</summary>
    public async Task<Documento> DocumentoAsync(
        Guid equipeId, Usuario autor, string titulo = "Norma", DateTimeOffset? em = null)
    {
        Documento? documento = null;
        await api.MudarComoAsync(Id, async banco =>
        {
            var equipe = await banco.Equipes.SingleAsync(
                e => e.Id == equipeId, TestContext.Current.CancellationToken);
            documento = new Documento(
                equipe, titulo, TipoDocumento.Norma,
                new("norma.pdf", FormatoDeArquivo.Pdf, 1_000, Exemplos.HashNovo()),
                autor.Id, em ?? Exemplos.Agora);
            banco.Documentos.Add(documento);
        });
        api.Api.Armazenamento.Arquivos[documento!.CaminhoStorage] = (documento.MimeType, []);
        return documento;
    }
}
