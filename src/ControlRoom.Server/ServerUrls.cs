using System.Globalization;
using System.Text.RegularExpressions;

namespace ControlRoom.Server;

/// <summary>Reads ASP.NET Core's own <c>urls</c> setting (<c>--urls</c>, or <c>ASPNETCORE_URLS</c> when no
/// <c>--urls</c> is given) and turns one loopback address into the port the server listens on. The server still
/// listens on <c>127.0.0.1</c> only; any other value is refused before a host is built.</summary>
internal static partial class ServerUrls
{
    /// <summary>The host's config key for the listen addresses.</summary>
    public const string ConfigKey = "urls";

    /// <summary>The environment variable the host reads the same key from.</summary>
    public const string EnvironmentVariable = "ASPNETCORE_URLS";

    /// <summary>The fixed text written when the value is not one allowed address; it never holds the value.</summary>
    public const string RefusedText =
        "--urls and ASPNETCORE_URLS take one address, http://<loopback>:<port>, where <loopback> is 127.0.0.1 or "
        + "localhost and <port> is 1 to 65535.";

    /// <summary>Returns Control Room's options: unchanged when no value is set, with the given port as
    /// <see cref="RoomKitOptions.DefaultPort"/> for one allowed address, or <c>null</c> after writing
    /// <see cref="RefusedText"/> to <paramref name="error"/>. <paramref name="environmentValue"/> is the value of
    /// <see cref="EnvironmentVariable"/>; a <c>--urls</c> in <paramref name="args"/> wins over it.</summary>
    public static RoomKitOptions? Resolve(string[] args, string? environmentValue, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(error);
        Dictionary<string, string?> environment = new();
        if (environmentValue is not null)
        {
            environment[ConfigKey] = environmentValue;
        }

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(environment)
            .AddCommandLine(args)
            .Build();
        string? value = configuration[ConfigKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return ControlRoomApp.Options;
        }

        int? port = ParsePort(value);
        if (port is null)
        {
            error.WriteLine(RefusedText);
            return null;
        }

        return ControlRoomApp.Options with { DefaultPort = port.Value };
    }

    /// <summary>The port of exactly one <c>http://127.0.0.1:&lt;port&gt;</c> or <c>http://localhost:&lt;port&gt;</c>
    /// address (any case, optional trailing <c>/</c>, port 1 to 65535), else <c>null</c>.</summary>
    private static int? ParsePort(string value)
    {
        // Lower-case first and match ASCII only, so no Unicode case folding lets another host through.
        Match match = LoopbackAddress().Match(value.ToLowerInvariant());
        if (!match.Success)
        {
            return null;
        }

        int port = int.Parse(match.Groups["port"].Value, NumberStyles.None, CultureInfo.InvariantCulture);
        return port is >= 1 and <= 65535 ? port : null;
    }

    [GeneratedRegex(@"\Ahttp://(?:127\.0\.0\.1|localhost):(?<port>[1-9][0-9]{0,4})/?\z", RegexOptions.CultureInvariant)]
    private static partial Regex LoopbackAddress();
}
