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

`escopo.md` e `telas.md` são citados no front, mas não estão nos repositórios. Não invente o conteúdo deles: registre a dúvida.

## Decisões do usuário

- **Banco:** PostgreSQL hospedado no Supabase, com EF Core (Npgsql). O uso de outros serviços do Supabase, como Storage e Auth, não está decidido.

## Workflow

O trabalho passa por gates, conduzidos pela skill `/orquestrar`. O estado fica em `docs/workflow/ESTADO.md`.

**Enquanto o Gate 3 não estiver liberado pelo usuário, não crie código**: nada de `.cs`, `.csproj`, `.sln`, `.slnx`, migrations ou pacotes. Só documentos.

## Git

- Nunca trabalhe direto na `main`. Uma branch por etapa: `docs/...`, `feat/...`, `fix/...`, `chore/...`.
- Só o orquestrador faz commit, push e PR. Os agentes apenas escrevem arquivos.
- Commits e PRs são só do usuário: **sem `Co-Authored-By`, sem "Generated with" e sem menção a IA** em mensagens, PRs ou código.
- Mensagens em português, na terceira pessoa do presente, dizendo o efeito: "Impede que o proponente avalie a própria decisão".
- PR em português: o que muda, em lista curta, e no fim o resultado do build e dos testes.
- O merge é do usuário.

## Convenções

- Domínio, rotas, JSON, mensagens e documentos em português, com os mesmos termos do front (`Equipe`, `Decisao`, `TrechoDocumento`). Identificadores sem acento.
- Comentário só para explicar um porquê que o código não mostra.
- O repositório é público: nenhum segredo, chave, connection string com senha ou dado pessoal real. Em desenvolvimento, `dotnet user-secrets`.
