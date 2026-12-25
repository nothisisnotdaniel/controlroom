using System.Security.Cryptography;
using System.Text;

namespace ControlRoom.Server;

/// <summary><c>GET /api/changes</c>: cheap change fingerprints (<see cref="ChangeFingerprint"/>) the web app polls to
/// know when to fetch the board, the backlogs or the open story again. Read-only, no parameters; file metadata
/// only, never file content; per project also the <c>claims</c> fingerprint of its claim state
/// (<see cref="ClaimWatcher"/>, memory only, no git). The DI <see cref="ClaimWatcher"/> carries RoomKit's GitHub
/// backlog memory, so a GitHub project's <c>backlog</c> fingerprint changes when its read (version, failure or error)
/// does, without a job.py run or a look at its <c>backlog.md</c>. After RoomKit's project entries, in the same order,
/// comes one claims-only <c>factory</c> entry (<see cref="FactoryBacklog.Name"/>, last as in <c>/api/backlogs</c>):
/// its <c>claims</c> is <see cref="ChangeFingerprint.Claims"/> over the factory's claim state already in memory (no
/// git), and its <c>backlog</c> and <c>stories</c> are the fixed <see cref="FactoryBacklogPrint"/> and
/// <see cref="FactoryStoriesPrint"/>, so the counts, health and status refreshes never follow the factory backlog
/// (<c>docs/live-changes.md</c>).</summary>
internal static class ChangesEndpoint
{
    public const string Route = "/api/changes";

    /// <summary>The <c>factory</c> entry's constant <c>backlog</c> print: SHA-256 of a fixed text.</summary>
    public static readonly string FactoryBacklogPrint = Constant("factory\0backlog\0claims-only");

    /// <summary>The <c>factory</c> entry's constant <c>stories</c> print: SHA-256 of a fixed text.</summary>
    public static readonly string FactoryStoriesPrint = Constant("factory\0stories\0claims-only");

    public static void Map(WebApplication app)
    {
        app.MapMethods(Route, [HttpMethods.Get, HttpMethods.Head], (
            FactoryRoot root, BacklogWorktree worktree, ClaimWatcher claims, HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.Json(WithFactory(ChangeFingerprint.Build(root.Path, worktree, claims), claims));
        });
    }

    /// <summary>RoomKit's <paramref name="changes"/> with the same jobs print and project entries, in the same order,
    /// followed by the claims-only <c>factory</c> entry.</summary>
    internal static ChangesResponse WithFactory(ChangesResponse changes, ClaimWatcher claims)
    {
        Dictionary<string, ProjectChanges> projects = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, ProjectChanges> pair in changes.Projects)
        {
            projects[pair.Key] = pair.Value;
        }

        projects[FactoryBacklog.Name] = new ProjectChanges(
            FactoryBacklogPrint, FactoryStoriesPrint, ChangeFingerprint.Claims(claims.State(FactoryBacklog.Name)));
        return new ChangesResponse(changes.Jobs, projects);
    }

    private static string Constant(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
