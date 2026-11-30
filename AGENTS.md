# Diretrizes do repositório

## Estrutura do projeto

O repositório começou com um `README.md` vazio na raiz. Ainda não há diretórios de código-fonte, testes ou recursos. Ao adicionar a primeira implementação, siga a estrutura recomendada pelo framework adotado e documente no `README.md` o ponto de entrada e a função de cada diretório. Mantenha as orientações para contribuições neste `AGENTS.md`. Escreva os documentos e arquivos Markdown em português brasileiro.

## Compilação, testes e desenvolvimento

Ainda não há comandos configurados para compilar, executar, testar ou rodar o linter. Ao adicionar ferramentas, registre no `README.md` os pré-requisitos e os comandos para instalar dependências, executar o projeto localmente, compilar e rodar os testes. Por enquanto, use os comandos abaixo na raiz do repositório para revisar as alterações.

- `git status --short` lista arquivos modificados, preparados para commit e não rastreados.
- `git diff --check` aponta problemas de espaço em branco nas alterações ainda fora da área de preparação.
- `git diff --cached --check` faz a mesma verificação nas alterações preparadas para commit.

## Estilo de código e testes

Use inglês nos identificadores, comentários de código, configurações técnicas, contratos da API, nomes de tabelas e nomes de testes. Siga as convenções de nomenclatura e formatação da linguagem ou do framework adotado. Documente o comando de formatação junto aos de compilação e teste. Ao configurar os testes, registre o padrão de nomes dos arquivos e a meta de cobertura, se houver. Dê aos testes nomes que descrevam o comportamento verificado.

### Testes de unidade

Os testes de unidade acompanham a leitura do método testado, de cima para baixo. O exemplo de referência está em `backend/tests/Application.Tests/Entities/UserCreateTests.cs` e `UserUpdateTests.cs`.

- **Um arquivo por método.** Cada método público relevante tem a própria classe de teste, com o nome `<Tipo><Método>Tests`, como `UserCreateTests` e `UserUpdateTests`. Não reúna métodos diferentes no mesmo arquivo.
- **Ordem de execução.** Os testes seguem a ordem das linhas do método: primeiro a primeira instrução, depois a segunda, depois o bloco seguinte, até o retorno ou as atribuições finais. Em validators, a ordem é a das regras no construtor, incluindo configurações como `RuleLevelCascadeMode`.
- **Comentários de revisão não são commitados.** Ao gerar os testes, coloque antes de cada grupo um comentário `// REVIEW:` que repita a linha ou o bloco testado, como `// REVIEW: ArgumentNullException.ThrowIfNull(email);`. Esses comentários servem apenas para a pessoa revisora conferir que cada linha do método tem teste. Ao entregar os testes, avise sempre que os comentários `// REVIEW:` precisam ser **removidos antes do commit**. Se o commit for delegado ao agente, ele mesmo remove os comentários antes de commitar e confirma que nenhum sobrou (`git grep -n "// REVIEW:"`).
- **Um comportamento por teste.** Cada teste verifica uma única situação, para que o nome do teste que falhou indique a linha quebrada. Use `[Theory]` só para variações do mesmo comportamento, como cada valor de um enum.
- **Rejeições identificam a validação.** Em `ArgumentNullException`, confira `ParamName`. Em exceções de domínio, confira a mensagem. Em validators do FluentValidation, confira que há um único erro, com a propriedade e o `ErrorCode` esperados (como `NotEmptyValidator`), e a mensagem quando a regra usa `.WithMessage(...)`. O `ErrorCode` não depende da cultura da máquina, ao contrário das mensagens padrão. Assim o teste falha se outra validação barrar a entrada por engano.
- **Limites dos dois lados.** Para cada limite, teste o valor rejeitado e o valor aceito, como `MaxFullNameLength + 1` e `MaxFullNameLength`, usando a constante em vez de números fixos.
- **Ordem entre etapas.** Quando uma etapa depende de outra, teste essa dependência, como `MeasuresFullNameLengthAfterTrimming`, que prova que o tamanho é medido depois do `Trim`.
- **Estado preservado.** Em métodos que alteram um objeto, toda rejeição também confere que o objeto manteve os dados originais.
- **Resultado final.** Termine com testes que confiram a atribuição de todos os campos e os campos que o método não deve alterar.
- **Bugs não viram regra.** Não escreva teste que confirme um comportamento errado, como um `NullReferenceException` no lugar de uma validação. Corrija o código e então teste o comportamento correto.
- **Eficácia.** Ao criar os testes, quebre de propósito cada etapa do método e confirme que pelo menos um teste falha. Depois, restaure o código.

### Testes de integração

Os testes de integração acompanham o caminho de uma requisição pela API. O exemplo de referência está em `backend/tests/Api.IntegrationTests/Users/CreateUserTests.cs`.

- **Uma pasta por controller.** Os testes das rotas de um controller ficam numa pasta com o nome dele, sem o sufixo `Controller`, e no namespace correspondente. Os testes do `UsersController` ficam em `Users/`, no namespace `Api.IntegrationTests.Users`.
- **Um arquivo por rota.** Cada rota do controller tem a própria classe de teste, com o nome da ação seguido de `Tests`, para que fique fácil achar o que cada rota cobre. No `UsersController`, são estes arquivos:

  | Rota | Arquivo |
  |---|---|
  | `POST /api/users` | `Users/CreateUserTests.cs` |
  | `GET /api/users` | `Users/ListUsersTests.cs` |
  | `GET /api/users/{id}` | `Users/GetUserTests.cs` |
  | `PUT /api/users/{id}` | `Users/UpdateUserTests.cs` |
  | `DELETE /api/users/{id}` | `Users/DeleteUserTests.cs` |

  Um teste pertence à rota cujo comportamento ele verifica, mesmo que use outras rotas para preparar os dados (por exemplo, criar um usuário com `POST` antes de testar o `GET`). Testes que não dependem de uma rota ficam na raiz do projeto, em arquivos nomeados pelo assunto, como `HostingTests.cs` (OpenAPI e CORS) e `PostgresPersistenceTests.cs` (migrations e repositório). Helpers compartilhados ficam em `Fixtures/`.
- **Ordem do fluxo da requisição.** Dentro de cada arquivo, os testes seguem as etapas na ordem em que a requisição passa por elas, e cada etapa reúne os testes que ela pode barrar ou alterar:
  0. **Autenticação e autorização**: o JwtBearer valida o token do Keycloak (401) e a política da rota confere o perfil (403). As duas rodam antes do binding. Os testes usam tokens de `Fixtures/TestTokens.cs`, e o `ApiFactory` já entrega clientes autenticados como master.
  1. **Binding**: leitura da rota, da query string e do corpo JSON para o request. Falhas saem como 400 antes do controller.
  2. **Controller**: montagem do command ou da query enviados ao MediatR.
  3. **Pipeline do MediatR**: `LoggingBehavior` e `ValidationBehavior`, com o validator do command ou da query. Falhas saem como 400 pelo `ApiExceptionHandler`.
  4. **Handler**: regras de aplicação e de domínio, como relógio, normalização e usuário inexistente (404).
  5. **Repositório e banco**: gravação ou leitura no PostgreSQL, incluindo índices únicos (409) e concorrência.
  6. **Resposta**: status HTTP, cabeçalhos como `Location` e corpo devolvido pelo controller.

  Etapas sem efeito observável pela rota, como o `LoggingBehavior`, podem ficar sem teste no arquivo da rota, desde que tenham testes de unidade.
- **Comentários de etapa são mantidos.** Marque o início de cada etapa com comentários `// REVIEW:` que digam qual parte do fluxo os testes seguintes cobrem, como `// REVIEW: 1. Binding: route {id} -> long.`. Ao contrário dos testes de unidade, nos testes de integração esses comentários **são commitados**, porque o fluxo atravessa várias camadas e não fica evidente só pelo nome dos testes. A regra de remoção antes do commit vale apenas para os testes de unidade.

## Organização do frontend

O frontend (`frontend/`) é organizado por funcionalidade e, dentro de cada funcionalidade, por caso de uso. O `frontend/README.md` descreve as pastas atuais.

- **Rotas finas.** As rotas em `src/app` só montam as telas com o que as features exportam. Regras, chamadas à API e formulários ficam nas features.
- **Uma pasta por feature.** Cada assunto tem uma pasta em `src/features`, como `src/features/users`. O `index.ts` dela é o único arquivo que pode ser importado de fora, sempre por `@/features/<feature>`. O ESLint bloqueia importações de arquivos internos.
- **Uma pasta por caso de uso.** Dentro da feature, cada caso de uso tem a própria pasta, com o nome no formato verbo e substantivo, em inglês, como `create-user` e `list-users`. Ela reúne o componente da tela, a Server Action e a chamada à API daquele caso de uso. Casos de uso de leitura não têm action: o Server Component busca os dados durante a renderização.
- **`shared/` só para o que é comum.** O que mais de um caso de uso da feature usa fica em `<feature>/shared`, como os tipos do contrato e o formulário de cadastro e edição. Algo usado por um só caso de uso fica na pasta dele. O que serve a mais de uma feature fica em `src/shared`.
- **Casos de uso não se importam.** Um caso de uso importa só os próprios arquivos, os de `<feature>/shared` e os de `src/shared`, e o ESLint garante isso. Quando uma tela junta casos de uso, a rota faz a composição, passando um componente por prop, como o `emptyAction` da lista de usuários.
- **Sufixo pelo papel do arquivo.** Use `.action.ts` para Server Actions, `.api.ts` para chamadas à API (com `import "server-only"`), `.schema.ts` para schemas Zod, `.state.ts` para o estado de formulários e `.types.ts` para tipos.

## Commits e pull requests

Os títulos dos commits seguem o padrão [Conventional Commits](https://www.conventionalcommits.org/pt-br/): `<tipo>(<escopo opcional>): <descrição>`. Escreva a descrição e o corpo em português brasileiro, no imperativo e com inicial minúscula, como em `docs: documentar a configuração local`. Escolha o tipo pelo efeito da mudança.

| Tipo | Quando usar |
|---|---|
| `feat` | Nova funcionalidade |
| `fix` | Correção de bug |
| `refactor` | Mudança de código que não altera o comportamento |
| `test` | Inclusão ou ajuste de testes, sem mudar o código de produção |
| `docs` | Somente documentação |
| `style` | Formatação, sem mudança de lógica |
| `perf` | Melhoria de desempenho |
| `build` | Estrutura da solução, projetos e dependências |
| `ci` | Pipelines de integração contínua |
| `chore` | Manutenção que não se encaixa nos outros tipos |

Use como escopo a camada afetada (`api`, `application`, `domain` ou `infra`). Omita o escopo quando a mudança atravessar várias camadas. Quando o título não bastar, explique no corpo o motivo da mudança e os efeitos que ela causa.

Nos pull requests, resuma a mudança e informe as verificações executadas. Inclua o link da issue relacionada, se houver, e capturas de tela quando a mudança afetar a interface.
