using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace ControlRoom.Server;

/// <summary>Builds Control Room on <see cref="RoomKitApp"/> with <see cref="ControlRoomApp"/>'s values and
/// endpoints.</summary>
internal static class ServerApp
{
    /// <summary>Builds the app, or returns <c>null</c> after writing a fixed error text (see
    /// <see cref="RoomKitApp.Create"/> and <see cref="ServerUrls.Resolve"/>). Only a <c>--urls</c> in
    /// <paramref name="args"/> sets the port; <c>ASPNETCORE_URLS</c> is not read.</summary>
    public static WebApplication? Create(string[] args, TextWriter error) => Create(args, null, error, null);

    /// <summary>As <see cref="Create(string[], TextWriter)"/>; <paramref name="onListen"/> is a test seam called for
    /// every endpoint Kestrel listens on, <c>null</c> in production.</summary>
    internal static WebApplication? Create(string[] args, TextWriter error, Action<ListenOptions>? onListen) =>
        Create(args, null, error, onListen);

    /// <summary>As <see cref="Create(string[], TextWriter, Action{ListenOptions}?)"/>;
    /// <paramref name="environmentUrls"/> is a test seam for the value of <c>ASPNETCORE_URLS</c>, resolved with <paramref name="args"/> through
    /// <see cref="ServerUrls.Resolve"/> as <c>Program</c> does.</summary>
    internal static WebApplication? Create(
        string[] args, string? environmentUrls, TextWriter error, Action<ListenOptions>? onListen)
    {
        RoomKitOptions? options = ServerUrls.Resolve(args, environmentUrls, error);
        if (options is null)
        {
            return null;
        }

        return RoomKitApp.Create(
            args, error, options, ControlRoomApp.Map, onListen, new FactoryModule(ControlRoomApp.Jobs));
    }
}
