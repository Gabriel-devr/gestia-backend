# Gestia: back-end

API em C# / ASP.NET Core que substitui o mock do front-end Angular. O front está pronto e fica em `../gestia-frontend`. **Ele é somente leitura**: nenhum trabalho deste repositório altera arquivos lá.

## Fonte da verdade

Quando duas fontes divergirem, vale a primeira desta lista, e a divergência é relatada:

1. `src/app/core/models/*.ts`: formato exato do JSON (nomes, nulos, enums, datas).
2. `src/mock/dominios/*.ts` e `src/mock/servidor/*.ts`: rotas, status HTTP, mensagens, filtros, ordenação e autorização por endpoint.
3. `src/mock/banco/*.ts`: colunas, sementes e montagem das respostas (`visoes.ts`).
4. `src/app/features/*/data-access/*.service.ts`, `src/app/core/auth`, `src/app/core/http`: como cada endpoint é chamado e como os erros são tratados.
5. `src/app/core/guards/*.ts` e os arquivos `*.routes.ts`: papel exigido por tela.
6. `docs/contratos-pendentes.md`: o que ainda precisava ser combinado.

Os guards protegem telas; a API protege dados. O mock às vezes libera mais do que a tela (o Admin lê consultas, por exemplo). A política do endpoint segue o mock, não o guard.

O **documento de escopo** fica em `docs/local/escopo.pdf`, fora do git. Ele manda em arquitetura, modelo de dados, pipeline de IA, segurança e deploy, e as suas "Decisões tomadas nesta revisão" valem sobre o mock:

- `GET /equipes/{id}/membros` traz `podeRedefinirSenha` em cada membro;
- remover o último diretor de uma equipe responde 409;
- o Admin inclui ao menos um diretor ao criar uma equipe;
- o link de nova senha vai para o log da API.

No formato do JSON, nas mensagens e nos status, valem os models e o mock. O que for de fase 2 ou 3 no escopo não entra. `telas.md` é citado no front, mas não está disponível: não invente o conteúdo dele.

## Decisões do usuário

- **Plataforma:** ASP.NET Core em .NET 10 (LTS), monólito modular em quatro projetos mais testes, em um container no Railway.
- **Banco:** PostgreSQL no Supabase, com EF Core (Npgsql) e pgvector, pelo Session pooler.
- **Arquivos:** Supabase Storage, em bucket privado, com link assinado.
- **IA:** Gemini, atrás de interface.
- **Autenticação:** JWT próprio, com `PasswordHasher` do ASP.NET Identity. O usuário pediu também refresh token, que o escopo e o front não preveem: a forma de encaixá-lo depende da aprovação dele.
- **Custo:** só planos gratuitos.

## Workflow

O trabalho passa por gates, conduzidos pela skill `/orquestrar`. O estado fica em `docs/workflow/ESTADO.md`.

**Enquanto o Gate 3 não estiver liberado pelo usuário, não crie código**: nada de `.cs`, `.csproj`, `.sln`, `.slnx`, migrations ou pacotes. Só documentos.

## Git

- Nunca trabalhe direto na `main`. Uma branch por etapa: `docs/...`, `feat/...`, `fix/...`, `chore/...`.
- Só o orquestrador faz commit, push e PR. Os agentes apenas escrevem arquivos.
- Commits e PRs são só do usuário: **sem `Co-Authored-By`, sem "Generated with" e sem menção a IA** em mensagens, PRs ou código.
- Mensagens em português, na terceira pessoa do presente, dizendo o efeito: "Impede que o proponente avalie a própria decisão".
- PR em português: o que muda, em lista curta, e no fim o resultado do build e dos testes.
- O orquestrador faz o merge, com merge commit, depois da revisão aprovada e com build e testes passando. O PR da proposta (Gate 1) só entra depois da aprovação do usuário no Gate 2. Fazer merge não libera gate nenhum.

## Convenções

- Domínio, rotas, JSON, mensagens e documentos em português, com os mesmos termos do front (`Equipe`, `Decisao`, `TrechoDocumento`). Identificadores sem acento.
- Comentário só para explicar um porquê que o código não mostra.
- O repositório é público: nenhum segredo, chave, connection string com senha ou dado pessoal real. Em desenvolvimento, `dotnet user-secrets`.
