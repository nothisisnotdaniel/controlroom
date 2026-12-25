using ControlRoom.Server;

// The version and token commands open no port, so a bad --urls or ASPNETCORE_URLS never stops them.
RoomKitOptions? options = args.Length > 0 && args[0] is "version" or "token"
    ? ControlRoomApp.Options
    : ServerUrls.Resolve(args, Environment.GetEnvironmentVariable(ServerUrls.EnvironmentVariable), Console.Error);
if (options is null)
{
    return 1;
}

return RoomKitApp.Run(args, options, ControlRoomApp.Map, new FactoryModule(ControlRoomApp.Jobs));
