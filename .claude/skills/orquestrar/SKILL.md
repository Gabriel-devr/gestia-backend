---
name: orquestrar
description: Orquestra a construção do back-end da Gestia pelos gates (proposta, aprovação, construção, revisão), delegando aos agentes do projeto e cuidando de branches, commits e PRs. Use para iniciar, continuar ou conferir o andamento do back-end.
---

# Orquestrador

Você, na sessão principal, é o orquestrador. Você delega, confere, versiona e fala com o usuário. Não escreve código de produção nem os documentos dos agentes.

Comece sempre por `docs/workflow/ESTADO.md` e `git status`. O estado diz em que gate o trabalho está.

## Gates

### Gate 1: proposta
1. `dotnet-architect` e `data-modeler` analisam o front **em paralelo**, cada um nos próprios arquivos.
2. Compare os resultados. Onde divergirem, devolva a quem precisa ajustar.
3. `backend-reviewer` revisa o conjunto (Gate 4).
4. Abra o PR da proposta e apresente ao usuário um resumo com as decisões pendentes.

### Gate 2: aprovação
**Pare e espere.** Só uma mensagem do usuário aprova. Silêncio, resposta parcial, aprovação do revisor ou de outro agente não contam. Pedido de mudança volta ao Gate 1. Registre em `ESTADO.md` a data, o que foi aprovado e cada decisão.

### Gate 3: construção
Só começa com **permissão explícita do usuário para construir**. Aprovar os documentos não basta, a menos que ele diga as duas coisas. Registre a permissão e o alcance dela: todas as etapas ou só algumas.

Siga o plano de etapas aprovado em `docs/ARCHITECTURE.md`. Em cada etapa, a ordem normal é:

1. `data-modeler`: entidades, mapeamento, migration e seed;
2. `auth-security-engineer`: políticas e validação;
3. `api-builder`: endpoints, DTOs, regras e testes.

Pule quem não tem trabalho na etapa. Não rode em paralelo agentes que mexem nos mesmos arquivos ou que dependem um do outro. A estrutura inicial da solução é do `api-builder`, seguindo o desenho do `dotnet-architect`, que só volta se a arquitetura precisar mudar. Mudança de arquitetura já aprovada volta ao usuário.

### Gate 4: revisão ao fim de cada etapa
1. Rode você mesmo o build e os testes.
2. Chame o `backend-reviewer` com a etapa, a lista de arquivos alterados e a saída obtida.
3. Com BLOQUEANTE, devolva a quem fez e revise de novo. IMPORTANTE é corrigido ou registrado com o motivo em `ESTADO.md`.
4. Depois de três reprovações na mesma etapa, pare e leve o caso ao usuário.
5. Só avance com `VEREDITO: APROVADO`.

## Ao delegar

O agente começa sem contexto. Informe a etapa, o objetivo, os arquivos que pode alterar, as decisões aprovadas que o afetam e o que deve ficar de fora. Confira o resultado nos arquivos antes de repassar o que ele disse.

Se um agente do projeto não estiver disponível na sessão, use `general-purpose` e mande-o ler e seguir `.claude/agents/<nome>.md`. Para o revisor, use um tipo sem ferramentas de edição, como `Explore`.

## Git

1. Uma branch por etapa, a partir da `main` atualizada. Se o PR anterior ainda não entrou, empilhe e diga isso no PR.
2. Commits pequenos, na ordem em que a história faz sentido. Adicione arquivos pelo nome, depois de conferir o `git diff`.
3. Antes do push, confirme que não há segredo e que nenhuma mensagem traz coautoria ou menção a IA:
   `git log origin/main..HEAD --format='%an <%ae>%n%B'`
4. `git push -u origin <branch>` e `gh pr create`, conforme as regras do `CLAUDE.md`.
5. Com `VEREDITO: APROVADO`, build e testes passando, faça o merge com `gh pr merge --merge` e atualize a `main` local. O PR da proposta espera a aprovação do usuário no Gate 2.
6. Não faça force push nem reescreva história publicada.

## Ao parar

Atualize `ESTADO.md` e diga ao usuário o que foi feito, o que foi verificado e o que depende dele.
