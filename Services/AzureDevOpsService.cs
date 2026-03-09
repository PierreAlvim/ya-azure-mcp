using Microsoft.Extensions.Configuration;
using Microsoft.TeamFoundation.SourceControl.WebApi;
using Microsoft.TeamFoundation.Wiki.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;
using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;
using Microsoft.VisualStudio.Services.WebApi.Patch;
using Microsoft.VisualStudio.Services.WebApi.Patch.Json;

namespace YaAzureMcp.Services;

/// <summary>
/// Service that wraps the Azure DevOps Work Item Tracking and Git HTTP clients.
/// Reads AZDO_ORG_URL and AZDO_PAT from configuration (environment variables or command-line arguments).
/// </summary>
public sealed class AzureDevOpsService : IDisposable
{
    private readonly WorkItemTrackingHttpClient _witClient;
    private readonly GitHttpClient _gitClient;
    private readonly WikiHttpClient _wikiClient;
    private readonly VssConnection _connection;

    public AzureDevOpsService(IConfiguration config)
    {
        var orgUrl = config["AZDO_ORG_URL"]
                     ?? throw new InvalidOperationException(
                         "Configuration for AZDO_ORG_URL is not set. " +
                         "Set it via environment variable or command-line argument (e.g. --AZDO_ORG_URL <url>).");

        var pat = config["AZDO_PAT"]
                  ?? throw new InvalidOperationException(
                      "Configuration for AZDO_PAT is not set. " +
                      "Set it via environment variable or command-line argument (e.g. --AZDO_PAT <pat>).");

        var credentials = new VssBasicCredential(string.Empty, pat);
        _connection = new VssConnection(new Uri(orgUrl), credentials);

        _witClient = _connection.GetClient<WorkItemTrackingHttpClient>();
        _gitClient = _connection.GetClient<GitHttpClient>();
        _wikiClient = _connection.GetClient<WikiHttpClient>();
    }

    // --- Work Items API ---

    /// <summary>
    /// Executes a WIQL query and returns matching work items with key fields.
    /// </summary>
    public async Task<List<WorkItemSummary>> SearchWorkItemsAsync(string wiql)
    {
        var query = new Wiql { Query = wiql };
        var result = await _witClient.QueryByWiqlAsync(query);

        if (result.WorkItems == null || !result.WorkItems.Any())
            return new List<WorkItemSummary>();

        // Fetch work item details (API supports max 200 per batch)
        var ids = result.WorkItems.Select(wi => wi.Id).Take(50).ToArray();
        var fields = new[]
        {
            "System.Id",
            "System.Title",
            "System.State",
            "System.AssignedTo",
            "System.WorkItemType",
            "System.AreaPath",
            "System.IterationPath",
            "System.Tags",
            "System.CreatedDate",
            "System.ChangedDate"
        };

        var workItems = await _witClient.GetWorkItemsAsync(ids, fields);

        return workItems.Select(wi => new WorkItemSummary
        {
            Id = wi.Id ?? 0,
            Title = GetField(wi, "System.Title"),
            State = GetField(wi, "System.State"),
            AssignedTo = GetIdentityField(wi, "System.AssignedTo"),
            WorkItemType = GetField(wi, "System.WorkItemType"),
            AreaPath = GetField(wi, "System.AreaPath"),
            IterationPath = GetField(wi, "System.IterationPath"),
            Tags = GetField(wi, "System.Tags"),
        }).ToList();
    }

    /// <summary>
    /// Gets a single work item by ID with all fields.
    /// </summary>
    public async Task<WorkItemDetail> GetWorkItemAsync(int id)
    {
        var wi = await _witClient.GetWorkItemAsync(id, expand: WorkItemExpand.All);

        return new WorkItemDetail
        {
            Id = wi.Id ?? 0,
            Title = GetField(wi, "System.Title"),
            State = GetField(wi, "System.State"),
            AssignedTo = GetIdentityField(wi, "System.AssignedTo"),
            WorkItemType = GetField(wi, "System.WorkItemType"),
            AreaPath = GetField(wi, "System.AreaPath"),
            IterationPath = GetField(wi, "System.IterationPath"),
            Tags = GetField(wi, "System.Tags"),
            Description = GetField(wi, "System.Description"),
            AcceptanceCriteria = GetField(wi, "Microsoft.VSTS.Common.AcceptanceCriteria"),
            Priority = GetField(wi, "Microsoft.VSTS.Common.Priority"),
            Reason = GetField(wi, "System.Reason"),
            CreatedDate = GetField(wi, "System.CreatedDate"),
            ChangedDate = GetField(wi, "System.ChangedDate"),
            BoardColumn = GetField(wi, "System.BoardColumn"),
            BoardColumnDone = GetField(wi, "System.BoardColumnDone"),
            Url = wi.Url ?? string.Empty,
        };
    }

    /// <summary>
    /// Updates one or more fields on a work item using a JSON patch document.
    /// </summary>
    public async Task<WorkItemDetail> UpdateWorkItemFieldsAsync(int id, Dictionary<string, string> fields)
    {
        var patchDocument = new JsonPatchDocument();

        foreach (var (fieldPath, value) in fields)
        {
            // Ensure the field path starts with /fields/
            var path = fieldPath.StartsWith("/fields/")
                ? fieldPath
                : $"/fields/{fieldPath}";

            patchDocument.Add(new JsonPatchOperation
            {
                Operation = Operation.Replace,
                Path = path,
                Value = value
            });
        }

        var wi = await _witClient.UpdateWorkItemAsync(patchDocument, id);

        return new WorkItemDetail
        {
            Id = wi.Id ?? 0,
            Title = GetField(wi, "System.Title"),
            State = GetField(wi, "System.State"),
            AssignedTo = GetIdentityField(wi, "System.AssignedTo"),
            WorkItemType = GetField(wi, "System.WorkItemType"),
            AreaPath = GetField(wi, "System.AreaPath"),
            IterationPath = GetField(wi, "System.IterationPath"),
            Tags = GetField(wi, "System.Tags"),
            Description = GetField(wi, "System.Description"),
            AcceptanceCriteria = GetField(wi, "Microsoft.VSTS.Common.AcceptanceCriteria"),
            Priority = GetField(wi, "Microsoft.VSTS.Common.Priority"),
            Reason = GetField(wi, "System.Reason"),
            CreatedDate = GetField(wi, "System.CreatedDate"),
            ChangedDate = GetField(wi, "System.ChangedDate"),
            BoardColumn = GetField(wi, "System.BoardColumn"),
            BoardColumnDone = GetField(wi, "System.BoardColumnDone"),
            Url = wi.Url ?? string.Empty,
        };
    }

    /// <summary>
    /// Creates a new work item.
    /// </summary>
    public async Task<WorkItemDetail> CreateWorkItemAsync(string project, string type, string title, string description)
    {
        var patchDocument = new JsonPatchDocument
        {
            new JsonPatchOperation
            {
                Operation = Operation.Add,
                Path = "/fields/System.Title",
                Value = title
            }
        };

        if (!string.IsNullOrWhiteSpace(description))
        {
            patchDocument.Add(new JsonPatchOperation
            {
                Operation = Operation.Add,
                Path = "/fields/System.Description",
                Value = description
            });
        }

        var wi = await _witClient.CreateWorkItemAsync(patchDocument, project, type);

        return new WorkItemDetail
        {
            Id = wi.Id ?? 0,
            Title = GetField(wi, "System.Title"),
            State = GetField(wi, "System.State"),
            AssignedTo = GetIdentityField(wi, "System.AssignedTo"),
            WorkItemType = GetField(wi, "System.WorkItemType"),
            AreaPath = GetField(wi, "System.AreaPath"),
            IterationPath = GetField(wi, "System.IterationPath"),
            Tags = GetField(wi, "System.Tags"),
            Description = GetField(wi, "System.Description"),
            AcceptanceCriteria = GetField(wi, "Microsoft.VSTS.Common.AcceptanceCriteria"),
            Priority = GetField(wi, "Microsoft.VSTS.Common.Priority"),
            Reason = GetField(wi, "System.Reason"),
            CreatedDate = GetField(wi, "System.CreatedDate"),
            ChangedDate = GetField(wi, "System.ChangedDate"),
            BoardColumn = GetField(wi, "System.BoardColumn"),
            BoardColumnDone = GetField(wi, "System.BoardColumnDone"),
            Url = wi.Url ?? string.Empty,
        };
    }

    private static string GetField(WorkItem wi, string fieldName)
    {
        if (wi.Fields != null && wi.Fields.TryGetValue(fieldName, out var value) && value != null)
            return value.ToString() ?? string.Empty;
        return string.Empty;
    }

    private static string GetIdentityField(WorkItem wi, string fieldName)
    {
        if (wi.Fields != null && wi.Fields.TryGetValue(fieldName, out var value) && value != null)
        {
            if (value is IdentityRef identity)
                return identity.DisplayName ?? identity.UniqueName ?? string.Empty;
            return value.ToString() ?? string.Empty;
        }

        return string.Empty;
    }

    // --- Repos and PRs API ---

    public async Task<List<RepositorySummary>> GetRepositoriesAsync(string project)
    {
        var repos = await _gitClient.GetRepositoriesAsync(project);
        return repos.Select(r => new RepositorySummary
        {
            Id = r.Id.ToString(),
            Name = r.Name,
            DefaultBranch = r.DefaultBranch,
            WebUrl = r.WebUrl
        }).ToList();
    }

    public async Task<List<PullRequestSummary>> GetPullRequestsAsync(string repositoryId, string status)
    {
        PullRequestStatus? prStatus = status.ToLower() switch
        {
            "active" => PullRequestStatus.Active,
            "completed" => PullRequestStatus.Completed,
            "abandoned" => PullRequestStatus.Abandoned,
            "all" => PullRequestStatus.All,
            _ => PullRequestStatus.Active
        };

        var searchCriteria = new GitPullRequestSearchCriteria { Status = prStatus };
        var prs = await _gitClient.GetPullRequestsAsync(repositoryId, searchCriteria);

        return prs.Select(pr => new PullRequestSummary
        {
            Id = pr.PullRequestId,
            Title = pr.Title,
            Status = pr.Status.ToString(),
            CreatedBy = pr.CreatedBy?.DisplayName ?? "Unknown",
            SourceBranch = pr.SourceRefName?.Replace("refs/heads/", ""),
            TargetBranch = pr.TargetRefName?.Replace("refs/heads/", ""),
            CreationDate = pr.CreationDate
        }).ToList();
    }

    public async Task<PullRequestDetail> GetPullRequestAsync(string repositoryId, int pullRequestId)
    {
        var pr = await _gitClient.GetPullRequestAsync(repositoryId, pullRequestId);

        return new PullRequestDetail
        {
            Id = pr.PullRequestId,
            Title = pr.Title,
            Description = pr.Description,
            Status = pr.Status.ToString(),
            CreatedBy = pr.CreatedBy?.DisplayName ?? "Unknown",
            SourceBranch = pr.SourceRefName?.Replace("refs/heads/", ""),
            TargetBranch = pr.TargetRefName?.Replace("refs/heads/", ""),
            CreationDate = pr.CreationDate,
            MergeStatus = pr.MergeStatus.ToString(),
            Reviewers = pr.Reviewers?.Select(r => new ReviewerSummary
            {
                Name = r.DisplayName,
                Vote = r.Vote
            }).ToList() ?? new List<ReviewerSummary>(),
            Url = pr.Url
        };
    }

    public async Task<List<CommitSummary>> GetCommitsAsync(string repositoryId, string branch, int top = 50)
    {
        var searchCriteria = new GitQueryCommitsCriteria();
        if (!string.IsNullOrWhiteSpace(branch))
        {
            searchCriteria.ItemVersion = new GitVersionDescriptor
            {
                VersionType = GitVersionType.Branch,
                Version = branch
            };
        }

        var commits = await _gitClient.GetCommitsAsync(repositoryId, searchCriteria, top: top);

        return commits.Select(c => new CommitSummary
        {
            CommitId = c.CommitId,
            Comment = c.Comment,
            Author = c.Author?.Name ?? "Unknown",
            Date = c.Author?.Date ?? default,
            Url = c.Url
        }).ToList();
    }

    public async Task<PullRequestDetail> CreatePullRequestAsync(string repositoryId, string sourceBranch,
        string targetBranch, string title, string description)
    {
        var prToCreate = new GitPullRequest
        {
            Title = title,
            Description = description,
            SourceRefName = sourceBranch.StartsWith("refs/heads/") ? sourceBranch : $"refs/heads/{sourceBranch}",
            TargetRefName = targetBranch.StartsWith("refs/heads/") ? targetBranch : $"refs/heads/{targetBranch}"
        };

        var pr = await _gitClient.CreatePullRequestAsync(prToCreate, repositoryId);

        return new PullRequestDetail
        {
            Id = pr.PullRequestId,
            Title = pr.Title,
            Description = pr.Description,
            Status = pr.Status.ToString(),
            CreatedBy = pr.CreatedBy?.DisplayName ?? "Unknown",
            SourceBranch = pr.SourceRefName?.Replace("refs/heads/", ""),
            TargetBranch = pr.TargetRefName?.Replace("refs/heads/", ""),
            CreationDate = pr.CreationDate,
            MergeStatus = pr.MergeStatus.ToString(),
            Reviewers = pr.Reviewers?.Select(r => new ReviewerSummary
            {
                Name = r.DisplayName,
                Vote = r.Vote
            }).ToList() ?? new List<ReviewerSummary>(),
            Url = pr.Url
        };
    }

    // --- Wiki API ---

    public async Task<List<WikiSummary>> GetWikisAsync(string project)
    {
        var wikis = await _wikiClient.GetAllWikisAsync(project);

        return wikis.Select(w => new WikiSummary
        {
            Id = w.Id.ToString(),
            Name = w.Name,
            Type = w.Type.ToString(),
            Url = w.Url
        }).ToList();
    }

    public async Task<WikiPageDetail> GetWikiPageAsync(string project, string wikiIdentifier, string path)
    {
        var page = await _wikiClient.GetPageAsync(project, wikiIdentifier, path, includeContent: true);

        return new WikiPageDetail
        {
            Path = page.Page.Path,
            Content = page.Page.Content,
            Url = page.Page.Url,
            GitItemPath = page.Page.GitItemPath
        };
    }

    public async Task<WikiPageDetail> CreateOrUpdateWikiPageAsync(string project, string wikiIdentifier, string path,
        string content, string version = "")
    {
        var parameters = new WikiPageCreateOrUpdateParameters
        {
            Content = content
        };

        var page = await _wikiClient.CreateOrUpdatePageAsync(parameters, project, wikiIdentifier, path, version);

        return new WikiPageDetail
        {
            Path = page.Page.Path,
            Content = page.Page.Content,
            Url = page.Page.Url,
            GitItemPath = page.Page.GitItemPath
        };
    }

    public void Dispose()
    {
        _witClient.Dispose();
        _gitClient.Dispose();
        _wikiClient.Dispose();
        _connection.Dispose();
    }
}

// --- DTOs ---

/// <summary>
/// Lightweight work item summary returned from search results.
/// </summary>
public class WorkItemSummary
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string AssignedTo { get; set; } = string.Empty;
    public string WorkItemType { get; set; } = string.Empty;
    public string AreaPath { get; set; } = string.Empty;
    public string IterationPath { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
}

/// <summary>
/// Detailed work item representation with all relevant fields.
/// </summary>
public class WorkItemDetail : WorkItemSummary
{
    public string Description { get; set; } = string.Empty;
    public string AcceptanceCriteria { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string CreatedDate { get; set; } = string.Empty;
    public string ChangedDate { get; set; } = string.Empty;
    public string BoardColumn { get; set; } = string.Empty;
    public string BoardColumnDone { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

public class RepositorySummary
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DefaultBranch { get; set; } = string.Empty;
    public string WebUrl { get; set; } = string.Empty;
}

public class PullRequestSummary
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public string? SourceBranch { get; set; }
    public string? TargetBranch { get; set; }
    public DateTime CreationDate { get; set; }
}

public class PullRequestDetail : PullRequestSummary
{
    public string Description { get; set; } = string.Empty;
    public string MergeStatus { get; set; } = string.Empty;
    public List<ReviewerSummary> Reviewers { get; set; } = new();
    public string Url { get; set; } = string.Empty;
}

public class ReviewerSummary
{
    public string Name { get; set; } = string.Empty;
    public short Vote { get; set; }
}

public class CommitSummary
{
    public string CommitId { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string Url { get; set; } = string.Empty;
}

public class WikiSummary
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

public class WikiPageDetail
{
    public string Path { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string GitItemPath { get; set; } = string.Empty;
}
