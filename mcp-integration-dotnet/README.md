# MCP integration exercise — .NET port

This is a .NET translation of the Microsoft Learn exercise
["Extend agents with Model Context Protocol (MCP) tools"](https://microsoftlearning.github.io/mslearn-ai-agents/Instructions/Exercises/03-mcp-integration.html).
The official `mslearn-ai-agents` repo only ships a **Python** version of this lab
(`Labfiles/03-mcp-integration/Python`) — there's no C# folder for it — so this
was built by hand from the same instructions, using the real .NET SDKs.

| Python file | .NET equivalent               | What it does                                                                 |
|-------------|--------------------------------|-------------------------------------------------------------------------------|
| `agent.py`  | `AgentApp/Program.cs`          | Connects an agent to the **remote** Microsoft Learn Docs MCP server           |
| `server.py` | `InventoryMcpServer/Program.cs`| A custom MCP server (stdio) exposing `get_inventory_levels` / `get_weekly_sales` |
| `client.py` | `InventoryMcpClient/Program.cs`| Starts the server, bridges its tools into the agent, runs a chat loop         |

## Packages used

- `Azure.AI.Projects` / `Azure.AI.Projects.OpenAI` (2.0.0-beta.1) — Foundry
  project/agent/response client. This mirrors `azure.ai.projects` +
  `azure.ai.projects.models` in Python (`PromptAgentDefinition`, `MCPTool` →
  `ResponseTool.CreateMcpTool`, `FunctionTool`, etc).
- `Azure.Identity` — `DefaultAzureCredential`.
- `ModelContextProtocol` (1.4.0) — the official C# MCP SDK, for both the
  server (`ModelContextProtocol.Server`, `[McpServerTool]`) and the client
  (`ModelContextProtocol.Client`, `StdioClientTransport`, `McpClient`).

> **Heads-up:** `Azure.AI.Projects.OpenAI` and `ModelContextProtocol` are both
> moving quickly (preview/beta at the time of writing). Method names like
> `CreateAgentVersionAsync`, `ResponseTool.CreateMcpTool`, `McpClient.CreateAsync`
> are current as of the docs I checked, but double-check against
> `dotnet add package Azure.AI.Projects.OpenAI --prerelease` / NuGet before
> relying on this in production — a `dotnet build` will immediately show you
> if anything has renamed.

## Setup

1. Install the .NET 8 SDK.
2. `az login` (the apps use `DefaultAzureCredential`, so an Azure CLI login is
   the simplest option locally).
3. Set two environment variables (or put them in `launchSettings.json` /
   user secrets per project):
   ```
   PROJECT_ENDPOINT=https://<resource>.services.ai.azure.com/api/projects/<project>
   MODEL_DEPLOYMENT_NAME=gpt-5
   ```
4. Restore/build the solution:
   ```
   dotnet restore mcp-integration.sln
   dotnet build mcp-integration.sln
   ```

## Running part 1 — remote MCP server

```
cd AgentApp
dotnet run
```

This creates an agent wired to `https://learn.microsoft.com/api/mcp`, asks it
for Azure CLI commands to create a Container App with a managed identity,
auto-approves the resulting MCP tool call(s), prints the answer, then deletes
the agent.

## Running part 2 — custom MCP server + client

You don't need to run `InventoryMcpServer` by hand — `InventoryMcpClient`
launches it as a subprocess over stdio, the same way `client.py` launches
`server.py`. Just run:

```
cd InventoryMcpClient
dotnet build ../InventoryMcpServer   # make sure the server is built once
dotnet run
```

Then try prompts like:

```
Show me the current inventory levels for all products.
Are there any products that should be restocked?
Which products would you recommend for clearance?
```

Type `quit` to exit (the agent is deleted on exit, matching the Python
sample's cleanup step).

## Notes on things that differ from the Python sample

- Python's `MCPApprovalResponse`/`mcp_approval_request` items map to
  `McpToolCallApprovalRequestItem` / `ResponseItem.CreateMcpApprovalResponseItem`
  in .NET.
- Python's `FunctionTool(..., parameters={...})` with an always-empty schema
  is replaced with the actual JSON schema reported by the MCP server
  (`McpClientTool.JsonSchema`), which is more correct for tools that do take
  arguments — but functionally equivalent for this lab's two no-arg tools.
- `show_banner=False` (FastMCP) has no direct .NET equivalent; instead, all
  logging is routed to `stderr` via `LogToStandardErrorThreshold`, which
  achieves the same goal (keeping `stdout` clean for the MCP JSON-RPC stream).
