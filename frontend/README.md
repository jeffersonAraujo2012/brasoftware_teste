# Interface de gestão de usuários

Interface web em Next.js 16 e Tailwind CSS 4 para cadastrar, consultar, listar, atualizar e excluir usuários pela API do `backend/`.

## Como a interface fala com a API

O navegador nunca chama a API diretamente. As páginas buscam os dados no servidor do Next (Server Components) e os formulários enviam as alterações por Server Actions, que chamam a API também no servidor. Por isso:

- o endereço da API fica só no servidor, na variável `API_BASE_URL`;
- a API não precisa liberar CORS para a interface;
- os erros da API (`application/problem+json`) são traduzidos no servidor em mensagens por campo, em português.

## Estrutura

O código segue uma organização por funcionalidade: as rotas em `src/app` só montam as telas, cada assunto tem sua pasta em `src/features`, e o que serve a mais de um assunto fica em `src/shared`.

- `src/app` contém as rotas do App Router: `/users` (lista, com cadastro e edição em modais) e `/users/[id]` (detalhes, com edição em modal e exclusão), além do layout, da página 404 e da página de erro.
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
  - `shared/` tem o que mais de um caso de uso usa: os tipos do contrato (`user.types.ts`), o endereço do recurso na API (`user.api.ts`), o selo e os rótulos do status e, em `user-form/`, o formulário usado no cadastro e na edição, com o schema Zod e o estado. O schema repete as regras básicas da API para responder antes da requisição. A API continua sendo a fonte da verdade.
- `src/shared` contém o que não pertence a uma feature: o cliente HTTP da API (`api/`), componentes visuais comuns (`components/`, como o modal de formulário e o campo de CPF com máscara), o tipo genérico de lista paginada (`types/`) e as funções de CPF e de data (`utils/`).

Os arquivos levam um sufixo com o papel deles quando isso evita nomes repetidos, como `user-form.schema.ts` ao lado do componente `user-form.tsx`. O ESLint garante duas regras de importação:

- de fora da feature, importe sempre por `@/features/users`, nunca por um arquivo interno, como `@/features/users/list-users/user-table`;
- um caso de uso importa só os próprios arquivos e os de `shared/`, nunca os de outro caso de uso. Quando uma tela junta casos de uso, a rota em `src/app` faz a composição. Por exemplo, `/users` passa o modal de cadastro para o estado vazio da lista e o modal de edição para cada linha da tabela, e `/users/[id]` passa os botões de edição e de exclusão para os detalhes.

## Executar localmente

Pré-requisitos: Node.js 24 e a API em execução (veja o `README.md` da raiz).

O `docker compose up` da raiz já sobe a interface num container. Para rodá-la com `npm run dev`, pare antes esse container com `docker compose stop frontend`, porque os dois usam a porta 3000.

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
