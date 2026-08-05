// InventoryMcpClient/Program.cs
// .NET equivalent of the exercise's client.py.
// - Starts InventoryMcpServer as a child process over stdio (the MCP client).
// - Discovers its tools and exposes each one to an Azure AI Foundry agent as a
//   FunctionTool.
// - Runs a chat loop: whenever the agent emits a function_call, the call is
//   forwarded to the MCP server, and the result is sent back to the agent.

using System.Text.Json;
using Azure.AI.Projects;
using Azure.AI.Projects.OpenAI;
using Azure.Identity;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;   // <-- CallToolResult, TextContentBlock live here now
using OpenAI.Responses;

#pragma warning disable OPENAI001

string projectEndpoint = Environment.GetEnvironmentVariable("PROJECT_ENDPOINT")
    ?? throw new InvalidOperationException("Set the PROJECT_ENDPOINT environment variable.");
string modelDeployment = Environment.GetEnvironmentVariable("MODEL_DEPLOYMENT_NAME") ?? "gpt-5";

// ---- Start the MCP server / create an MCP client session -------------------
// In production the server normally runs separately; here, like the lab, the
// client starts it and talks to it over standard input/output.
// AppContext.BaseDirectory is the client's build output folder, e.g.
// .../InventoryMcpClient/bin/Debug/net8.0/. Walk up to the solution root
// (4 levels: net8.0 -> Debug -> bin -> InventoryMcpClient) and back down
// into the sibling InventoryMcpServer project, so this resolves correctly
// no matter what directory `dotnet run` was invoked from.
string serverProjectPath = Path.GetFullPath(Path.Combine(
    AppContext.BaseDirectory, "..", "..", "..", "..",
    "InventoryMcpServer", "InventoryMcpServer.csproj"));

var serverTransport = new StdioClientTransport(new StdioClientTransportOptions
{
    Name = "Inventory",
    Command = "dotnet",
    Arguments = ["run", "--no-build", "--project", serverProjectPath],
});

await using McpClient mcpClient = await McpClient.CreateAsync(serverTransport);

// ---- List available tools ---------------------------------------------------
IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
Console.WriteLine("Connected to server with tools: " + string.Join(", ", tools.Select(t => t.Name)));

// ---- Connect to the Foundry agents client -----------------------------------
AIProjectClient projectClient = new(endpoint: new Uri(projectEndpoint), tokenProvider: new DefaultAzureCredential());

// ---- Build a function tool definition for each MCP tool ---------------------
// (equivalent of make_tool_func / functions_dict + the FunctionTool loop in client.py)
List<FunctionTool> mcpFunctionTools = new();
foreach (McpClientTool tool in tools)
{
    // Reuse the JSON schema the MCP server published for the tool's inputs
    // instead of hard-coding an empty schema, so tools that do take
    // parameters keep working too.
    BinaryData parameters = tool.JsonSchema.ValueKind != JsonValueKind.Undefined
        ? BinaryData.FromObjectAsJson(tool.JsonSchema)
        : BinaryData.FromString("""{"type":"object","properties":{},"additionalProperties":false}""");

    mcpFunctionTools.Add(ResponseTool.CreateFunctionTool(
        functionName: tool.Name,
        functionDescription: tool.Description ?? tool.Name,
        functionParameters: parameters,
        strictModeEnabled: false));
}

// ---- Create the agent ---------------------------------------------------------
PromptAgentDefinition agentDefinition = new(model: modelDeployment)
{
    Instructions = """
        You are an inventory assistant. Here are some general guidelines:
        - Recommend restock if item inventory < 10 and weekly sales > 15
        - Recommend clearance if item inventory > 20 and weekly sales < 5
        """,
};

foreach (FunctionTool tool in mcpFunctionTools)
{
    agentDefinition.Tools.Add(tool);
}

AgentVersion agent = await projectClient.Agents.CreateAgentVersionAsync(
    agentName: "inventory-agent",
    options: new(agentDefinition));
Console.WriteLine($"Agent created (name: {agent.Name}, version: {agent.Version})");

ProjectResponsesClient responseClient = projectClient.OpenAI.GetProjectResponsesClientForAgent(agent.Name);

Console.WriteLine("\nAsk about inventory, sales, restocking, or clearance. Type 'quit' to exit.\n");

string? previousResponseId = null;

while (true)
{
    Console.Write("You: ");
    string? userInput = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(userInput))
    {
        continue;
    }
    if (userInput.Trim().Equals("quit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }

    CreateResponseOptions responseOptions = new()
    {
        PreviousResponseId = previousResponseId,
        InputItems = { ResponseItem.CreateUserMessageItem(userInput) },
    };

    ResponseResult response = await responseClient.CreateResponseAsync(responseOptions);

    // ---- Process function calls ----------------------------------------
    // Loop until the agent stops asking for tool calls.
    while (true)
    {
        CreateResponseOptions? followUp = null;

        foreach (ResponseItem item in response.OutputItems)
        {
            if (item is FunctionCallResponseItem functionCall)
            {
                followUp ??= new CreateResponseOptions { PreviousResponseId = response.Id };

                string? argsJson = functionCall.FunctionArguments?.ToString();

                Dictionary<string, object?> toolArgs = string.IsNullOrWhiteSpace(argsJson)
                    ? new Dictionary<string, object?>()
                    : JsonSerializer.Deserialize<Dictionary<string, object?>>(argsJson)
                        ?? new Dictionary<string, object?>();

                Console.WriteLine($"  [tool call] {functionCall.FunctionName}({argsJson})");

                // Invoke the tool via the MCP session
                CallToolResult result = await mcpClient.CallToolAsync(functionCall.FunctionName, toolArgs);

                string outputText = result.Content
                    .OfType<TextContentBlock>()
                    .Select(c => c.Text)
                    .FirstOrDefault() ?? JsonSerializer.Serialize(result);

                // Append the output text
                followUp.InputItems.Add(
                    ResponseItem.CreateFunctionCallOutputItem(functionCall.CallId, outputText));
            }
        }

        // ---- Send function call outputs back to the model and retrieve a response ----
        if (followUp is null)
        {
            break;
        }
        response = await responseClient.CreateResponseAsync(followUp);
    }

    previousResponseId = response.Id;
    Console.WriteLine($"\nAgent: {response.GetOutputText()}\n");
}

await projectClient.Agents.DeleteAgentAsync(agentName: agent.Name);
Console.WriteLine("Agent deleted");