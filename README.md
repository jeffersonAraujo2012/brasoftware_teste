# Gestão de usuários

Prova de conceito para cadastrar, consultar, listar, atualizar e excluir usuários. A API em .NET 10 fica em `backend/` e persiste os dados em PostgreSQL. A interface em Next.js fica em `frontend/`. O [contrato da API](docs/especificacao-api.md) descreve os campos, a validação e as respostas HTTP.

## Estrutura da solução

A solução .NET está em `backend/UserManagement.slnx`.

- `backend/src/Domain` contém:
  - a entidade `User` (`Entities/`);
  - os enums `UserStatus` e `UserProfile` (`Enums/`);
  - os objetos de valor `Cpf` e `Email` (`ValueObjects/`);
  - a `DomainException` (`Exceptions/`).
- `backend/src/Application` contém:
  - os behaviors do MediatR (`Behaviors/`) e as exceções da aplicação (`Exceptions/`);
  - os casos de uso em `Users/`: cada command fica em `Users/Commands/<Caso>/` e cada query em `Users/Queries/<Caso>/`, com request, handler e validator em arquivos separados;
  - os DTOs em `Users/DTOs/`;
  - as interfaces de persistência, de leitura e do provedor de identidade (`IIdentityProvider`) em `Users/Interfaces/`.
- `backend/src/Api` contém:
  - os controllers e os contratos HTTP (`Requests/` e `Responses/`);
  - o tratamento de erros e os conversores JSON do status e do perfil;
  - o OpenAPI;
  - a segurança (`Security/`): validação do JWT do Keycloak, políticas por perfil e criação do master inicial.
- `backend/src/Infra` contém o DbContext, o repositório, o serviço de leitura, as migrations e o adaptador da Admin API do Keycloak (`Identity/`).
- `backend/tests` contém os testes de aplicação e os testes HTTP com PostgreSQL.
- `keycloak` contém o realm (`realm/`), importado na primeira subida, e o tema da página de login (`themes/`).
- `frontend` contém a interface em Next.js e Tailwind CSS, com as rotas em `src/app` e as features de login (`src/features/auth`) e de usuários (`src/features/users`). O [README da interface](frontend/README.md) explica a estrutura, o login e os comandos.

## Configurar o ambiente

Os comandos abaixo usam Bash e partem da raiz do repositório. O `.env` não é versionado. Se o arquivo estiver ausente na raiz, copie `.env.example` para `.env` e preencha:

| Variável | O que é |
|---|---|
| `POSTGRES_PASSWORD` | Senha local do banco |
| `KEYCLOAK_ADMIN_PASSWORD` | Senha do console de administração do Keycloak, `http://localhost:8180/admin`, com o usuário `admin`. Esse usuário não entra na aplicação. |
| `KEYCLOAK_WEB_CLIENT_SECRET` e `KEYCLOAK_API_CLIENT_SECRET` | Segredos dos dois clients do realm: o login da interface e a conta de serviço da API |
| `MASTER_EMAIL`, `MASTER_CPF` e `MASTER_PASSWORD` | O primeiro usuário da aplicação, com perfil master, criado na primeira subida. A senha é temporária: o Keycloak pede uma nova no primeiro login. |

Para gerar senhas e segredos aleatórios, use `openssl rand -hex 24`. O `MASTER_CPF` precisa ser um CPF válido.

Se alguma porta padrão estiver ocupada, ajuste `POSTGRES_PORT`, `KEYCLOAK_PORT`, `API_PORT` ou `FRONTEND_PORT` no `.env`.

## Executar com Docker

Só o Docker com Docker Compose é necessário. O `compose.yaml` da raiz sobe a aplicação inteira:

```bash
docker compose up --build -d
```

| Serviço | Função | Endereço |
|---|---|---|
| `postgres` | Banco de dados, com os dados no volume `postgres_data` | `127.0.0.1:5432` |
| `keycloak` | Login, sessões e os perfis como papéis do realm. Os dados ficam no volume `keycloak_data`. | `http://localhost:8180` (console em `/admin`) |
| `migrations` | Aplica as migrations pendentes com um bundle do EF Core e termina. A API só sobe depois que ele conclui com sucesso. | — |
| `api` | A API .NET | `http://127.0.0.1:5080` (Scalar em `/scalar`) |
| `frontend` | A interface Next.js | `http://localhost:3000` |

A interface chama a API pela rede interna do Compose (`http://api:8080`), sempre do lado do servidor. As imagens rodam com usuários sem privilégios e não incluem o `.env` nem o `appsettings.Development.json`. A API usa o ambiente `Development` para servir o Scalar. Para escondê-lo, defina `API_ENVIRONMENT=Production` no `.env`.

### Entrar na aplicação

Abra `http://localhost:3000`, com `localhost` e não `127.0.0.1`, porque o Keycloak só devolve o navegador para o endereço registrado.

1. Clique em **Entrar** e use `MASTER_EMAIL` e `MASTER_PASSWORD`.
2. No primeiro acesso, o Keycloak pede uma senha nova.
3. Com o master, cadastre os outros usuários. Cada cadastro cria também a conta de login, com uma senha temporária.

| Perfil | Na tela de usuários |
|---|---|
| Master | Consulta, cadastra, edita e exclui qualquer usuário, menos a própria conta |
| Gerente | Consulta, cadastra e edita, menos masters; não exclui |
| Comprador e vendedor | Só consultam |

**Sincronização com o Keycloak:**

- inativar um usuário bloqueia o login dele e encerra as sessões abertas;
- excluir um usuário apaga a conta de login.

Os usuários da seed (`docker compose run --rm seed`) também ganham conta e entram com a senha de `SEED_PASSWORD`. Veja [Massa de dados para os filtros](#massa-de-dados-para-os-filtros).

Para acompanhar os logs, use `docker compose logs -f api frontend`. Para parar, use `docker compose down`. O volume com os dados é mantido; para apagá-lo também, use `docker compose down -v`.

## Executar localmente, sem Docker para a API

Instale o SDK .NET 10 e o Docker com Docker Compose. Suba o banco e o Keycloak pelo Compose e rode a API com o `dotnet`:

```bash
docker compose up -d --wait postgres keycloak

set -a
. ./.env
set +a
cd backend
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=${POSTGRES_PORT:-5432};Database=$POSTGRES_DB;Username=$POSTGRES_USER;Password=$POSTGRES_PASSWORD"
export Keycloak__AdminClientSecret="$KEYCLOAK_API_CLIENT_SECRET"
export Bootstrap__Master__Email="$MASTER_EMAIL" Bootstrap__Master__Cpf="$MASTER_CPF" Bootstrap__Master__Password="$MASTER_PASSWORD"

dotnet tool restore
dotnet restore UserManagement.slnx
dotnet ef database update --project src/Infra --startup-project src/Api
dotnet run --project src/Api --no-launch-profile --urls http://127.0.0.1:5080
```

O ambiente `Development` carrega `backend/src/Api/appsettings.Development.json` e serve o OpenAPI em `http://127.0.0.1:5080/openapi/v1.json` e a interface do Scalar, para explorar e testar as rotas, em `http://127.0.0.1:5080/scalar`. Os dois só existem nesse ambiente. Ao rodar pela IDE com os perfis do `launchSettings.json`, o navegador abre o Scalar em `http://localhost:5015/scalar`. Os appsettings versionados contêm apenas configurações compartilhadas. Mantenha a conexão e os segredos em variáveis de ambiente ou em User Secrets. Se a interface rodar em outra origem, configure a origem exata em `Cors:AllowedOrigins`.

**Configurações do Keycloak na API:**

- **No código:** os endereços, o realm e o público ficam em `KeycloakSettings`, com `http://localhost:8180` e `user-management` como padrão.
- **De fora:** só `Keycloak:AdminClientSecret` precisa vir de fora. Para rodar pela IDE, grave o segredo nos User Secrets:

```bash
dotnet user-secrets set "Keycloak:AdminClientSecret" "$(grep '^KEYCLOAK_API_CLIENT_SECRET=' .env | cut -d= -f2-)" --project backend/src/Api
```

**Validação dos tokens:** a API confere cada token localmente:

- a assinatura RS256, com as chaves públicas do realm (JWKS) baixadas uma vez e guardadas em cache;
- o emissor, o público e a validade.

Ela não consulta o Keycloak a cada requisição. O access token vale 5 minutos.

## Experimentar o contrato

Todas as rotas exigem um access token do Keycloak no cabeçalho `Authorization: Bearer <token>`:

- sem token, ou com um token inválido ou vencido, a resposta é `401`;
- com um perfil que não permite a operação, é `403`.

A interface obtém e guarda o token no servidor, sem expô-lo ao navegador. Por isso, o caminho mais simples para experimentar é a própria interface. Os testes de integração geram tokens assinados com uma chave de teste e cobrem cada rota.

Com um token de master ou gerente em `$TOKEN`, faça um cadastro com dados fictícios e use a URL do cabeçalho `Location` para consultar o usuário:

```bash
curl -i -X POST http://127.0.0.1:5080/api/users \
  -H "Authorization: Bearer $TOKEN" \
  -H 'Content-Type: application/json' \
  -d '{"fullName":"Sample Person","email":"person@example.test","cpf":"123.456.789-09","profile":"seller","temporaryPassword":"Temp#2026"}'
```

Para listar de forma paginada, escolha o tamanho da página, o campo e a direção. A consulta desempata sempre por ID crescente.

```bash
curl -H "Authorization: Bearer $TOKEN" 'http://127.0.0.1:5080/api/users?page=1&pageSize=10&sortBy=fullName&sortDirection=asc'
```

A listagem aceita os filtros `name` (parte do nome), `email` (parte do e-mail, como um domínio), `status` (`active` ou `inactive`), `createdFrom` e `createdTo` (`yyyy-MM-dd`). Para buscar em linguagem natural, envie a pergunta em `aiText`: com uma chave da OpenAI configurada, a IA transforma a pergunta nesses filtros, que substituem os enviados na query string. Sem a chave, ou com falha da OpenAI, a busca com `aiText` responde `503` (busca por IA inoperante), e os outros filtros continuam funcionando. A resposta traz o filtro aplicado em `filter`. A IA recebe só a pergunta e a data de hoje, nunca dados de usuários. A configuração está em [`docs/configurar-openai.html`](docs/configurar-openai.html).

```bash
curl -H "Authorization: Bearer $TOKEN" 'http://127.0.0.1:5080/api/users?aiText=usu%C3%A1rios%20inativos%20cadastrados%20em%20outubro'
```

Na interface da avaliação, demonstre cadastro, listagem, consulta, atualização e exclusão. Para verificar a persistência, reinicie o serviço com `docker compose restart postgres`, espere a prontidão com `docker compose up -d --wait postgres` e consulte o mesmo ID.

### Massa de dados para os filtros

O script `backend/scripts/seed-users.sql` cadastra 10.000 usuários fictícios no banco local para testar os filtros e a busca com IA. Os dados são sempre os mesmos a cada execução:

- nomes com acento;
- CPFs válidos;
- e-mails em quatro domínios terminados em `.seed.test`, alguns com `_`;
- cerca de 25% de usuários inativos;
- perfis distribuídos em 80% vendedor, 15% comprador e 5% gerente, sem nenhum master;
- datas de cadastro de junho de 2025 a novembro de 2026.

Um em cada cinco usuários foi cadastrado entre 21:00 e 00:59 de Brasília. Nessa faixa, o dia em Brasília é diferente do dia em UTC, o que permite conferir os filtros de data. Rodar o script de novo substitui só os usuários da seed.

A seed não roda com o `docker compose up`: ela fica no profile `seed` do `compose.yaml` e só roda quando pedida. O comando:

1. sobe o banco e o Keycloak, se for preciso, e espera as migrations;
2. cadastra os usuários no banco;
3. cria uma conta no Keycloak para cada um, com a senha de `SEED_PASSWORD`, que não é temporária;
4. liga cada usuário à sua conta e encerra.

Defina `SEED_PASSWORD` no `.env` antes de rodar. Com isso, qualquer usuário ativo da seed entra na interface com o próprio e-mail e essa senha, já com o seu perfil. Os inativos recebem "Esta conta está inativa". Para achar um gerente, consulte no banco `SELECT email FROM users WHERE profile = 'manager' AND status = 'active' LIMIT 5`.

```bash
docker compose run --rm seed
TOKEN=<access token> bash backend/scripts/verify-seed-filters.sh   # compara os totais da API com contagens feitas direto no banco
```

A etapa do Keycloak leva cerca de dois minutos. Criar 10.000 contas uma a uma levaria dezenas de minutos, porque o Keycloak calcula o hash de cada senha. Por isso, a seed calcula o hash uma vez e importa as contas em lotes pelo *partial import* do realm. Esse recurso exige o administrador do console (`KEYCLOAK_ADMIN_USERNAME` e `KEYCLOAK_ADMIN_PASSWORD`), e não a conta de serviço da API. Todas as contas da seed compartilham o mesmo hash e o mesmo sal, o que só é aceitável em dados de teste. O ID de cada conta é derivado do e-mail, então rodar a seed de novo sobrescreve as mesmas contas em vez de duplicá-las.

Para remover a massa: `docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "DELETE FROM users WHERE email LIKE '"'"'%.seed.test'"'"'"'`. Esse comando apaga só as linhas do banco: as contas continuam no Keycloak e ainda entram, porque a API autoriza pelo perfil que vem no token. Para zerar os dois lados, use `docker compose down -v`, que apaga os volumes do banco e do Keycloak. Na próxima subida, o realm é importado de novo e a API recria o master.

## Compilar e testar

Execute a partir de `backend/`.

```bash
dotnet build UserManagement.slnx
dotnet test UserManagement.slnx
```

O xUnit executa os testes de domínio e aplicação. Os testes de integração usam Testcontainers para iniciar um PostgreSQL descartável e aplicar as migrations em um banco isolado por teste. Mantenha o Docker ativo ao executar a suíte completa.
