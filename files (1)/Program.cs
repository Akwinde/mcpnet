// Add references
// (equivalent to: from agent_framework import tool, Agent
//                 from agent_framework.foundry import FoundryChatClient
//                 from azure.identity import AzureCliCredential
//                 from pydantic import Field
//                 from typing import Annotated)
using System.ComponentModel;
using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using DotNetEnv;

namespace ExpenseAgent;

class Program
{
    static async Task Main(string[] args)
    {
        // Load the .env file (equivalent to python-dotenv's load_dotenv())
        Env.Load();

        // Load the expenses data file (equivalent to opening the expenses data file in main())
        var dataPath = Path.Combine(AppContext.BaseDirectory, "data", "expenses.txt");
        string expensesData = await File.ReadAllTextAsync(dataPath);

        // Ask the user for instructions
        Console.Write("What would you like me to do with this expenses data?\n> ");
        string? prompt = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(prompt))
        {
            Console.WriteLine("No prompt entered. Exiting.");
            return;
        }

        await ProcessExpensesDataAsync(prompt, expensesData);
    }

    static async Task ProcessExpensesDataAsync(string prompt, string expensesData)
    {
        // Create a foundry chat client / project client
        string projectEndpoint = Environment.GetEnvironmentVariable("PROJECT_ENDPOINT")
            ?? throw new InvalidOperationException("PROJECT_ENDPOINT is not set in .env");
        string modelDeploymentName = Environment.GetEnvironmentVariable("MODEL_DEPLOYMENT_NAME")
            ?? throw new InvalidOperationException("MODEL_DEPLOYMENT_NAME is not set in .env");

        // AzureCliCredential authenticates using your `az login` session,
        // equivalent to the Python AzureCliCredential() object.
        var credential = new AzureCliCredential();

        // Initialize an agent with the tool and instructions
        AIAgent agent = new AIProjectClient(new Uri(projectEndpoint), credential)
            .AsAIAgent(
                model: modelDeploymentName,
                name: "ExpenseClaimAgent",
                instructions: """
                    You are an AI assistant for expense claim submission.
                    At the user's request, create an expense claim and use the plug-in function to send an email to expenses@contoso.com with the subject 'Expense Claim' and a body that contains itemized expenses with a total.
                    Then confirm to the user that you've done so. Don't ask for any more information from the user, just use the data provided to create the email.
                    """,
                tools: [AIFunctionFactory.Create(SubmitClaim)]
            );

        // Use the agent to process the expenses data
        try
        {
            // Build the message to send to the agent
            string message = $"{prompt}: {expensesData}";

            // Invoke the agent with the message
            var response = await agent.RunAsync(message);

            // Display the response
            Console.WriteLine($"\n# Agent:\n{response}");
        }
        catch (Exception ex)
        {
            // Something went wrong
            Console.WriteLine(ex);
        }
    }

    // Create a tool function for the email functionality
    // (equivalent to the Python @tool-decorated submit_claim function)
    [Description("Submits an expense claim by sending an email with the itemized expenses.")]
    static string SubmitClaim(
        [Description("Who to send the email to")] string to,
        [Description("The subject of the email.")] string subject,
        [Description("The text body of the email.")] string body)
    {
        // This simulates sending an email by printing it to the console.
        // In a real application, you'd use an SMTP service or similar to actually send the email!
        Console.WriteLine("\nTo: " + to);
        Console.WriteLine("Subject: " + subject);
        Console.WriteLine(body + "\n");

        return "Email sent successfully.";
    }
}
