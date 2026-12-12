namespace ControlRoom.Server;

/// <summary><c>GET /api/changes</c>: cheap change fingerprints (<see cref="ChangeFingerprint"/>) the web app polls to
/// know when to fetch the board, the backlogs or the open story again. Read-only, no parameters; file metadata
/// only, never file content; per project also the <c>claims</c> fingerprint of its claim state
/// (<see cref="ClaimWatcher"/>, memory only, no git). The DI <see cref="ClaimWatcher"/> carries RoomKit's GitHub
/// backlog memory, so a GitHub project's <c>backlog</c> fingerprint changes when its read (version, failure or error)
/// does, without a job.py run or a look at its <c>backlog.md</c>.</summary>
internal static class ChangesEndpoint
{
    public const string Route = "/api/changes";

    public static void Map(WebApplication app)
    {
        app.MapMethods(Route, [HttpMethods.Get, HttpMethods.Head], (
            FactoryRoot root, BacklogWorktree worktree, ClaimWatcher claims, HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.Json(ChangeFingerprint.Build(root.Path, worktree, claims));
        });
    }
}
