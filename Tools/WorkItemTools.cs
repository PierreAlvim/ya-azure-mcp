using System.ComponentModel;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Server;
using YaAzureMcp.Services;

namespace YaAzureMcp.Tools;

/// <summary>
/// MCP tools for searching and managing Azure DevOps work items.
/// </summary>
internal class WorkItemTools(AzureDevOpsService azdo)
{
    /// <summary>
    /// Wraps an async tool operation with uniform error handling.
    /// All MCP tool methods return strings, so errors become user-friendly messages.
    /// </summary>
    private static async Task<string> SafeExecuteAsync(string operationName, Func<Task<string>> action)
    {
        try
        {
            return await action();
        }
        catch (JsonException)
        {
            return $"Error in {operationName}: Invalid JSON input. Please provide valid JSON.";
        }
        catch (Exception ex)
        {
            return $"Error in {operationName}: {ex.Message}";
        }
    }

    [McpServerTool]
    [Description(
        """
        Search Azure DevOps work items using a WIQL (Work Item Query Language) query.
        Returns up to 50 matching work items with key fields.
        Example WIQL: SELECT [System.Id], [System.Title], [System.State]
        FROM WorkItems WHERE [System.TeamProject] = 'MyProject'
        AND [System.State] <> 'Closed' ORDER BY [System.ChangedDate] DESC
        """)]
    public Task<string> SearchWorkItems(
        [Description(
            """
            A WIQL query string. Must be a valid SELECT ... FROM WorkItems WHERE ... query.
            Common fields: System.Id, System.Title, System.State, System.AssignedTo,
            System.WorkItemType, System.AreaPath, System.IterationPath, System.Tags.
            """)]
        string wiql) => SafeExecuteAsync("SearchWorkItems", async () =>
    {
        var results = await azdo.SearchWorkItemsAsync(wiql);

        if (results.Count == 0)
            return "No work items found matching the query.";

        var sb = new StringBuilder();

        foreach (var wi in results)
        {
            sb.AppendLine($"""
                           #{wi.Id} [{wi.WorkItemType}] {wi.Title}
                           State: {wi.State} | Assigned To: {(string.IsNullOrEmpty(wi.AssignedTo) ? "Unassigned" : wi.AssignedTo)}
                           Area: {wi.AreaPath} | Iteration: {wi.IterationPath}
                           Tags: {wi.Tags}
                           """);
        }

        return $"""
                    Found {results.Count} work item(s):
                    {sb}
                """;
    });

    [McpServerTool]
    [Description(
        """
        Get detailed information about a single Azure DevOps work item by its ID.
        Returns all key fields including description, acceptance criteria, board column, and more.
        """)]
    public Task<string> GetWorkItem(
        [Description("The numeric ID of the work item to retrieve.")]
        int id) => SafeExecuteAsync($"GetWorkItem #{id}", async () =>
    {
        var wi = await azdo.GetWorkItemAsync(id);

        var assignedTo = string.IsNullOrEmpty(wi.AssignedTo) ? "Unassigned" : wi.AssignedTo;

        return $"""
                Work Item #{wi.Id}: {wi.Title}
                Type:              {wi.WorkItemType}
                State:             {wi.State}
                Reason:            {wi.Reason}
                Assigned To:       {assignedTo}
                Area Path:         {wi.AreaPath}
                Iteration Path:    {wi.IterationPath}
                Priority:          {wi.Priority}
                Board Column:      {wi.BoardColumn}
                Board Column Done: {wi.BoardColumnDone}
                Tags:              {wi.Tags}
                Created:           {wi.CreatedDate}
                Last Changed:      {wi.ChangedDate}
                URL:               {wi.Url}

                Description:
                {wi.Description}

                Acceptance Criteria:
                {wi.AcceptanceCriteria}
                """;
    });

    [McpServerTool]
    [Description(
        """
        Update fields on an Azure DevOps work item.
        You can update one or more fields at a time.
        Common updatable fields: System.Title, System.State, System.AssignedTo,
        System.AreaPath, System.IterationPath, System.Tags, System.Description,
        Microsoft.VSTS.Common.Priority.
        """)]
    public Task<string> UpdateWorkItem(
        [Description("The numeric ID of the work item to update.")]
        int id,
        [Description(
            """
            A JSON object mapping field reference names to their new values.
            Example: {"System.State": "Active", "System.AssignedTo": "user@example.com"}
            """)]
        string fieldsJson) => SafeExecuteAsync($"UpdateWorkItem #{id}", async () =>
    {
        var fields = JsonSerializer.Deserialize<Dictionary<string, string>>(fieldsJson);

        if (fields == null || fields.Count == 0)
            return "Error: No fields provided. Please provide a JSON object with field names and values.";

        var updated = await azdo.UpdateWorkItemFieldsAsync(id, fields);
        var assignedTo = string.IsNullOrEmpty(updated.AssignedTo) ? "Unassigned" : updated.AssignedTo;

        return $"""
                Successfully updated work item #{updated.Id}:
                Title:       {updated.Title}
                State:       {updated.State}
                Assigned To: {assignedTo}
                Area Path:   {updated.AreaPath}
                Tags:        {updated.Tags}
                """;
    });

    [McpServerTool]
    [Description("Create a new Azure DevOps work item.")]
    public Task<string> CreateWorkItem(
        [Description("The Azure DevOps project name.")]
        string project,
        [Description("The type of work item (e.g., 'Bug', 'User Story', 'Task').")]
        string type,
        [Description("The title of the new work item.")]
        string title,
        [Description("The description of the new work item (optional).")]
        string description = "") => SafeExecuteAsync($"CreateWorkItem '{title}'", async () =>
    {
        var wi = await azdo.CreateWorkItemAsync(project, type, title, description);
        var assignedTo = string.IsNullOrEmpty(wi.AssignedTo) ? "Unassigned" : wi.AssignedTo;

        return $"""
                Successfully created {wi.WorkItemType} #{wi.Id}:
                Title:       {wi.Title}
                State:       {wi.State}
                Assigned To: {assignedTo}
                URL:         {wi.Url}
                """;
    });
}
