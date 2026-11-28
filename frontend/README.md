# Interface de gestão de usuários

Interface web em Next.js 16 e Tailwind CSS 4 para cadastrar, consultar, listar, atualizar e excluir usuários pela API do `backend/`.

## Como a interface fala com a API

O navegador nunca chama a API diretamente. As páginas buscam os dados no servidor do Next (Server Components) e os formulários enviam as alterações por Server Actions, que chamam a API também no servidor. Por isso:

- o endereço da API fica só no servidor, na variável `API_BASE_URL`;
- a API não precisa liberar CORS para a interface;
- os erros da API (`application/problem+json`) são traduzidos no servidor em mensagens por campo, em português.

## Estrutura

O código segue uma organização modular: as rotas em `src/app` só montam as telas, e cada assunto tem um módulo próprio em `src/modules`.

- `src/app` contém as rotas do App Router: `/users` (lista e cadastro, que abre num modal), `/users/[id]` (detalhes e exclusão) e `/users/[id]/edit` (edição), além do layout, da página 404 e da página de erro.
- `src/modules/users` contém tudo o que é específico de usuários. As rotas importam o módulo por `src/modules/users/index.ts`.
  - `api/` chama a API (só no servidor).
  - `actions/` tem as Server Actions de cadastro, edição e exclusão e o estado dos formulários.
  - `components/` tem a tabela, a paginação, o formulário, o modal de cadastro, os detalhes e o botão de exclusão.
  - `validation/` tem a validação do formulário, que repete as regras básicas da API para responder antes da requisição. A API continua sendo a fonte da verdade.
  - `types/` e `utils/` têm os tipos do contrato e as funções de CPF, data e parâmetros da lista.
- `src/shared` contém o que serve a qualquer módulo: o cliente HTTP da API e componentes visuais comuns.

## Executar localmente

Pré-requisitos: Node.js 24 e a API em execução (veja o `README.md` da raiz).

```bash
cd frontend
cp .env.example .env.local   # ajuste API_BASE_URL se a API usar outra porta
npm install
npm run dev
```

A interface abre em `http://localhost:3000` e redireciona para `/users`. O `.env.example` aponta para `http://localhost:5015`, a porta do perfil `http` da API. Se a API foi iniciada pelos comandos do `README.md` da raiz, use `http://localhost:5080`.

## Verificar

```bash
npm run lint
npm run build
```

O `build` também verifica os tipos do TypeScript.
