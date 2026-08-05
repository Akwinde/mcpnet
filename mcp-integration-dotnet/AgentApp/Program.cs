// AgentApp/Program.cs
// .NET equivalent of the exercise's agent.py.
// Connects an Azure AI Foundry agent to the remote Microsoft Learn Docs MCP server
// (https://learn.microsoft.com/api/mcp) and runs one prompt through it, auto-approving
// any MCP tool calls the agent makes.
using Azure.AI.Projects;
using Azure.AI.Projects.OpenAI;
using Azure.Identity;
using OpenAI.Responses;   // <-- add this: CreateResponseOptions, ResponseItem, ResponseResult,
                           //     McpToolCallApprovalRequestItem all live here


#pragma warning disable OPENAI001
// ---- Add references -------------------------------------------------------
// (Azure.Identity, Azure.AI.Projects, Azure.AI.Projects.OpenAI - see .csproj)

string projectEndpoint = Environment.GetEnvironmentVariable("PROJECT_ENDPOINT")
    ?? throw new InvalidOperationException("Set the PROJECT_ENDPOINT environment variable (or add it to a .env-style launch profile).");
string modelDeployment = Environment.GetEnvironmentVariable("MODEL_DEPLOYMENT_NAME") ?? "gpt-5";

// ---- Connect to the agents client ------------------------------------------
var credential = new DefaultAzureCredential();
AIProjectClient projectClient = new(endpoint: new Uri(projectEndpoint), tokenProvider: credential);

// ---- Initialize agent MCP tool ---------------------------------------------
// Connects to the Microsoft Learn Docs remote MCP server: a cloud-hosted service
// that gives clients access to trusted, up-to-date Microsoft documentation.
McpTool mcpTool = ResponseTool.CreateMcpTool(
    serverLabel: "api-specs",
    serverUri: new Uri("https://learn.microsoft.com/api/mcp"),
    toolCallApprovalPolicy: new McpToolCallApprovalPolicy(GlobalMcpToolCallApprovalPolicy.AlwaysRequireApproval));

// ---- Create a new agent with the MCP tool ----------------------------------
PromptAgentDefinition agentDefinition = new(model: modelDeployment)
{
    Instructions = "You are a helpful agent that can use MCP tools to assist users. " +
                    "Use the available MCP tools to answer questions and perform tasks.",
    Tools = { mcpTool }
};

AgentVersion agent = await projectClient.Agents.CreateAgentVersionAsync(
    agentName: "MyAgent",
    options: new(agentDefinition));

Console.WriteLine($"Agent created (name: {agent.Name}, version: {agent.Version})");

ProjectResponsesClient responseClient = projectClient.OpenAI.GetProjectResponsesClientForAgent(agent.Name);

// ---- Create a conversation thread ------------------------------------------
ProjectConversation conversation = await projectClient.OpenAI.Conversations.CreateProjectConversationAsync();
Console.WriteLine($"Created conversation (id: {conversation.Id})");

responseClient = projectClient.OpenAI.GetProjectResponsesClientForAgent(agent.Name, conversation);

// ---- Send initial request that will trigger the MCP tool -------------------
CreateResponseOptions responseOptions = new()
{
    InputItems =
    {
        ResponseItem.CreateUserMessageItem(
            "Give me the Azure CLI commands to create an Azure Container App with a managed identity.")
    }
};

ResponseResult response = await responseClient.CreateResponseAsync(responseOptions);

// ---- Process any MCP approval requests that were generated -----------------
// The agent may issue several tool calls, each needing its own approval,
// so we loop until there are none left.
while (true)
{
    CreateResponseOptions? nextOptions = null;

    foreach (ResponseItem item in response.OutputItems)
    {
        if (item is McpToolCallApprovalRequestItem approvalRequest &&
            string.Equals(approvalRequest.ServerLabel, "api-specs", StringComparison.Ordinal))
        {
            nextOptions ??= new CreateResponseOptions { PreviousResponseId = response.Id };

            // Automatically approve the MCP request to allow the agent to proceed.
            nextOptions.InputItems.Add(
                ResponseItem.CreateMcpApprovalResponseItem(approvalRequestId: approvalRequest.Id, approved: true));
        }
    }

    // No more approvals needed -> the agent has produced its final response.
    if (nextOptions is null)
    {
        break;
    }

    response = await responseClient.CreateResponseAsync(nextOptions);
    Console.WriteLine($"\nAgent response: {response.GetOutputText()}");
}

Console.WriteLine($"\nFinal agent response:\n{response.GetOutputText()}");

// ---- Clean up resources by deleting the agent version -----------------------
await projectClient.Agents.DeleteAgentAsync(agentName: agent.Name);
Console.WriteLine("Agent deleted");
