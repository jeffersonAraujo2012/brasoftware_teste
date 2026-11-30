# Interface de gestão de usuários

Interface web em Next.js 16 e Tailwind CSS 4 para cadastrar, consultar, listar, atualizar e excluir usuários pela API do `backend/`.

## Como a interface fala com a API

O navegador nunca chama a API diretamente. As páginas buscam os dados no servidor do Next (Server Components) e os formulários enviam as alterações por Server Actions, que chamam a API também no servidor. Por isso:

- o endereço da API fica só no servidor, na variável `API_BASE_URL`;
- a API não precisa liberar CORS para a interface;
- os erros da API (`application/problem+json`) são traduzidos no servidor em mensagens por campo, em português.

## Login

O login usa o Keycloak, com o fluxo Authorization Code e PKCE. A interface segue o padrão BFF (*backend for frontend*): o servidor do Next guarda os tokens, e o navegador nunca vê nenhum deles.

1. Sem sessão, o `src/proxy.ts` leva qualquer página para `/login`, guardando o endereço pedido em `returnTo`.
2. O botão **Entrar** chama `/auth/login`. Essa rota gera o `state` e o verificador PKCE, guarda os dois no servidor e manda o navegador para a página de login do Keycloak. E-mail e senha são digitados no Keycloak, nunca nesta interface.
3. O Keycloak volta para `/auth/callback` com um código. O servidor troca o código pelos tokens e cria a sessão.
4. O navegador recebe só o cookie `um_session`, com um id aleatório, `httpOnly` e `SameSite=Lax`.
5. Cada chamada à API leva o access token da sessão. O token vale 5 minutos e é renovado com o refresh token quando está para vencer. Se o Keycloak recusar a renovação, por exemplo porque o usuário foi inativado, a sessão termina e a pessoa volta ao login.
6. **Sair** (`POST /auth/logout`) apaga a sessão e encerra a sessão no Keycloak.

As sessões ficam em memória, o que serve para uma instância. Com várias réplicas, elas iriam para um armazenamento compartilhado, como o Redis.

A tela mostra só os botões que o perfil permite:

| Perfil | Pode fazer |
|---|---|
| Master | Tudo |
| Gerente | Cadastrar e editar, menos masters |
| Comprador e vendedor | Só consultar |

Esconder botões é só uma conveniência: a API confere o perfil em toda requisição. As Server Actions também conferem a sessão por conta própria, porque podem ser chamadas por um `POST` direto.

## Estrutura

O código segue uma organização por funcionalidade: as rotas em `src/app` só montam as telas, cada assunto tem sua pasta em `src/features`, e o que serve a mais de um assunto fica em `src/shared`.

- `src/app` contém as rotas do App Router:
  - `/users`: lista, com cadastro e edição em modais;
  - `/users/[id]`: detalhes, com edição em modal e exclusão;
  - `/login`;
  - os Route Handlers `/auth/login`, `/auth/callback` e `/auth/logout`;
  - o layout, a página 404 e a página de erro.

  As páginas de usuários leem o perfil da sessão e passam para as features só as ações que ele permite.
- `src/features/auth` é o login, com dois casos de uso:
  - `sign-in/`: a tela de entrada e as rotas que iniciam e concluem o login no Keycloak;
  - `sign-out/`: o menu do usuário no cabeçalho e a saída.
- `src/features/users` contém tudo o que é específico de usuários, com uma pasta por caso de uso. Cada pasta reúne a chamada à API (`*.api.ts`, só no servidor), a Server Action (`*.action.ts`) e os componentes daquele caso de uso.
  - `index.ts` é o contrato público da feature: é o único arquivo que pode ser importado de fora dela.
  - `list-users/` é a lista paginada, ordenável e filtrável: a seção da página, a tabela, a paginação, os parâmetros da URL, os tipos da listagem e a busca.
    - `ai-search-form.tsx` envia a pergunta em linguagem natural no parâmetro `aiText`. A API pede à OpenAI um filtro e devolve os usuários com o filtro aplicado.
    - `user-filters-form.tsx` tem os filtros individuais: nome, e-mail, status e período de cadastro. Ele abre preenchido com o filtro em uso, inclusive o entendido pela IA, para a pessoa ajustar o que a IA entendeu.
    - `applied-filters.tsx` mostra um chip por filtro aplicado, com um botão para removê-lo.
    - Depois de uma busca com IA, a paginação, a ordenação, os chips e o formulário de filtros usam o filtro aplicado, e não a pergunta. Assim, a OpenAI só é chamada quando a pessoa faz uma nova pergunta.
    - Quando a IA está inoperante (`503`), não entende a pergunta (`422`) ou os filtros são inválidos (`400`), a mensagem aparece abaixo da busca, e os filtros continuam disponíveis.
  - `get-user/` é a página de detalhes e a leitura de um usuário por id.
  - `create-user/` é o cadastro, que abre num modal.
  - `update-user/` é a edição, num modal aberto em cada linha da lista e no cabeçalho dos detalhes.
  - `delete-user/` é o botão de exclusão.
  - `shared/` tem o que mais de um caso de uso usa:
    - os tipos do contrato (`user.types.ts`) e o endereço do recurso na API (`user.api.ts`);
    - os selos de status e de perfil;
    - as regras de permissão da tela (`user-permissions.ts`);
    - em `user-form/`, o formulário usado no cadastro e na edição, com o schema Zod e o estado.

    O formulário tem o seletor de perfil e, só no cadastro, a senha temporária. O schema repete as regras básicas da API para responder antes da requisição. A API continua sendo a fonte da verdade.
- `src/shared` contém o que não pertence a uma feature:
  - `api/`: o cliente HTTP da API, que envia o access token;
  - `auth/`: o cliente OpenID Connect, a sessão e os perfis;
  - `components/`: componentes visuais comuns, como o modal de formulário e o campo de CPF com máscara;
  - `types/`: o tipo genérico de lista paginada;
  - `utils/`: as funções de CPF e de data.

Os arquivos levam um sufixo com o papel deles quando isso evita nomes repetidos, como `user-form.schema.ts` ao lado do componente `user-form.tsx`. O ESLint garante duas regras de importação:

- de fora da feature, importe sempre por `@/features/users`, nunca por um arquivo interno, como `@/features/users/list-users/user-table`;
- um caso de uso importa só os próprios arquivos e os de `shared/`, nunca os de outro caso de uso. Quando uma tela junta casos de uso, a rota em `src/app` faz a composição. Por exemplo, `/users` passa o modal de cadastro para o estado vazio da lista e o modal de edição para cada linha da tabela, e `/users/[id]` passa os botões de edição e de exclusão para os detalhes.

## Executar localmente

Pré-requisitos: Node.js 24, a API e o Keycloak em execução (veja o `README.md` da raiz).

O `docker compose up` da raiz já sobe a interface num container. Para rodá-la com `npm run dev`, pare antes esse container com `docker compose stop frontend`, porque os dois usam a porta 3000.

```bash
cd frontend
cp .env.example .env.local   # ajuste API_BASE_URL e preencha KEYCLOAK_CLIENT_SECRET
npm install
npm run dev
```

No `.env.local`:

- **`API_BASE_URL`:** o `.env.example` aponta para `http://localhost:5015`, a porta do perfil `http` da API. Se a API foi iniciada pelos comandos do `README.md` da raiz, use `http://localhost:5080`.
- **`KEYCLOAK_CLIENT_SECRET`:** o mesmo valor de `KEYCLOAK_WEB_CLIENT_SECRET` no `.env` da raiz.
- **`APP_URL`:** precisa ser `http://localhost:3000`, exatamente como aparece no navegador. O Keycloak só devolve o navegador para esse endereço, então `127.0.0.1:3000` não funciona.

A interface abre em `http://localhost:3000` e leva para o login.

## Verificar

```bash
npm run lint
npm run build
```

O `build` também verifica os tipos do TypeScript.
