# Expense Claim Agent (.NET)

C# console port of the Python `agent-framework.py` lab, using the Microsoft Agent Framework's
.NET SDK against Azure AI Foundry.

## Setup

```bash
# restore packages (equivalent to: pip install -r requirements.txt)
dotnet restore

# edit .env and set your real project endpoint and model deployment name
```

## Run

```bash
az login
dotnet run
```

When prompted, try:

```
Submit an expense claim
```

## Notes on the Python → .NET mapping

| Python | .NET |
|---|---|
| `pip install -r requirements.txt` | `dotnet restore` (via `<PackageReference>` in the `.csproj`) |
| `from agent_framework import tool, Agent` | `using Microsoft.Agents.AI;` |
| `from agent_framework.foundry import FoundryChatClient` | `Azure.AI.Projects.AIProjectClient` + `.AsAIAgent(...)` from `Microsoft.Agents.AI.Foundry` |
| `from azure.identity import AzureCliCredential` | `using Azure.Identity;` → `new AzureCliCredential()` |
| `@tool(...)` decorator + `Annotated[..., Field(description=...)]` | `[Description("...")]` attributes (`System.ComponentModel`) + `AIFunctionFactory.Create(method)` |
| `async with Agent(...) as agent` | `AIAgent agent = projectClient.AsAIAgent(...)` |
| `await agent.run(prompt_messages)` | `await agent.RunAsync(message)` |
| `.env` / `os.getenv(...)` | `.env` loaded via `DotNetEnv`, read with `Environment.GetEnvironmentVariable(...)` |

The agent instructions and the simulated "send email" tool behave identically to the Python
version — it prints the composed email to the console instead of actually sending it.
