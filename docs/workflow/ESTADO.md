# Estado do workflow

| Gate                                  | Situação     |
| ------------------------------------- | ------------ |
| 1. Proposta de arquitetura e modelo   | Em andamento |
| 2. Aprovação do usuário               | Pendente     |
| 3. Permissão para construir           | **Fechado**  |
| 4. Revisão ao fim de cada etapa       | Contínuo     |

Com o Gate 3 fechado, nenhum código é criado.

## Aprovações do usuário

Nenhuma ainda.

## Decisões do usuário

- 2026-12-27: o banco é PostgreSQL, pelo Supabase.
- 2026-12-27: o documento de escopo passa a ser a referência de arquitetura, modelo e deploy. Cópia local em `docs/local/`, fora do git.
- 2026-12-27: o merge dos PRs é feito pelo orquestrador. Os gates 2 e 3 continuam dependendo do usuário.

## Pendências

- `telas.md`, citado no front, não está disponível.
- Refresh token: pedido pelo usuário, mas ausente do escopo e do front. A proposta traz opções para o Gate 2.

## Revisões

Nenhuma ainda.
