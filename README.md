# Gestia: API

API da Gestia, um sistema para equipes guardarem documentos, consultarem o conteúdo deles por perguntas e registrarem decisões e ações. Feita em C# com ASP.NET Core; o front-end é uma aplicação Angular em outro repositório.

A API cobre o acesso (entrada, cadastro da empresa, senha esquecida e sessão), o cadastro de pessoas e equipes, o envio de documentos, que são lidos e indexados, o assistente, que responde perguntas com base neles, as decisões, as ações, os painéis, os relatórios de período e a administração das empresas pelo dono da plataforma.

## Requisitos

- SDK do .NET 10 ou mais novo, com o runtime do ASP.NET Core 10
- PostgreSQL 17 com a extensão pgvector e suporte a ICU, como o da imagem `pgvector/pgvector:0.8.6-pg17`

## Como rodar

```sh
cp .env.example .env
# Preencha ConnectionStrings__Default, Jwt__Chave, as três Supabase__ e as três Gemini__ no .env
dotnet run --project src/Plataforma.Api
```

A chave dos tokens é qualquer texto aleatório de 32 bytes ou mais. Para gerar uma: `openssl rand -base64 48`.

A API responde em `http://localhost:5000`:

| Endereço | O que é |
| --- | --- |
| `/health` | Diz se o processo está de pé |
| `/swagger` | Documentação das rotas, só em desenvolvimento |

## Acesso

Toda rota exige um token de acesso, menos as de entrada, cadastro, senha e sessão, e o `/health`. O login e o cadastro devolvem o token de acesso no corpo, para o cabeçalho `Authorization: Bearer`, e gravam o de renovação em um cookie que o JavaScript não lê.

| Situação | O que acontece |
| --- | --- |
| O token de acesso vence, em 15 minutos | O site renova sem a pessoa notar: `POST /api/auth/renovar` troca o cookie e devolve outro. Reusar um cookie já trocado encerra a sessão, com 30 segundos de tolerância para duas abas |
| Senha redefinida, conta desativada pelo Admin ou saída | A sessão para de valer na hora |
| Empresa suspensa | Ninguém dela entra, e as sessões abertas são recusadas na hora. Elas não são encerradas: se a empresa for reativada, voltam a valer as que ainda estiverem no prazo |
| Conta desativada ou empresa suspensa direto no banco | A API pode levar até um minuto para recusar o token de acesso. A renovação é recusada na hora |

**Senha esquecida.** Ainda não há envio de e-mail: o link aparece no log da API. Quem lê o log consegue trocar a senha da pessoa enquanto o link valer, por até uma hora. Por isso, restrinja o acesso ao log.

**Papéis.** O Admin cuida da empresa inteira, e o Diretor, das equipes que dirige. O papel em cada equipe é lido do banco a cada pedido, então encerrar um vínculo tira o acesso na hora. Equipe de outra empresa responde 404, como se não existisse; da própria empresa, sem o papel exigido, 403.

## Plataforma

O SuperAdmin é o dono da plataforma e não pertence a nenhuma empresa. Ele lista as empresas, com o cadastro e três contadores (pessoas, documentos e consultas no mês, no fuso de `Fuso`), e suspende ou reativa cada uma. Toda rota de empresa responde 403 para ele: nenhum nome de pessoa, documento ou pergunta chega até lá. As duas rotas da plataforma respondem 403 para os outros papéis.

A suspensão corta o acesso das pessoas, e não o que já estava em andamento: um documento na fila é indexado assim mesmo. Cada mudança de status fica na auditoria, com quem a fez.

Nenhuma rota cria um SuperAdmin. Hoje, só os dados de demonstração trazem um.

## Documentos

O Admin e o Diretor enviam arquivos PDF ou DOCX de até 20 MB, e quem participa da equipe os lê. Os arquivos ficam em um bucket **privado** do Supabase Storage, que precisa existir antes: a API não o cria. Quem abre um documento recebe um link que vale por 5 minutos. Qualquer pessoa com o link abre o arquivo enquanto ele valer.

A chave em `Supabase__ServiceKey` dá acesso a todos os arquivos do projeto e só existe no servidor.

Se a gravação do documento falhar ou o envio for cancelado, o arquivo já guardado é apagado. Quando isso não dá certo, o log traz o caminho, para apagar o arquivo à mão:

| Linha no log | O que houve |
| --- | --- |
| "Arquivo sem documento ficou no armazenamento" | A exclusão falhou |
| "Arquivo sem documento pode aparecer no armazenamento" | O envio foi interrompido sem resposta, e o serviço ainda pode terminá-lo |

## Indexação

Um serviço de fundo, dentro da própria API, lê cada documento enviado: extrai o texto, divide-o em trechos, gera os vetores da busca e até três perguntas sugeridas com o Gemini. O documento passa de `Pendente` a `Processando` e a `Indexado`, ou a `Erro`, com o motivo.

O texto dos documentos é enviado ao Gemini. No plano gratuito, o Google pode usar o que recebe para melhorar os produtos dele: não envie documento sigiloso com uma chave desse plano.

A fila fica no banco. Se a API parar no meio, o documento volta à fila; se ela cair, ele é retomado em até 10 minutos.

| O que falhou | O que acontece |
| --- | --- |
| Arquivo ilegível, com senha, sem texto ou grande demais | `Erro` na hora |
| Cota do Gemini ou serviço fora do ar | A fila toda espera, de 1 minuto a 1 hora. `Erro` depois de 3 dias do envio |
| O Gemini demorou a responder | Só o documento espera, 15 minutos. `Erro` depois de 3 dias do envio |
| Chave ou modelo do Gemini errado | A fila toda espera 5 minutos por vez, com log crítico. `Erro` depois de 1 hora do envio |
| Outra falha | Até 5 tentativas, com esperas de 1 a 30 minutos |

PDF digitalizado, só com imagens, não é aceito. Tabela de PDF é lida linha a linha quando as linhas da grade estão desenhadas; sem elas, é lida como texto comum. No DOCX, o número da página é aproximado, porque o formato não o guarda.

## Assistente

Cada pergunta é comparada com os documentos vigentes e indexados da equipe. Os parágrafos mais próximos vão numerados ao Gemini, que responde só com eles e diz quais usou. A API confere cada citação: a que aponta para um parágrafo que não foi enviado é apagada, e uma resposta sem nenhuma citação válida vira "Não encontrei essa informação nos documentos vigentes da equipe.". Sem nenhum parágrafo próximo, o Gemini nem é chamado.

A pergunta também é enviada ao Gemini: vale para ela o mesmo cuidado dos documentos.

A mesma pergunta, na mesma equipe, reaproveita a resposta anterior enquanto as fontes dela valerem e nenhum documento novo tiver entrado. Para comparar modelos, desligue com `Assistente__ReaproveitarRespostas=false`.

| O que falhou | O que acontece |
| --- | --- |
| Recusa passageira do Gemini, ou resposta fora do formato | Uma nova tentativa: em 2 segundos se o serviço está sobrecarregado (503), ou no tempo pedido se for de até 3 segundos. Depois, 503 |
| Cota esgotada, chave ou modelo errado | 503. Chave e modelo geram também log crítico |
| Mais de 30 segundos no total | 504 |
| Mais de 10 perguntas da mesma pessoa em um minuto | 429 |

Nenhuma dessas falhas grava a consulta. Para calibrar `Assistente__LimiteDeDistancia`, o log traz, a cada busca, quantos blocos vieram, a menor e a maior distância e o tempo, sem nenhum texto.

## Decisões, ações e painéis

Quem participa da equipe propõe decisões, com trechos dos documentos como evidência. Um Diretor da equipe aprova ou rejeita, e a rejeição exige o motivo. Quem propôs não avalia, nem sendo o único Diretor. Cada decisão é avaliada uma vez: se dois Diretores avaliarem ao mesmo tempo, o segundo recebe 409.

O Diretor cria as ações, avulsas ou ligadas a uma decisão aprovada, para alguém ativo da equipe. O Colaborador muda o status só das próprias. O prazo é um dia, sem hora: a ação atrasa quando ele termina no fuso de `Fuso`.

| Painel | O que mostra |
| --- | --- |
| Da equipe, para o Diretor | Decisões esperando avaliação, ações atrasadas e em andamento e documentos com erro |
| Da empresa, para o Admin | Totais da empresa, o que entrou no mês e documentos com erro |

Documento revogado ou substituído não aparece entre os que têm erro.

## Relatórios

O Diretor gera o relatório do que a equipe fez entre dois dias, e a resposta chega quando ele está pronto. O Admin pode ler os relatórios, mas não gerar. O período segue o fuso de `Fuso` e não termina no futuro. O relatório conta o que foi **criado** no período, pela situação de cada item na hora da geração, e não muda depois.

Todos os números vêm do banco. O Gemini recebe as decisões, os trechos que as sustentam, as ações e os documentos do período, só os itens mais recentes quando são muitos, e escreve o texto. A API abre cada parte com os totais e confere o resto linha a linha:

- um número que não está nos registros enviados tira a linha do relatório. Uma frase que conta decisões, ações ou documentos também, a não ser que repita um dos totais, na mesma situação e sem dizer mais nada;
- uma citação que não aponta para um trecho enviado é apagada.

A conferência é de números. Ela não garante que a frase em volta deles esteja certa. Os registros são enviados ao Gemini: vale para eles o mesmo cuidado dos documentos. Em um período sem nada, ele nem é chamado.

As falhas são as mesmas do assistente, com prazo de 90 segundos e 3 relatórios por pessoa em um minuto. Se nenhuma linha passar na conferência, há uma nova tentativa e, depois, 503. Falha ou cancelamento não grava nada.

## Banco de dados

A API usa um papel sem permissão para criar ou alterar tabelas, `gestia_app`. O script, as migrations e o seed usam outro, o dono das tabelas, que é sempre o mesmo nos três passos. Ele vai em `ConnectionStrings__Migracoes`.

**1. Papéis e permissões.** Uma vez por banco, antes da primeira migration:

```sh
psql "host=... dbname=... user=..." -v ON_ERROR_STOP=1 -f infra/papeis.sql
```

O script precisa vir antes das migrations: rodá-lo depois não dá acesso às tabelas que já existem. Se isso acontecer, recrie o banco ou dê a `gestia_app` as permissões à mão: `SELECT`, `INSERT`, `UPDATE` e `DELETE` em cada tabela, menos em `LogAuditoria`, que recebe só `SELECT` e `INSERT`, e em `__EFMigrationsHistory`, que não recebe nenhuma.

No Supabase, o conteúdo do arquivo também pode ser colado no SQL Editor. Depois, defina a senha do papel da API, sem salvar a consulta, e use-a em `ConnectionStrings__Default`:

```sql
ALTER ROLE gestia_app PASSWORD '...';
```

**2. Migrations.** A API não as aplica ao subir. Confira o destino antes:

```sh
dotnet tool restore
dotnet ef dbcontext info --project src/Plataforma.Infrastructure
dotnet ef database update --project src/Plataforma.Infrastructure
```

Para criar uma migration depois de mudar o modelo:

```sh
dotnet ef migrations add NomeDoEfeito --project src/Plataforma.Infrastructure --output-dir Banco/Migrations
```

**3. Dados de demonstração**, opcionais. Empresas, equipes, documentos e pessoas fictícias, todas com a senha de `Seed__Senha`, algumas perguntas já respondidas pelo assistente, decisões, ações e relatórios. O seed envia ao Storage um arquivo simples por documento. O "Manual de Assinatura Digital" fica na fila, e a API o indexa quando rodar:

```sh
dotnet run --project src/Plataforma.Api -- seed
```

O comando grava só o que falta, então pode rodar de novo. As datas são relativas ao dia em que cada linha é gravada. Para que todas combinem, rode o seed em um banco vazio. Ele se recusa a rodar em banco que tenha outras empresas.

O destino é o banco de `ConnectionStrings__Migracoes`. Se ele não estiver nesta máquina, o comando não grava nada, mostra o destino e pede que você o repita:

```sh
dotnet run --project src/Plataforma.Api -- seed --destino host/banco
```

Os arquivos vão para o Storage das variáveis `Supabase__`. Sem elas, ou com o banco nesta máquina e o Storage fora dela, o comando avisa, grava só o banco e segue. Rodar de novo com o Storage certo envia os que faltaram, menos o do "Manual de Assinatura Digital", se a API já tiver tentado indexá-lo.

O seed não usa o Gemini. Os vetores da busca vêm de `src/Plataforma.Infrastructure/Seed/vetores.json`, que vai junto com o código. Sem esse arquivo, ou com vetores de outro modelo, o seed avisa e grava o resto: o histórico e as sugestões aparecem, mas uma pergunta nova não acha esses documentos. Se o modelo ou os textos da demonstração mudarem, gere o arquivo de novo, com a chave e o modelo das variáveis `Gemini__` e cerca de dez pedidos, e rode o seed em um banco vazio, porque ele não troca os vetores já gravados:

```sh
dotnet run --project src/Plataforma.Api -- seed --gerar-vetores ../Plataforma.Infrastructure/Seed/vetores.json
dotnet run --project src/Plataforma.Api -- seed
```

O caminho conta a partir de `src/Plataforma.Api`, que é onde o `dotnet run` executa a API.

O seed também se recusa a rodar com `ASPNETCORE_ENVIRONMENT=Production`. O `dotnet run` acima não chega a esse caso, porque o perfil de execução do projeto sempre define `Development`. Para usar o ambiente definido no terminal, acrescente `--no-launch-profile` antes de `--`.

## Como testar

```sh
dotnet test
```

Os testes de integração usam um PostgreSQL de verdade, indicado em `ConnectionStrings__Testes` no ambiente ou no `.env`. A conta precisa criar bancos e papéis. Cada execução cria bancos com nome aleatório e os apaga no fim; o papel `gestia_app` fica no servidor. Uma execução encerrada à força pode deixar bancos `gestia_teste_*`, que podem ser apagados. Com Docker:

```sh
docker run --rm -d -p 127.0.0.1:5432:5432 -e POSTGRES_PASSWORD=descartavel pgvector/pgvector:0.8.6-pg17
```

```
ConnectionStrings__Testes='Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres;Password=descartavel'
```

## Configuração

As variáveis estão descritas em [.env.example](.env.example). Em desenvolvimento, a API lê o arquivo `.env` da raiz, que não vai para o git. Uma variável definida no ambiente vale mais que a do arquivo. Em produção, o `.env` não é lido.

Um valor inválido impede a API de subir, e a mensagem diz qual variável corrigir. São obrigatórias `ConnectionStrings__Default`, `Jwt__Chave`, `Front__Url`, `Supabase__Url`, `Supabase__ServiceKey`, `Supabase__Bucket`, `Gemini__ApiKey`, `Gemini__ModeloChat` e `Gemini__ModeloEmbedding`; em produção, também `Proxy__Segredo`.

Uma chave ou um modelo do Gemini que não existe não impede a subida: a API confere os dois modelos em segundo plano e registra uma linha crítica no log.

## Publicação

O `Dockerfile` da raiz gera a imagem de produção, que escuta na porta da variável `PORT` ou, sem ela, na 8080. O CI constrói a imagem, sobe a API com 512 MB e confere o `/health`.

A API fica no Railway, e o site, na Vercel, que repassa `/api` para ela.

1. Rode `infra/papeis.sql` e as migrations antes: a API não as aplica ao subir.
2. No Railway, crie o serviço a partir do repositório e defina as variáveis obrigatórias. `Front__Url` é o endereço do site. `ConnectionStrings__Migracoes`, `ConnectionStrings__Testes` e `Seed__Senha` não vão para lá.
3. Gere um domínio para o serviço, com `/health` como verificação de saúde. Dê 30 segundos de espera entre o aviso de parada e o encerramento (draining), para a API devolver à fila o documento que estiver lendo. Não abra TCP Proxy: o limite de pedidos por IP confia em cabeçalhos que só a borda HTTP define.
4. Na Vercel, o site envia o valor de `Proxy__Segredo` no cabeçalho `X-Gestia-Origem`. O valor é o mesmo nos dois lugares e fica só nas variáveis de ambiente.

## Estrutura

| Pasta | Conteúdo |
| --- | --- |
| `src/Plataforma.Domain` | Entidades e regras de negócio |
| `src/Plataforma.Application` | Casos de uso |
| `src/Plataforma.Infrastructure` | Banco, migrations, seed e serviços externos |
| `src/Plataforma.Api` | Endpoints, erros e configuração |
| `tests/Plataforma.Tests` | Testes de unidade e de integração |
| `infra` | Script que prepara um banco novo |
