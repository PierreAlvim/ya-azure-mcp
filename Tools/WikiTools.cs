using System.ComponentModel;
using ModelContextProtocol.Server;
using YaAzureMcp.Services;

namespace YaAzureMcp.Tools;

public class WikiTools(AzureDevOpsService devOpsService)
{
    [McpServerTool]
    [Description("Lists all wikis in an Azure DevOps project.")]
    public async Task<string> ListWikis(
        [Description("The name or ID of the Azure DevOps project.")]
        string project)
    {
        try
        {
            var wikis = await devOpsService.GetWikisAsync(project);
            if (!wikis.Any())
                return $"No wikis found in project '{project}'.";

            var lines = wikis.Select(w =>
                $"- {w.Name} (ID: {w.Id})\n  Type: {w.Type}\n  URL: {w.Url}");

            return $"Found {wikis.Count} wikis:\n\n" + string.Join("\n\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error listing wikis: {ex.Message}";
        }
    }

    [McpServerTool]
    [Description("Gets the markdown contents of a specific Wiki page.")]
    public async Task<string> GetWikiPage(
        [Description("The name or ID of the Azure DevOps project.")]
        string project,
        [Description("The wiki identifier (ID or Name).")]
        string wikiIdentifier,
        [Description("The exact path of the wiki page (e.g. '/Home' or '/Architecture/Design').")]
        string path)
    {
        try
        {
            var page = await devOpsService.GetWikiPageAsync(project, wikiIdentifier, path);

            return $"""
                    Wiki Page: {page.Path}
                    Git Path: {page.GitItemPath}
                    URL: {page.Url}

                    --- Content ---
                    {page.Content}
                    """;
        }
        catch (Exception ex)
        {
            return $"Error getting wiki page '{path}' in wiki '{wikiIdentifier}': {ex.Message}";
        }
    }

    [McpServerTool]
    [Description("Creates a new Wiki page or updates an existing one.")]
    public async Task<string> CreateOrUpdateWikiPage(
        [Description("The name or ID of the Azure DevOps project.")]
        string project,
        [Description("The wiki identifier (ID or Name).")]
        string wikiIdentifier,
        [Description("The exact path of the wiki page (e.g. '/Home' or '/Architecture/Design').")]
        string path,
        [Description("The markdown content to write to the page.")]
        string content,
        [Description("The version (ETag) of the page if updating. Leave empty if creating a new page.")]
        string version = "")
    {
        try
        {
            var page = await devOpsService.CreateOrUpdateWikiPageAsync(project, wikiIdentifier, path, content, version);

            return $"""
                    Successfully created/updated Wiki Page: {page.Path}
                    Git Path: {page.GitItemPath}
                    URL: {page.Url}
                    """;
        }
        catch (Exception ex)
        {
            return $"Error saving wiki page '{path}' in wiki '{wikiIdentifier}': {ex.Message}";
        }
    }
}
