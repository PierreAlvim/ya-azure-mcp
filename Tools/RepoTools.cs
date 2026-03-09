using System.ComponentModel;
using ModelContextProtocol.Server;
using YaAzureMcp.Services;

namespace YaAzureMcp.Tools;

public class RepoTools(AzureDevOpsService devOpsService)
{
    [McpServerTool]
    [Description(
        "Lists Git repositories. If project is provided, lists repos in that project. Otherwise, lists all repos in the organization.")]
    public async Task<string> ListRepositories(
        [Description("The name or ID of the Azure DevOps project (optional, if omitted lists across the org).")]
        string project = "")
    {
        try
        {
            var repos = await devOpsService.GetRepositoriesAsync(project);
            if (!repos.Any())
                return "No repositories found.";

            var lines = repos.Select(r =>
                $"- {r.Name} (ID: {r.Id})\n  Default Branch: {r.DefaultBranch}\n  URL: {r.WebUrl}");

            return $"Found {repos.Count} repositories:\n\n" + string.Join("\n\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error listing repositories: {ex.Message}";
        }
    }

    [McpServerTool]
    [Description(
        "Lists Pull Requests for a given repository by ID or Name. Use 'active', 'completed', 'abandoned', or 'all' for status.")]
    public async Task<string> ListPullRequests(
        [Description("The repository ID or name.")]
        string repositoryId,
        [Description("The PR status to filter by: 'active' (default), 'completed', 'abandoned', 'all'.")]
        string status = "active")
    {
        try
        {
            var prs = await devOpsService.GetPullRequestsAsync(repositoryId, status);
            if (!prs.Any())
                return $"No {status} pull requests found for repository '{repositoryId}'.";

            var lines = prs.Select(pr =>
                $"[{pr.Id}] {pr.Title} ({pr.Status})\n  Author: {pr.CreatedBy}\n  Target: {pr.SourceBranch} -> {pr.TargetBranch}\n  Created: {pr.CreationDate:yyyy-MM-dd}");

            return $"Found {prs.Count} pull requests:\n\n" + string.Join("\n\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error listing pull requests: {ex.Message}";
        }
    }

    [McpServerTool]
    [Description("Gets detailed information about a specific Pull Request including description and reviewers.")]
    public async Task<string> GetPullRequest(
        [Description("The repository ID or name where the PR lives.")]
        string repositoryId,
        [Description("The ID of the pull request to inspect.")]
        int pullRequestId)
    {
        try
        {
            var pr = await devOpsService.GetPullRequestAsync(repositoryId, pullRequestId);

            var reviewers = pr.Reviewers.Any()
                ? string.Join("\n  ", pr.Reviewers.Select(r => $"- {r.Name}: {GetVoteString(r.Vote)}"))
                : "  None";

            return $"""
                    PR #{pr.Id}: {pr.Title}
                    Status: {pr.Status} (Merge: {pr.MergeStatus})
                    Author: {pr.CreatedBy}
                    Target: {pr.SourceBranch} -> {pr.TargetBranch}
                    Created: {pr.CreationDate:yyyy-MM-dd HH:mm}
                    URL: {pr.Url}

                    Reviewers:
                    {reviewers}

                    Description:
                    {pr.Description ?? "(No description)"}
                    """;
        }
        catch (Exception ex)
        {
            return $"Error getting pull request {pullRequestId}: {ex.Message}";
        }
    }

    [McpServerTool]
    [Description("Lists recent commits for a repository. Optionally filter by branch name.")]
    public async Task<string> ListCommits(
        [Description("The repository ID or name.")]
        string repositoryId,
        [Description(
            "Optional. The name of the branch to filter by (e.g., 'main'). Leaves empty to get across all branches.")]
        string branch = "",
        [Description("Optional. Max number of commits to return. Default is 50.")]
        int top = 50)
    {
        try
        {
            var commits = await devOpsService.GetCommitsAsync(repositoryId, branch, top);
            if (!commits.Any())
                return $"No commits found for repository '{repositoryId}'.";

            var branchContext = string.IsNullOrEmpty(branch) ? "the repository" : $"branch '{branch}'";

            var lines = commits.Select(c =>
                $"- {c.CommitId[..8]} by {c.Author} on {c.Date:yyyy-MM-dd}: {c.Comment.Replace("\n", " ").Trim()}");

            return $"Found latest {commits.Count} commits in {branchContext}:\n\n" + string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error listing commits: {ex.Message}";
        }
    }

    [McpServerTool]
    [Description("Create a new Pull Request in a Git repository.")]
    public async Task<string> CreatePullRequest(
        [Description("The repository ID or name where the PR lives.")]
        string repositoryId,
        [Description("The name of the source branch (e.g. 'feature/my-cool-feature').")]
        string sourceBranch,
        [Description("The name of the target branch to merge into (e.g. 'main').")]
        string targetBranch,
        [Description("The title of the Pull Request.")]
        string title,
        [Description("The description of the Pull Request (optional).")]
        string description = "")
    {
        try
        {
            var pr = await devOpsService.CreatePullRequestAsync(repositoryId, sourceBranch, targetBranch, title,
                description);

            return $"""
                    Successfully created Pull Request #{pr.Id}: {pr.Title}
                    Source: {pr.SourceBranch} -> Target: {pr.TargetBranch}
                    Status: {pr.Status}
                    URL: {pr.Url}
                    """;
        }
        catch (Exception ex)
        {
            return $"Error creating Pull Request in '{repositoryId}': {ex.Message}";
        }
    }

    private static string GetVoteString(short vote) => vote switch
    {
        10 => "Approved",
        5 => "Approved with suggestions",
        0 => "No response",
        -5 => "Waiting for author",
        -10 => "Rejected",
        _ => vote.ToString()
    };
}
