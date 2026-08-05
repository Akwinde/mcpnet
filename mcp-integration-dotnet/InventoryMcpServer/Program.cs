// InventoryMcpServer/Program.cs
// .NET equivalent of the exercise's server.py.
// Hosts an MCP server ("Inventory") over stdio and exposes two tools that a
// client/agent can discover and call: get_inventory_levels and get_weekly_sales.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using System.ComponentModel;

var builder = Host.CreateApplicationBuilder(args);

// IMPORTANT: stdout is reserved for the MCP JSON-RPC protocol when using stdio
// transport. Route all logging to stderr so it doesn't corrupt the stream
// (this is the .NET equivalent of show_banner=False in the Python FastMCP sample).
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

// ---- Create an MCP server ---------------------------------------------------
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly(); // discovers [McpServerTool] methods below

// ---- Run the MCP server ------------------------------------------------------
await builder.Build().RunAsync();

// ---- Tool definitions ---------------------------------------------------------
[McpServerToolType]
public static class InventoryTools
{
    // Add an inventory check MCP tool
    [McpServerTool(Name = "get_inventory_levels")]
    [Description("Gets current inventory levels for all products in the store.")]
    public static Dictionary<string, int> GetInventoryLevels()
    {
        // Sample inventory data
        return new Dictionary<string, int>
        {
            ["Moisturizer"] = 6,
            ["Shampoo"] = 8,
            ["Body Spray"] = 28,
            ["Conditioner"] = 15,
            ["Lip Balm"] = 40,
        };
    }

    // Add a weekly sales MCP tool
    [McpServerTool(Name = "get_weekly_sales")]
    [Description("Gets weekly units sold for all products in the store.")]
    public static Dictionary<string, int> GetWeeklySales()
    {
        // Sample sales data
        return new Dictionary<string, int>
        {
            ["Moisturizer"] = 18,
            ["Shampoo"] = 20,
            ["Body Spray"] = 3,
            ["Conditioner"] = 10,
            ["Lip Balm"] = 25,
        };
    }
}
