using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Plataforma.Application.Comum;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Relatorios;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Auditoria;

/// <summary>
/// Grava o registro de cada mudança na mesma transação dela. Comandos em lote, como
/// <c>ExecuteUpdate</c>, não passam por aqui.
/// </summary>
internal sealed class InterceptorDeAuditoria(
    IUsuarioAtual usuario, IContextoOrganizacao contexto, IRelogio relogio)
    : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Registrar(eventData.Context!);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Registrar(eventData.Context!);
        return ValueTask.FromResult(result);
    }

    private void Registrar(DbContext banco)
    {
        // Sobram de um salvamento que falhou. Sem isto, tentar de novo gravaria a mudança duas vezes.
        foreach (var sobra in banco.ChangeTracker.Entries<LogAuditoria>()
            .Where(e => e.State == EntityState.Added).ToList())
        {
            sobra.State = EntityState.Detached;
        }

        var agora = relogio.Agora;
        var registros = banco.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .Where(e => CamposAuditados.PorEntidade.ContainsKey(e.Metadata.ClrType))
            .Where(e => !SoIndexacao(e))
            .Select(e => CriarRegistro(banco, e, agora))
            .ToList();
        banco.AddRange(registros);
    }

    /// <summary>Os passos da indexação são do sistema, e não uma decisão de alguém.</summary>
    private static bool SoIndexacao(EntityEntry entrada) =>
        entrada is { State: EntityState.Modified, Entity: Documento }
        && !CamposAuditados.PorEntidade[typeof(Documento)].ComValor
            .Any(c => entrada.Property(c).IsModified);

    private LogAuditoria CriarRegistro(DbContext banco, EntityEntry entrada, DateTimeOffset agora)
    {
        var criou = entrada.State == EntityState.Added;
        var (organizacaoId, entidadeId) = entrada.Entity switch
        {
            Organizacao o => (o.Id, o.Id),
            Usuario u => (u.OrganizacaoId, u.Id),
            Equipe e => (e.OrganizacaoId, e.Id),
            MembroEquipe m => ((Guid?)EmpresaDaEquipe(banco, m.EquipeId), m.EquipeId),
            Documento d => ((Guid?)EmpresaDaEquipe(banco, d.EquipeId), d.Id),
            Decisao d => ((Guid?)EmpresaDaEquipe(banco, d.EquipeId), d.Id),
            Acao a => ((Guid?)EmpresaDaEquipe(banco, a.EquipeId), a.Id),
            Relatorio r => ((Guid?)EmpresaDaEquipe(banco, r.EquipeId), r.Id),
            _ => throw new InvalidOperationException(
                $"A auditoria não sabe de que empresa é {entrada.Metadata.ClrType.Name}."),
        };

        return new LogAuditoria(
            organizacaoId,
            usuario.Id,
            criou ? AcaoAuditoria.Criou : AcaoAuditoria.Alterou,
            entrada.Metadata.ClrType.Name,
            entidadeId,
            Dados(entrada, criou).ToJsonString(),
            agora);
    }

    private Guid EmpresaDaEquipe(DbContext banco, Guid equipeId) =>
        banco.ChangeTracker.Entries<Equipe>()
            .FirstOrDefault(e => e.Entity.Id == equipeId)?.Entity.OrganizacaoId
        ?? contexto.OrganizacaoId
        ?? throw new InvalidOperationException(
            "Defina a empresa do escopo antes de mudar o que é de uma equipe.");

    private static JsonObject Dados(EntityEntry entrada, bool criou)
    {
        var campos = CamposAuditados.PorEntidade[entrada.Metadata.ClrType];
        var dados = new JsonObject();

        if (entrada.Entity is MembroEquipe membro)
        {
            dados["usuarioId"] = membro.UsuarioId;
        }

        foreach (var campo in campos.ComValor.Select(entrada.Property))
        {
            if (criou)
            {
                dados[Chave(campo)] = Valor(campo.CurrentValue);
            }
            else if (campo.IsModified)
            {
                dados[Chave(campo)] = new JsonObject
                {
                    ["antes"] = Valor(campo.OriginalValue),
                    ["depois"] = Valor(campo.CurrentValue),
                };
            }
        }

        foreach (var (campo, aviso) in campos.SoAviso)
        {
            if (!criou && entrada.Property(campo).IsModified)
            {
                dados[aviso] = true;
            }
        }

        return dados;
    }

    private static string Chave(PropertyEntry campo) =>
        JsonNamingPolicy.CamelCase.ConvertName(campo.Metadata.Name);

    private static JsonNode? Valor(object? valor) => JsonSerializer.SerializeToNode(valor, Json);
}
