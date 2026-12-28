using System.Globalization;
using System.Text;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Seed;

/// <summary>Pessoas fictícias e as equipes de que participam.</summary>
internal static class Pessoas
{
    private static readonly Guid Juridico = Ids.Equipe.Juridico;
    private static readonly Guid Compras = Ids.Equipe.Compras;
    private static readonly Guid Projetos = Ids.Equipe.Projetos;

    private static readonly Pessoa[] DaAurora =
    [
        new(Ids.Pessoa.Marina, "Marina Couto", "2025-01-10",
            Diretor(Juridico, "2025-01-10"),
            Colaborador(Compras, "2025-03-03"),
            Colaborador(Projetos, "2025-06-09")),
        new(Ids.Pessoa.Beatriz, "Beatriz Lemos", "2025-01-09", Diretor(Compras, "2025-01-09")),
        new(Ids.Pessoa.Andre, "André Sales", "2025-01-09", Diretor(Projetos, "2025-01-09")),
        new(Ids.Pessoa.Rafael, "Rafael Nunes", "2025-02-17",
            Colaborador(Compras, "2025-02-17"),
            Colaborador(Projetos, "2025-08-11")),
        DeUmaEquipe(Ids.Pessoa.Bruno, "Bruno Teixeira", Juridico, "2025-08-04"),
        DeUmaEquipe(Ids.Pessoa.Camila, "Camila Duarte", Juridico, "2025-02-10"),
        DeUmaEquipe(Ids.Pessoa.Daniela, "Daniela Rocha", Juridico, "2026-06-01"),
        DeUmaEquipe(Ids.Pessoa.Igor, "Igor Santana", Juridico, "2025-03-17"),
        new(Ids.Pessoa.Lucas, "Lucas Ferraz", "2025-02-10",
            Colaborador(Juridico, "2025-02-10"),
            Colaborador(Projetos, "2025-04-07")),
        DeUmaEquipe(Ids.Pessoa.Paula, "Paula Reis", Juridico, "2025-05-12"),
        DeUmaEquipe(Ids.Pessoa.Renata, "Renata Alves", Juridico, "2026-03-02"),
        DeUmaEquipe(Ids.Pessoa.Fabio, "Fábio Moura", Projetos, "2025-01-20"),
        DeUmaEquipe(Ids.Pessoa.Tiago, "Tiago Moraes", Compras, "2025-02-03"),
        DeUmaEquipe(Ids.Pessoa.Joao, "João Paiva", Compras, "2025-04-14"),
        new(Ids.Pessoa.Vitor, "Vitor Sampaio", "2026-12-07"),
        // Saiu de Compras e não voltou.
        new(Ids.Pessoa.Eduardo, "Eduardo Pires", "2025-01-13",
            new Entrada(Compras, PapelEquipe.Colaborador, "2025-01-13", SaiuEm: "2026-09-30"))
        {
            Ativa = false,
        },
        new(Ids.Pessoa.Silvia, "Sílvia Ramos", "2025-03-17") { Ativa = false },

        .. Colaboradores(130, Compras,
            ("Iara Campos", "2025-02-24"),
            ("Larissa Pinto", "2025-05-05"),
            ("Marcelo Vieira", "2025-07-01"),
            ("Nádia Freitas", "2025-09-15"),
            ("Otávio Brandão", "2026-01-12"),
            ("Simone Braga", "2026-04-22")),
        .. Colaboradores(140, Projetos,
            ("Hugo Tavares", "2025-01-27"),
            ("Ícaro Bento", "2025-02-05"),
            ("Jéssica Lopes", "2025-02-12"),
            ("Jorge Amaro", "2025-03-10"),
            ("Karina Vidal", "2025-03-24"),
            ("Leandro Souza", "2025-04-02"),
            ("Lívia Barreto", "2025-04-28"),
            ("Luana Siqueira", "2025-05-19"),
            ("Mateus Rangel", "2025-06-02"),
            ("Milena Castro", "2025-06-23"),
            ("Natália Cruz", "2025-07-14"),
            ("Paulo Estrela", "2025-08-18"),
            ("Priscila Gomes", "2025-09-08"),
            ("Rodrigo Lacerda", "2025-10-20"),
            ("Sabrina Melo", "2026-01-19"),
            ("Sérgio Luz", "2026-02-23"),
            ("Thaís Nogueira", "2026-05-04"),
            ("Wagner Prado", "2026-08-10")),
    ];

    public static IEnumerable<Usuario> Criar(DatasDoSeed datas)
    {
        yield return Novo(
            Ids.Pessoa.Carlos, null, "Carlos Mendes", "gestia", PapelSistema.SuperAdmin,
            "2025-01-06");
        yield return Novo(
            Ids.Pessoa.Helena, Ids.Empresa.Aurora, "Helena Prado", "aurora", PapelSistema.Admin,
            "2025-01-08");
        yield return Novo(
            Ids.Pessoa.Nelson, Ids.Empresa.Bosque, "Nelson Prates", "bosque", PapelSistema.Admin,
            "2026-05-19");
        yield return Novo(
            Ids.Pessoa.Patricia, Ids.Empresa.Delta, "Patrícia Duarte", "delta", PapelSistema.Admin,
            "2025-07-22");

        foreach (var pessoa in DaAurora)
        {
            var usuario = Novo(
                pessoa.Id, Ids.Empresa.Aurora, pessoa.Nome, "aurora", PapelSistema.Usuario,
                pessoa.CriadaEm);
            if (!pessoa.Ativa)
            {
                usuario.Desativar();
            }

            yield return usuario;
        }

        Usuario Novo(
            Guid id, Guid? empresaId, string nome, string dominio, PapelSistema papel,
            string criadoEm) =>
            new(empresaId, nome, EmailDe(nome, dominio), papel, datas.Instante(criadoEm), id);
    }

    public static IEnumerable<MembroEquipe> CriarVinculos(DatasDoSeed datas)
    {
        foreach (var pessoa in DaAurora)
        {
            foreach (var entrada in pessoa.Equipes)
            {
                var vinculo = new MembroEquipe(
                    entrada.EquipeId, pessoa.Id, entrada.Papel, datas.Instante(entrada.EntrouEm));
                if (entrada.SaiuEm is { } saida)
                {
                    vinculo.Encerrar(datas.Instante(saida));
                }

                yield return vinculo;
            }
        }
    }

    private static Entrada Diretor(Guid equipeId, string entrouEm) =>
        new(equipeId, PapelEquipe.Diretor, entrouEm);

    private static Entrada Colaborador(Guid equipeId, string entrouEm) =>
        new(equipeId, PapelEquipe.Colaborador, entrouEm);

    private static Pessoa DeUmaEquipe(Guid id, string nome, Guid equipeId, string entrouEm) =>
        new(id, nome, entrouEm, Colaborador(equipeId, entrouEm));

    private static IEnumerable<Pessoa> Colaboradores(
        int primeiroId, Guid equipeId, params (string Nome, string EntrouEm)[] pessoas) =>
        pessoas.Select((p, i) => DeUmaEquipe(Ids.De(primeiroId + i), p.Nome, equipeId, p.EntrouEm));

    /// <summary>"Fábio Moura" na Aurora vira <c>fabio.moura@aurora.com.br</c>.</summary>
    private static string EmailDe(string nome, string dominio)
    {
        var semAcentos = nome.Normalize(NormalizationForm.FormD).Where(
            c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        var usuario = string.Concat(semAcentos).ToLowerInvariant().Replace(' ', '.');
        return $"{usuario}@{dominio}.com.br";
    }

    private sealed record Entrada(
        Guid EquipeId, PapelEquipe Papel, string EntrouEm, string? SaiuEm = null);

    private sealed record Pessoa(Guid Id, string Nome, string CriadaEm, params Entrada[] Equipes)
    {
        public bool Ativa { get; init; } = true;
    }
}
