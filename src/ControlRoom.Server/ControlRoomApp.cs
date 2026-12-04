using System.Reflection;

namespace ControlRoom.Server;

/// <summary>Control Room's values for RoomKit: names, port, release repository, capture note, version and the
/// <c>state.json</c> job format.</summary>
internal static class ControlRoomApp
{
    /// <summary>The app's options. The version is this assembly's informational version (<c>dev</c> without
    /// <c>-p:Version</c>), never RoomKit's.</summary>
    public static RoomKitOptions Options { get; } = new()
    {
        AppName = "Control Room",
        ShortName = "ControlRoom",
        DataFolderName = "ControlRoom",
        SolutionFileName = "ControlRoom.slnx",
        DefaultPort = 8100,
        ReleaseRepository = "nothisisnotdaniel/controlroom",
        CaptureNote = "Draft from ControlRoom",
        InformationalVersion = typeof(ControlRoomApp).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
    };

    /// <summary>The factory's job format.</summary>
    public static IJobFormat Jobs { get; } = new StateJsonJobFormat();

    /// <summary>Maps Control Room's own endpoints: project status, releases, board, changes, job, job act and
    /// week.</summary>
    public static void Map(RoomRoutes routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        ProjectStatusEndpoint.Map(routes.App);
        ReleasesEndpoint.Map(routes.App);
        BoardEndpoint.Map(routes.App);
        ChangesEndpoint.Map(routes.App);
        JobEndpoint.Map(routes.App);
        JobActEndpoint.Map(routes);
        WeekEndpoint.Map(routes.App);
    }

    /// <summary>Adds Control Room's own services before the host is built: the <see cref="IWeekRunner"/> that runs
    /// <c>job.py week</c> with the program from config key <see cref="WeekRunner.ConfigKey"/> (never a
    /// request).</summary>
    public static void AddServices(RoomServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Services.AddSingleton<IWeekRunner>(provider => new WeekRunner(
            provider.GetRequiredService<FactoryRoot>().Path,
            provider.GetRequiredService<IConfiguration>()[WeekRunner.ConfigKey]));
    }
}
