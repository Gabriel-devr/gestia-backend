using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Application.Empresas;

/// <summary>Lê o cadastro e os contadores das empresas. Nada do que elas escreveram passa por aqui.</summary>
public sealed class ConsultarEmpresas(IBanco banco, IRelogio relogio)
{
    /// <summary>Por nome. Filtro vazio não filtra, e um status desconhecido não acha nada.</summary>
    /// <param name="busca">Parte do nome ou do CNPJ, com ou sem a pontuação dele.</param>
    public async Task<IReadOnlyList<EmpresaDaPlataforma>> ListarAsync(
        string? status, string? busca, CancellationToken cancelamento)
    {
        var empresas = Todas();
        if (!string.IsNullOrEmpty(status))
        {
            if (Leitura.Opcao<StatusOrganizacao>(status) is not { } procurado)
            {
                return [];
            }

            empresas = empresas.Where(o => o.Status == procurado);
        }

        var lista = await Ver(empresas.OrderBy(o => o.Nome).ThenBy(o => o.Id))
            .ToListAsync(cancelamento);

        // Aqui, e não no banco: lá, as maiúsculas com acento dependem do idioma do servidor.
        var texto = busca?.Trim().ToLowerInvariant() ?? "";
        var digitos = SemPontuacao(texto);
        return texto == ""
            ? lista
            : lista.FindAll(e => Contem(e.Nome, texto)
                || (digitos != "" && Contem(SemPontuacao(e.Cnpj), digitos)));
    }

    public Task<EmpresaDaPlataforma> ObterAsync(Guid empresaId, CancellationToken cancelamento) =>
        Ver(Todas().Where(o => o.Id == empresaId)).SingleAsync(cancelamento);

    public Task<Organizacao?> AcharAsync(Guid empresaId, CancellationToken cancelamento) =>
        Todas().SingleOrDefaultAsync(o => o.Id == empresaId, cancelamento);

    /// <summary>Sem o filtro por empresa, que também deixa de valer nas contagens de cada uma.</summary>
    private IQueryable<Organizacao> Todas() =>
        banco.Organizacoes.IgnoreQueryFilters([Filtros.Organizacao]);

    private IQueryable<EmpresaDaPlataforma> Ver(IQueryable<Organizacao> empresas)
    {
        var (inicio, fim) = relogio.MesAtual;
        return empresas.Select(o => new EmpresaDaPlataforma(
            o.Id,
            o.Nome,
            Cnpj.Formatar(o.Cnpj),
            o.Status,
            o.CriadoEm,
            banco.Usuarios.Count(u => u.OrganizacaoId == o.Id),
            banco.Documentos.Count(d => d.Equipe.OrganizacaoId == o.Id),
            banco.Consultas.Count(c => c.Equipe.OrganizacaoId == o.Id
                && c.CriadoEm >= inicio && c.CriadoEm < fim)));
    }

    private static bool Contem(string texto, string procurado) =>
        texto.ToLowerInvariant().Contains(procurado, StringComparison.Ordinal);

    private static string SemPontuacao(string texto) =>
        texto.Replace(".", "").Replace("-", "").Replace("/", "");
}
