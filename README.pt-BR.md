# ya-azure-mcp

[🇺🇸 English](README.md) | [🇧🇷 Português](README.pt-BR.md)

Um servidor MCP (Model Context Protocol) que expõe ferramentas de gerenciamento de itens de trabalho (Work Items), repositórios Git clássicos e Wikis do Azure DevOps para assistentes de IA. Pesquise, inspecione, crie e atualize recursos do Azure DevOps diretamente pelo chat de IA da sua IDE.

## Ferramentas Disponíveis

| Ferramenta | Descrição |
|------|-------------|
| **SearchWorkItems** | Executa uma consulta WIQL para encontrar itens de trabalho. Retorna ID, título, estado, responsável, tipo, área, iteração e tags. |
| **GetWorkItem** | Obtém os detalhes completos de um único item de trabalho pelo ID, incluindo descrição, critérios de aceite, coluna do board e prioridade. |
| **CreateWorkItem** | Cria um novo item de trabalho especificando seu projeto, tipo, título e descrição opcional. |
| **UpdateWorkItem** | Atualiza um ou mais campos de um item de trabalho (estado, título, responsável, tags, etc.) usando um mapa de campos JSON. |
| **ListRepositories** | Lista repositórios Git em um projeto ou em toda a organização. Retorna IDs, nomes e URLs dos repositórios. |
| **ListPullRequests** | Lista pull requests de um repositório específico por status (`active` (ativo), `completed` (concluído), `abandoned` (abandonado), `all` (todos)). |
| **GetPullRequest** | Obtém informações detalhadas sobre um único pull request, incluindo sua descrição e a lista completa de revisores/votos. |
| **CreatePullRequest** | Cria um novo pull request entre duas branches em um repositório. |
| **ListCommits** | Lista os commits recentes em um repositório. Pode opcionalmente filtrar pelo nome da branch. |
| **ListWikis** | Lista todas as wikis configuradas em um projeto do Azure DevOps. |
| **GetWikiPage** | Obtém o conteúdo markdown de uma página específica da wiki pelo seu caminho (path). |
| **CreateOrUpdateWikiPage** | Cria uma nova página de wiki ou atualiza uma existente com conteúdo markdown. |

## Configuração

### 1. Crie um Personal Access Token (PAT)

Vá para `https://dev.azure.com/{sua-org}/_usersSettings/tokens` e crie um PAT com a permissão (escopo) de **Work Items → Read & Write**.

*(Nota: Você precisará de escopos adicionais se utilizar as APIs de repositório, pull requests ou wiki).*

### 2. Conecte à sua IDE

Você pode fornecer suas configurações através de Variáveis de Ambiente ou Argumentos de Linha de Comando (recomendado para configurações no `mcp.json`).

#### Opção A: Executável Autônomo (Recomendado para usuários sem o .NET instalado)

Se você baixou o binário pré-compilado das Releases do GitHub (ex: `ya-azure-mcp.exe`), pode configurar sua IDE para apontar diretamente para ele e passar as configurações como argumentos.

**VS Code / Cursor (`.vscode/mcp.json` ou Configuração Global):**
```json
{
  "mcpServers": {
    "ya-azure-mcp": {
      "command": "/caminho/para/o/extraido/ya-azure-mcp",
      "args": [
        "--AZDO_ORG_URL", "https://dev.azure.com/sua-org",
        "--AZDO_PAT", "seu-pat-aqui"
      ]
    }
  }
}
```

#### Opção B: Rodando a partir do código-fonte (Requer .NET)

Se você clonar este repositório ou estiver trabalhando no código-fonte, pode usar o `.NET CLI` para rodar o servidor MCP.

**VS Code / Cursor (`.vscode/mcp.json`):**
```json
{
  "mcpServers": {
    "ya-azure-mcp": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "/caminho/para/ya-azure-mcp",
        "--",
        "--AZDO_ORG_URL", "https://dev.azure.com/sua-org",
        "--AZDO_PAT", "seu-pat-aqui"
      ]
    }
  }
}
```

*Nota: Você também pode usar o objeto `env` no `mcp.json` para passar `"AZDO_ORG_URL"` e `"AZDO_PAT"`, se preferir não usar os argumentos de linha de comando.*

## Exemplo de Prompts

Quando o servidor MCP estiver conectado, teste estes prompts no chat da sua IA:

- *"Mostre todos os bugs ativos no projeto MeuProjeto"*
- *"Pegue os detalhes do work item #1234"*
- *"Mova o work item #1234 para o estado Active"*
- *"Atribua o work item #5678 para usuario@exemplo.com"*
- *"Encontre todas as user stories na sprint atual"*
- *"Crie um novo Bug no projeto MeuProjeto com o título 'Login falhando no Firefox'"*
- *"Liste todos os repositórios git no projeto frontend"*
- *"Mostre os pull requests ativos no repositório `core-api`"*
- *"Pegue os detalhes do PR #998 e me diga quem ainda não aprovou"*
- *"Crie um pull request no `meu-repo` da `feature/novo-login` para a branch `main`"*
- *"Quais foram os últimos 10 commits na branch `main` do `web-app`?"*
- *"Liste todas as wikis disponíveis no projeto de backend"*
- *"Obtenha o conteúdo da página de wiki `/Arquitetura/BancoDeDados`"*
- *"Crie uma nova página na wiki de `docs` em `/Setup/Database` com o texto 'Rode docker-compose up'"*

## Desenvolvimento

```bash
# Restaurar as dependências e compilar
dotnet build

# Rodar o servidor MCP localmente
dotnet run
```

## Mais Informações

- [Model Context Protocol](https://modelcontextprotocol.io/)
- [MCP C# SDK](https://modelcontextprotocol.github.io/csharp-sdk)
- [Azure DevOps REST API — Work Items](https://learn.microsoft.com/en-us/rest/api/azure/devops/wit/)
- [WIQL Reference](https://learn.microsoft.com/en-us/azure/devops/boards/queries/wiql-syntax)
