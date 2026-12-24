namespace ControlRoom.Server;

/// <summary>The <c>GET /api/usage</c> response: the last plan usage report or <c>null</c>.</summary>
internal sealed record UsageResponse(PlanUsage? Usage);

/// <summary><c>GET|HEAD /api/usage</c>: the last plan usage report PRWatch saved (<see cref="PlanUsageReader"/>),
/// its age from the injected <see cref="TimeProvider"/>. Read-only, <c>no-store</c>, behind the token gate; any query
/// parameter gives <c>400 {"error":"invalid"}</c>. No report gives <c>200 {"usage":null}</c>; a refused or broken file,
/// or any other failure, gives the fixed <c>502 {"error":"usage_failed"}</c>. No path, exception or file text is sent
/// or logged. The answer is built from typed records, never passed through.</summary>
internal static class UsageEndpoint
{
    public const string Route = "/api/usage";

    public const string InvalidBody = "{\"error\":\"invalid\"}";

    public const string FailedBody = "{\"error\":\"usage_failed\"}";

    public static void Map(WebApplication app)
    {
        app.MapMethods(Route, [HttpMethods.Get, HttpMethods.Head], (
            IConfiguration config, TimeProvider time, HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (context.Request.Query.Count > 0)
            {
                return Results.Content(InvalidBody, "application/json", statusCode: StatusCodes.Status400BadRequest);
            }

            try
            {
                PlanUsageRead read = PlanUsageReader.Read(
                    PlanUsageReader.FilePath(config[PlanUsageReader.ConfigKey]), time.GetUtcNow());
                return read.Failed
                    ? Results.Content(FailedBody, "application/json", statusCode: StatusCodes.Status502BadGateway)
                    : Results.Json(new UsageResponse(read.Usage));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return Results.Content(FailedBody, "application/json", statusCode: StatusCodes.Status502BadGateway);
            }
        });
    }
}
