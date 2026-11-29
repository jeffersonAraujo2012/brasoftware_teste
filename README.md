# Gestão de usuários

Prova de conceito para cadastrar, consultar, listar, atualizar e excluir usuários. A API em .NET 10 fica em `backend/` e persiste os dados em PostgreSQL. A interface em Next.js fica em `frontend/`. O [contrato da API](docs/especificacao-api.md) descreve os campos, a validação e as respostas HTTP.

## Estrutura da solução

A solução .NET está em `backend/UserManagement.slnx`.

- `backend/src/Domain` contém a entidade `User` (`Entities/`), o enum `UserStatus` (`Enums/`), os objetos de valor `Cpf` e `Email` (`ValueObjects/`) e a `DomainException` (`Exceptions/`).
- `backend/src/Application` contém os behaviors do MediatR (`Behaviors/`), as exceções da aplicação (`Exceptions/`) e os casos de uso em `Users/`. Cada command fica em `Users/Commands/<Caso>/` e cada query em `Users/Queries/<Caso>/`, com request, handler e validator em arquivos separados. Os DTOs ficam em `Users/DTOs/`, e as interfaces de persistência e leitura de usuários, em `Users/Interfaces/`.
- `backend/src/Api` contém os controllers, os contratos HTTP (`Requests/` e `Responses/`), o tratamento de erros, o conversor JSON do status e o OpenAPI.
- `backend/src/Infra` contém o DbContext, o repositório, o serviço de leitura e as migrations.
- `backend/tests` contém os testes de aplicação e os testes HTTP com PostgreSQL.
- `frontend` contém a interface em Next.js e Tailwind CSS, com as rotas em `src/app` e a feature de usuários em `src/features/users`. O [README da interface](frontend/README.md) explica a estrutura e os comandos.

## Configurar o ambiente

Os comandos abaixo usam Bash e partem da raiz do repositório. Se o arquivo `.env` estiver ausente na raiz, copie `.env.example` para `.env` e preencha `POSTGRES_PASSWORD` com uma senha local. Para gerar uma senha hexadecimal, use `openssl rand -hex 24`. O `.env` não é versionado. Se alguma porta padrão estiver ocupada, ajuste `POSTGRES_PORT`, `API_PORT` ou `FRONTEND_PORT` no `.env`.

## Executar com Docker

Só o Docker com Docker Compose é necessário. O `compose.yaml` da raiz sobe a aplicação inteira:

```bash
docker compose up --build -d
```

| Serviço | Função | Endereço |
|---|---|---|
| `postgres` | Banco de dados, com os dados no volume `postgres_data` | `127.0.0.1:5432` |
| `migrations` | Aplica as migrations pendentes com um bundle do EF Core e termina. A API só sobe depois que ele conclui com sucesso. | — |
| `api` | A API .NET | `http://127.0.0.1:5080` (Scalar em `/scalar`) |
| `frontend` | A interface Next.js | `http://127.0.0.1:3000` |

A interface chama a API pela rede interna do Compose (`http://api:8080`), sempre do lado do servidor. As imagens rodam com usuários sem privilégios e não incluem o `.env` nem o `appsettings.Development.json`. A API usa o ambiente `Development` para servir o Scalar. Para escondê-lo, defina `API_ENVIRONMENT=Production` no `.env`.

Para acompanhar os logs, use `docker compose logs -f api frontend`. Para parar, use `docker compose down`. O volume com os dados é mantido; para apagá-lo também, use `docker compose down -v`.

## Executar localmente, sem Docker para a API

Instale o SDK .NET 10 e o Docker com Docker Compose. Suba só o banco pelo Compose e rode a API com o `dotnet`:

```bash
docker compose up -d --wait postgres

set -a
. ./.env
set +a
cd backend
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=${POSTGRES_PORT:-5432};Database=$POSTGRES_DB;Username=$POSTGRES_USER;Password=$POSTGRES_PASSWORD"

dotnet tool restore
dotnet restore UserManagement.slnx
dotnet ef database update --project src/Infra --startup-project src/Api
dotnet run --project src/Api --no-launch-profile --urls http://127.0.0.1:5080
```

O ambiente `Development` carrega `backend/src/Api/appsettings.Development.json` e serve o OpenAPI em `http://127.0.0.1:5080/openapi/v1.json` e a interface do Scalar, para explorar e testar as rotas, em `http://127.0.0.1:5080/scalar`. Os dois só existem nesse ambiente. Ao rodar pela IDE com os perfis do `launchSettings.json`, o navegador abre o Scalar em `http://localhost:5015/scalar`. Os appsettings versionados contêm apenas configurações compartilhadas. Mantenha a conexão em variável de ambiente ou em User Secrets. Se a interface rodar em outra origem, configure a origem exata em `Cors:AllowedOrigins`.

## Experimentar o contrato

Faça um cadastro com dados fictícios e use a URL do cabeçalho `Location` para consultar o usuário.

```bash
curl -i -X POST http://127.0.0.1:5080/api/users \
  -H 'Content-Type: application/json' \
  -d '{"fullName":"Sample Person","email":"person@example.test","cpf":"123.456.789-09"}'
```

Para listar de forma paginada, escolha o tamanho da página, o campo e a direção. A consulta desempata sempre por ID crescente.

```bash
curl 'http://127.0.0.1:5080/api/users?page=1&pageSize=10&sortBy=fullName&sortDirection=asc'
```

Na interface da avaliação, demonstre cadastro, listagem, consulta, atualização e exclusão. Para verificar a persistência, reinicie o serviço com `docker compose restart postgres`, espere a prontidão com `docker compose up -d --wait postgres` e consulte o mesmo ID.

## Compilar e testar

Execute a partir de `backend/`.

```bash
dotnet build UserManagement.slnx
dotnet test UserManagement.slnx
```

O xUnit executa os testes de domínio e aplicação. Os testes de integração usam Testcontainers para iniciar um PostgreSQL descartável e aplicar as migrations em um banco isolado por teste. Mantenha o Docker ativo ao executar a suíte completa.
