# Especificação da API de gestão de usuários

## Objetivo e escopo

A API da prova de conceito permite cadastrar, listar, consultar, atualizar e excluir usuários, com persistência em PostgreSQL. Cada usuário tem nome completo, e-mail, CPF, data de cadastro e status. A interface de avaliação deve consumir este contrato para executar as cinco operações. O desenho da interface fica em uma especificação própria. [Avaliação Técnica, seção 2, páginas 2 e 3](Avalia%C3%A7%C3%A3o%20T%C3%A9cnica%20-%20Apps%20%26%20IA%20%28Pleno%29.pdf#page=2).

## Estrutura da solução

A solução ficará em `backend/`, com C# e .NET 10 (`net10.0`) em todos os projetos. A API será hospedada pelo ASP.NET Core 10. A persistência usará EF Core 10 com `Npgsql.EntityFrameworkCore.PostgreSQL` 10.x. [Npgsql para EF Core 10](https://www.npgsql.org/efcore/release-notes/10.0.html).

Use inglês nos nomes de projetos, tipos, métodos, propriedades, comentários de código, rotas, contratos JSON, tabelas e migrations. O identificador `cpf` mantém a sigla oficial do documento brasileiro. A documentação do projeto usa português brasileiro.

```text
.gitignore
docs/
└── especificacao-api.md
backend/
├── UserManagement.slnx
├── compose.yaml
├── .env.example
├── .config/
│   └── dotnet-tools.json
├── src/
│   ├── Domain/
│   │   ├── Domain.csproj
│   │   ├── Entities/                 # User
│   │   ├── Enums/                    # UserStatus
│   │   ├── Exceptions/               # DomainException
│   │   └── ValueObjects/             # Cpf and Email
│   ├── Application/
│   │   ├── Application.csproj
│   │   ├── Behaviors/                # LoggingBehavior and ValidationBehavior
│   │   ├── Exceptions/               # UserNotFoundException and UserConflictException
│   │   └── Users/
│   │       ├── Commands/             # CreateUser, UpdateUser and DeleteUser
│   │       ├── Queries/              # GetUser and ListUsers
│   │       ├── DTOs/                 # UserDto and UserPageDto
│   │       └── Interfaces/           # IUserRepository and IUserReadService
│   ├── Api/
│   │   ├── Api.csproj
│   │   ├── Controllers/
│   │   ├── Requests/
│   │   ├── Responses/
│   │   ├── Errors/
│   │   ├── OpenApi/
│   │   ├── Serialization/
│   │   ├── Program.cs
│   │   ├── appsettings.json
│   │   └── appsettings.Development.json
│   └── Infra/
│       ├── Infra.csproj
│       └── Persistence/
│           ├── Configurations/
│           ├── Migrations/
│           ├── ReadServices/
│           ├── Repositories/
│           └── UserManagementDbContext.cs
└── tests/
    ├── Application.Tests/
    │   └── Application.Tests.csproj
    └── Api.IntegrationTests/
        └── Api.IntegrationTests.csproj
```

| Componente | Responsabilidade | Referências diretas entre projetos de produção |
| --- | --- | --- |
| `Domain` | Entidade `User`, enums `UserStatus` e `UserProfile`, objetos de valor `Cpf` e `Email` e invariantes de domínio. | Nenhuma |
| `Application` | Casos de uso separados em commands e queries, contratos de persistência e de leitura, DTOs, validação e logging do pipeline. | `Domain` |
| `Api` | Camada externa. Controllers, contratos HTTP, OpenAPI, mapeamento de erros e composição da injeção de dependências. | `Application` e `Infra` |
| `Infra` | Camada externa. Implementação do repositório e do serviço de leitura, configuração do PostgreSQL e do EF Core, mapeamentos e migrations. | `Application` e `Domain` |

`Api` e `Infra` estão na mesma camada externa. A referência da `Api` para a `Infra` serve à composição das dependências em `Program.cs`. Os controllers enviam requests a `ISender.Send`, repassando o token de cancelamento. Os handlers de commands gravam pelo `IUserRepository`. Os handlers de queries leem pelo `IUserReadService`, que devolve DTOs sem rastreamento do EF Core.

## Casos de uso e validação

Use MediatR 12.5.0 para despachar commands de escrita e queries de leitura. A `Application` registra os handlers do seu assembly e os behaviors genéricos `LoggingBehavior<TRequest, TResponse>` e `ValidationBehavior<TRequest, TResponse>`, nessa ordem, com `AddOpenBehavior`. O `LoggingBehavior` registra apenas o nome do request, a duração e o tipo da exceção, nunca o conteúdo. A `Api` chama esse registro na inicialização. [MediatR 12.5.0](https://github.com/LuckyPennySoftware/MediatR/blob/v12.5.0/README.md#registering-with-iservicecollection).

Registre os validadores do assembly da `Application` com `AddValidatorsFromAssembly`. O behavior implementa `IPipelineBehavior<TRequest, TResponse>`, chama `ValidateAsync` nos `IValidator<TRequest>` registrados e agrega os erros antes de chamar o handler. Se houver erros, encerra a execução e a `Api` responde com `400` e mensagens por campo. Aplique a validação aos comandos de criação e atualização e às operações que recebem ID. Um UUID vazio é inválido. [Injeção de dependências do FluentValidation](https://docs.fluentvalidation.net/en/latest/di.html) e [validação assíncrona](https://docs.fluentvalidation.net/en/latest/async.html).

Cada caso de uso fica em uma pasta própria, como `Users/Commands/CreateUser/`, com o command ou a query, o handler e o validator em arquivos separados. Os validators declaram as regras diretamente no construtor com `RuleFor` e interrompem cada cadeia na primeira falha (`RuleLevelCascadeMode = CascadeMode.Stop`). As regras de CPF e e-mail reutilizam `Cpf.IsValid` e `Email.IsValid` do domínio.

Valide também os parâmetros de `ListUsersQuery` com FluentValidation. A `Infra` mapeia cada campo de ordenação aceito para a coluna correspondente e aplica a ordenação e a paginação no PostgreSQL.

## Modelo de usuário

| Campo JSON | Persistência | Regra |
| --- | --- | --- |
| `id` | `uuid`, chave primária | Gerado pelo servidor na criação. |
| `fullName` | `varchar(150)` | Obrigatório. Remova espaços nas extremidades e rejeite valor vazio ou com mais de 150 caracteres. |
| `email` | `varchar(254)`, único | Obrigatório, com formato válido e até 254 caracteres após remover espaços nas extremidades. Normalize para minúsculas antes de persistir. |
| `cpf` | `varchar(11)`, único | Obrigatório. Aceite 11 dígitos ASCII ou a máscara `000.000.000-00`. Valide os dígitos verificadores, rejeite sequências repetidas e armazene como texto de 11 dígitos, preservando zeros à esquerda. |
| `createdAt` | `timestamptz` | Gerada pelo servidor na criação, em UTC. A resposta usa ISO 8601 e o valor é preservado em atualizações. |
| `status` | `varchar(8)` | Valores `active` ou `inactive`. O cadastro assume `active` quando o campo for omitido. A atualização exige o campo. |
| `profile` | `varchar(8)` | Obrigatório no cadastro e na atualização. Valores `master`, `manager` (gerente), `buyer` (comprador) ou `seller` (vendedor). Cada perfil é também um papel do realm no Keycloak. |
| `temporaryPassword` | Não é gravada na aplicação | Só no cadastro. De 8 a 128 caracteres e diferente do e-mail, como pede a política do realm. Vai direto para o Keycloak, que pede uma senha nova no primeiro login. Nunca aparece nas respostas. |
| — | `identity_id uuid`, único, opcional | Id da conta de login no Keycloak. Não aparece no contrato. Fica vazio para usuários criados antes do login existir, como os da seed, que não entram na aplicação. |

A migration inicial cria a tabela `users`, com as colunas `id`, `full_name`, `email`, `cpf`, `created_at` e `status`, restrição para os dois valores de status e índices únicos `ux_users_email` e `ux_users_cpf`. A migration `AddUserProfileAndIdentity` acrescenta:

- `profile`, com uma restrição para os quatro valores;
- `identity_id`, com o índice único `ux_users_identity_id`.

Os usuários que já existiam passam a ter o perfil `seller`.

A `Infra` traduz violações dos índices de e-mail e CPF em conflitos da aplicação, inclusive em gravações simultâneas. A exclusão remove o registro. Alterar o status para `inactive` mantém o usuário disponível para consulta.

## Autenticação e autorização

Todas as rotas exigem um access token do Keycloak no cabeçalho `Authorization: Bearer <token>`. O token é um JWT assinado com RS256. A API confere localmente:

- a assinatura, com as chaves públicas do realm (JWKS) baixadas uma vez e guardadas em cache;
- o emissor, o público `user-management-api` e a validade.

Ela não consulta o Keycloak a cada requisição. O access token vale 5 minutos. Os perfis chegam na claim `roles`.

| Rota | Quem pode |
| --- | --- |
| `GET /api/users` e `GET /api/users/{id}` | Todos os perfis |
| `POST /api/users` e `PUT /api/users/{id}` | `master` e `manager`. Um `manager` não cria nem edita usuários `master` e não transforma ninguém em `master`. |
| `DELETE /api/users/{id}` | Só `master`, e nunca a própria conta |

**Sincronização com o Keycloak:** cada cadastro, edição e exclusão mantém a conta de login igual ao usuário:

| Operação | Efeito na conta |
| --- | --- |
| Cadastro | Cria a conta, com o e-mail como nome de usuário, a senha temporária e o papel do perfil |
| Edição | Atualiza a conta. Inativar o usuário ou trocar o perfil encerra as sessões abertas, então a mudança vale em até 5 minutos, o tempo de vida do access token. |
| Exclusão | Apaga a conta |

O Keycloak é chamado antes do banco:

- se ele estiver indisponível, nada muda e a resposta é `503`;
- se o banco recusar a operação depois, por exemplo por um CPF repetido, a mudança no Keycloak é desfeita.

**Master inicial:** na primeira subida sem nenhum master, a API cria um com os dados de `Bootstrap:Master` (`MASTER_*` no `.env`).

## Contrato HTTP

| Método e rota | Caso de uso | Resposta de sucesso |
| --- | --- | --- |
| `POST /api/users` | `CreateUserCommand` | `201 Created`, usuário criado e cabeçalho `Location` com a rota de consulta. |
| `GET /api/users` | `ListUsersQuery` | `200 OK`, objeto com o filtro aplicado, a origem do filtro, os usuários da página e os metadados de paginação. `422` quando o `aiText` não é uma busca de usuários. |
| `GET /api/users/{id}` | `GetUserQuery` | `200 OK`, usuário com o ID informado. |
| `PUT /api/users/{id}` | `UpdateUserCommand` | `200 OK`, usuário atualizado. Substitui todos os campos editáveis. |
| `DELETE /api/users/{id}` | `DeleteUserCommand` | `204 No Content`, sem corpo. |

Os corpos de `POST` e `PUT` são JSON. `POST` exige `fullName`, `email`, `cpf`, `profile` e `temporaryPassword`. `PUT` exige `fullName`, `email`, `cpf`, `status` e `profile`. O ID da atualização vem da rota. Os DTOs de entrada expõem apenas campos editáveis.

Exemplo de cadastro com dados fictícios:

```json
{
  "fullName": "Sample Person",
  "email": "person@example.test",
  "cpf": "123.456.789-09",
  "profile": "seller",
  "temporaryPassword": "Temp#2026"
}
```

Exemplo do corpo retornado na criação e na consulta individual:

```json
{
  "id": "c42c5805-cab8-4723-84e4-ee1ab50b36c9",
  "fullName": "Sample Person",
  "email": "person@example.test",
  "cpf": "12345678909",
  "createdAt": "2026-11-25T15:00:00Z",
  "status": "active",
  "profile": "seller"
}
```

### Filtros, paginação e ordenação da listagem

Todos os parâmetros de `GET /api/users` são opcionais.

| Parâmetro | Valores aceitos | Padrão |
| --- | --- | --- |
| `page` | Inteiro a partir de `1`. | `1` |
| `pageSize` | Inteiro entre `1` e `100`. | `20` |
| `sortBy` | `fullName`, `email`, `cpf`, `createdAt` ou `status`. | `createdAt` |
| `sortDirection` | `asc` ou `desc`. | `desc` |
| `name` | Parte do nome, sem diferenciar maiúsculas, com até 100 caracteres. `%` e `_` são caracteres comuns. | sem filtro |
| `email` | Parte do e-mail, como um domínio, sem diferenciar maiúsculas, com até 100 caracteres. `%` e `_` são caracteres comuns. | sem filtro |
| `status` | `active` ou `inactive`. | sem filtro |
| `createdFrom` | Primeiro dia de cadastro, no formato `yyyy-MM-dd`, no horário de Brasília. | sem filtro |
| `createdTo` | Último dia de cadastro, incluído, no formato `yyyy-MM-dd`, no horário de Brasília. Não pode ser anterior a `createdFrom`. | sem filtro |
| `aiText` | Pergunta em linguagem natural, com até 200 caracteres, como `usuários inativos cadastrados em outubro`. | sem busca por IA |

Os filtros se combinam com E. As datas são dias inteiros no horário de Brasília: `createdFrom=2026-11-01` começa às 00:00 de Brasília (03:00 UTC). A API converte esses limites para UTC, o fuso em que `createdAt` é gravado. O fuso fica na configuração `TimeZone`, com padrão `America/Sao_Paulo`, e também define o "hoje" enviado à IA. Quando `aiText` vem preenchido, a IA transforma a pergunta em `name`, `email`, `status`, `createdFrom` e `createdTo`, e esse filtro **substitui** os enviados na query string. A paginação e a ordenação continuam valendo. A IA recebe só a pergunta e a data de hoje, e o filtro que ela devolve passa pelas mesmas validações dos filtros explícitos. Sem a chave da OpenAI, ou com falha ou demora dela, a busca com `aiText` retorna `503`. A configuração está em `docs/configurar-openai.html`.

A resposta traz o filtro aplicado em `filter`, com campos `null` quando não usados. Uma pergunta que não é busca de usuários, como um pedido de exclusão, retorna `422` com o motivo na extensão `reason`. Um filtro da IA reprovado na validação retorna `422` com `reason` nulo.

Ordene primeiro pelo campo e pela direção solicitados e depois sempre por `id ASC`, inclusive quando a direção principal for `desc`. Só então selecione a página. Para CPF, use o valor normalizado de 11 dígitos. Para status, use a ordem alfabética dos valores `active` e `inactive`. A ordenação determina a posição de cada registro enquanto os dados permanecem os mesmos.

`totalItems` informa o total de usuários. `totalPages` arredonda para cima a divisão de `totalItems` por `pageSize` e vale `0` quando a coleção está vazia. Uma página além da última retorna `200 OK` com `items: []` e os metadados, incluindo o número de página solicitado.

Exemplo de resposta para `GET /api/users?page=2&pageSize=1&sortBy=fullName&sortDirection=asc`.

```json
{
  "filter": {
    "name": null,
    "email": null,
    "status": null,
    "createdFrom": null,
    "createdTo": null
  },
  "items": [
    {
      "id": "c42c5805-cab8-4723-84e4-ee1ab50b36c9",
      "fullName": "Sample Person",
      "email": "person@example.test",
      "cpf": "12345678909",
      "createdAt": "2026-11-25T15:00:00Z",
      "status": "active"
    }
  ],
  "page": 2,
  "pageSize": 1,
  "totalItems": 2,
  "totalPages": 2
}
```

### Erros

As falhas retornam `application/problem+json` com `status`, `title` e `traceId`. Use `ValidationProblemDetails` com `errors` por campo nas falhas de entrada. Nas chaves de `errors`, use os nomes do contrato JSON ou dos parâmetros da query string, `id` para a rota e `body` quando não for possível identificar um campo do corpo.

| Código | Quando retornar |
| --- | --- |
| `400 Bad Request` | JSON malformado, ID inválido ou campos e parâmetros reprovados pela validação. |
| `401 Unauthorized` | Sem token, ou com token inválido, vencido, de outro emissor ou para outro público. O cabeçalho `WWW-Authenticate` indica `Bearer`. |
| `403 Forbidden` | O perfil do token não permite a operação, como um vendedor cadastrando, um gerente editando um master ou um master excluindo a própria conta. O `title` explica o motivo. |
| `404 Not Found` | ID válido sem registro em consulta individual, atualização ou exclusão. |
| `409 Conflict` | E-mail ou CPF já cadastrado em outro registro, ou e-mail que já tem uma conta no Keycloak. A extensão `field` contém `email` ou `cpf`. |
| `422 Unprocessable Entity` | `aiText` que não vira um filtro de usuários. A extensão `reason` traz o motivo escrito pela IA, ou `null`. |
| `503 Service Unavailable` | Busca com `aiText` quando a IA está inoperante: sem chave, erro ou demora da OpenAI. Os demais filtros continuam disponíveis. Também em cadastro, edição e exclusão quando o Keycloak está indisponível; nesse caso, nada é alterado. |
| `500 Internal Server Error` | Falha inesperada. Retorne mensagem genérica e registre a ocorrência com o identificador de rastreamento. |

Disponibilize OpenAPI no ambiente `Development`. Configure as origens permitidas em `Cors:AllowedOrigins` quando a interface rodar em outra origem. Use dados fictícios na demonstração e evite registrar corpos, CPF e e-mail nos logs.

## Banco local e configuração

O arquivo `compose.yaml` inicia PostgreSQL com a imagem oficial `postgres:17-bookworm`, volume nomeado e verificação de prontidão. O banco é publicado em `127.0.0.1:5432` por padrão. Ajuste `POSTGRES_PORT` no `.env` se a porta estiver em uso. Em uma nova cópia do repositório, copie `.env.example` para `.env` e preencha `POSTGRES_PASSWORD` com uma senha local, por exemplo, gerada por `openssl rand -hex 24`. Execute no diretório `backend/`. [Imagem oficial do PostgreSQL](https://hub.docker.com/_/postgres) e [variáveis no Docker Compose](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/).

```bash
docker compose up -d --wait postgres
docker compose ps
```

Versione `appsettings.json` e `appsettings.Development.json` com padrões de configuração sem credenciais. Use o arquivo de desenvolvimento para ajustar logs e origens locais permitidas. A API lê `ConnectionStrings:DefaultConnection`, definida pela variável de ambiente `ConnectionStrings__DefaultConnection` ou por User Secrets em desenvolvimento. Versione o manifesto local do `dotnet-ef` 10.x e as migrations da `Infra`. Referencie `Microsoft.EntityFrameworkCore.Design` no projeto de inicialização `Api` como dependência privada de desenvolvimento. [Configuração do ASP.NET Core](https://learn.microsoft.com/pt-br/aspnet/core/fundamentals/configuration/?view=aspnetcore-10.0) e [CLI do EF Core](https://learn.microsoft.com/pt-br/ef/core/cli/dotnet).

Com os projetos .NET implementados, use os comandos abaixo em `backend/` para restaurar a solução, aplicar as migrations e executar a API no ambiente de desenvolvimento. O exemplo usa a senha hexadecimal indicada acima.

```bash
set -a
. ./.env
set +a
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=${POSTGRES_PORT:-5432};Database=$POSTGRES_DB;Username=$POSTGRES_USER;Password=$POSTGRES_PASSWORD"

dotnet tool restore
dotnet restore UserManagement.slnx
dotnet ef database update --project src/Infra --startup-project src/Api
dotnet run --project src/Api --no-launch-profile --urls http://127.0.0.1:5080
```

Para gerar uma migration após alterar o modelo, mantenha `Infra` como projeto de destino e `Api` como projeto de inicialização.

```bash
dotnet ef migrations add AddUserStatusIndex --project src/Infra --startup-project src/Api --output-dir Persistence/Migrations
```

O `.gitignore` na raiz exclui saídas de compilação e teste, arquivos locais da IDE e credenciais de desenvolvimento em `.env`. O exemplo de configuração, o Compose, os appsettings compartilhados e as migrations devem ser versionados.

## Critérios de aceite

- A solução compila com `dotnet build UserManagement.slnx`. Os testes rodam com `dotnet test UserManagement.slnx`.
- Os testes da `Application` verificam campos obrigatórios, CPF inválido, status inválido e se o behavior impede que o handler seja executado quando há erros.
- Os testes de integração aplicam as migrations em PostgreSQL dedicado aos testes. Verificam o ciclo completo do CRUD, a consulta após exclusão, a data de cadastro preservada na atualização e os conflitos de e-mail e CPF normalizados. Inclua uma criação concorrente com a mesma chave para confirmar que apenas uma gravação é aceita.
- Na listagem, cubra os valores padrão, a mudança de tamanho de página, a coleção vazia, a página além da última, os parâmetros inválidos e os cinco campos nas duas direções. Use registros empatados no campo principal para confirmar que `id ASC` resolve o empate nas duas direções e que páginas consecutivas apresentam os registros na ordem esperada.
- A demonstração usa a interface simples para executar as cinco operações. Após reiniciar o contêiner sem remover o volume, os registros cadastrados continuam disponíveis.
