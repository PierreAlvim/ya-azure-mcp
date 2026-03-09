using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using YaAzureMcp.Services;
using YaAzureMcp.Tools;

var builder = Host.CreateApplicationBuilder(args);

// Configure all logs to go to stderr (stdout is used for the MCP protocol messages).
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

// Register the Azure DevOps service as a singleton.
builder.Services.AddSingleton<AzureDevOpsService>();

// Add the MCP services: the transport to use (stdio) and the tools to register.
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<WorkItemTools>()
    .WithTools<RepoTools>()
    .WithTools<WikiTools>();

await builder.Build().RunAsync();
