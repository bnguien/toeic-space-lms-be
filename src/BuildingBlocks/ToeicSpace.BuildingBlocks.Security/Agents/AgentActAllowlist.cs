using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace ToeicSpace.BuildingBlocks.Security.Agents;

/// <summary>
/// The writes a delegated assistant token (scope agent.act) may perform, read from <c>AgentAccess:ActAllowlist</c>.
/// Each entry is <c>"METHOD route-template"</c>, the template exactly as the endpoint declares it
/// (e.g. <c>"POST api/v1/classes/{classId:guid}/assignments"</c>). Matching is on the selected endpoint's route
/// template, never on the raw path, so ids in the URL cannot widen it. DELETE entries are ignored.
/// </summary>
public sealed class AgentActAllowlist
{
    public const string ConfigurationKey = "AgentAccess:ActAllowlist";

    private readonly HashSet<string> _entries;

    public AgentActAllowlist(IEnumerable<string?> entries)
    {
        _entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (TryParse(entry, out var method, out var template) && !HttpMethods.IsDelete(method))
            {
                _entries.Add(Key(method, template));
            }
        }
    }

    public static AgentActAllowlist Empty { get; } = new([]);

    /// <summary>Normalised entries, <c>"METHOD template"</c>.</summary>
    public IReadOnlyCollection<string> Entries => _entries;

    public static AgentActAllowlist FromConfiguration(IConfiguration configuration)
        => new(configuration.GetSection(ConfigurationKey).Get<string?[]>() ?? []);

    /// <summary>True when the write is listed. GET/HEAD are not decided here; DELETE is always false.</summary>
    public bool IsAllowed(string method, string? routeTemplate)
        => !string.IsNullOrWhiteSpace(routeTemplate)
            && !HttpMethods.IsDelete(method)
            && _entries.Contains(Key(method, routeTemplate));

    private static bool TryParse(string? entry, out string method, out string template)
    {
        method = template = string.Empty;
        if (string.IsNullOrWhiteSpace(entry))
        {
            return false;
        }

        var parts = entry.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
        {
            return false;
        }

        method = parts[0];
        template = parts[1];
        return true;
    }

    private static string Key(string method, string template)
        => $"{method.Trim().ToUpperInvariant()} {template.Trim().TrimStart('/')}";
}
