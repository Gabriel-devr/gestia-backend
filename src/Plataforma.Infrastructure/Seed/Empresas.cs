using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Infrastructure.Seed;

/// <summary>Empresas e equipes fictícias.</summary>
internal static class Empresas
{
    public static IEnumerable<Organizacao> Criar(DatasDoSeed datas)
    {
        yield return Nova(
            Ids.Empresa.Aurora, "Aurora Engenharia", "12.345.678/0001-90", "2025-01-08");
        yield return Nova(
            Ids.Empresa.Bosque, "Bosque Paisagismo", "23.418.905/0001-12", "2026-05-19");
        yield return Nova(Ids.De(4), "Cia. do Grão Alimentos", "08.774.213/0001-55", "2025-03-14");
        yield return Nova(Ids.De(5), "Clínica Santa Rita", "31.902.664/0001-08", "2025-09-02");
        yield return Nova(
            Ids.Empresa.Delta, "Delta Logística", "17.560.338/0001-71", "2025-07-22",
            StatusOrganizacao.Suspensa);
        yield return Nova(Ids.De(6), "Editora Pátio", "40.221.897/0001-34", "2026-02-11");
        yield return Nova(Ids.De(7), "Farol Contabilidade", "05.639.140/0001-26", "2025-10-06");
        yield return Nova(
            Ids.De(8), "Instituto Girassol", "28.115.472/0001-60", "2026-03-30",
            StatusOrganizacao.Suspensa);
        yield return Nova(Ids.De(9), "Moinho Santa Fé", "19.307.558/0001-43", "2025-11-17");
        yield return Nova(Ids.De(10), "Norte Energia Solar", "36.840.217/0001-09", "2026-01-26");
        yield return Nova(Ids.De(11), "Olaria do Vale", "14.092.763/0001-88", "2026-06-08");
        yield return Nova(Ids.De(12), "Rede Vida Farma", "09.531.426/0001-37", "2025-08-12");

        Organizacao Nova(
            Guid id, string nome, string cnpj, string cadastro,
            StatusOrganizacao status = StatusOrganizacao.Ativa)
        {
            var empresa = new Organizacao(nome, cnpj, datas.Instante(cadastro), id);
            empresa.AlterarStatus(status);
            return empresa;
        }
    }

    /// <summary>Cada equipe nasce junto com a empresa dela.</summary>
    public static IEnumerable<Equipe> CriarEquipes(DatasDoSeed datas)
    {
        yield return Nova(
            Ids.Equipe.Juridico, Ids.Empresa.Aurora, "Jurídico", "Contratos, pareceres e riscos",
            "2025-01-08");
        yield return Nova(
            Ids.Equipe.Compras, Ids.Empresa.Aurora, "Compras", "Cotações, fornecedores e pedidos",
            "2025-01-08");
        yield return Nova(
            Ids.Equipe.Projetos, Ids.Empresa.Aurora, "Engenharia de Projetos",
            "Projetos, memoriais e listas de materiais", "2025-01-08");
        yield return Nova(
            Ids.Equipe.Jardins, Ids.Empresa.Bosque, "Jardins", "Plantio, poda e irrigação",
            "2026-05-19");

        Equipe Nova(Guid id, Guid empresaId, string nome, string descricao, string criadaEm) =>
            new(empresaId, nome, descricao, datas.Instante(criadaEm), id);
    }
}
