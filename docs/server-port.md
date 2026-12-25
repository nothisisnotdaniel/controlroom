# Server port (#925)

The server listens on `127.0.0.1:8100` by default. For a check in a browser while the user's own ControlRoom keeps
8100 (for example a factory builder's check of a change), start a second one on a free loopback port with ASP.NET
Core's own `urls` setting:

```sh
dotnet run --project src/ControlRoom.Server -- --urls http://127.0.0.1:<free port> \
  --FactoryRoot <temp root> --TokenFile <temp folder>/access-token
```

Then open `http://127.0.0.1:<free port>/` and enter the token from that `--TokenFile` (never the user's own token
file). A free port: `python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1])'`.

## What is read
- `ServerUrls.Resolve` reads the key `urls` the way the host does: `ASPNETCORE_URLS` first, then the command line
  (`--urls v`, `--urls=v`, `/urls v`, any case), so `--urls` wins over `ASPNETCORE_URLS`. `DOTNET_URLS` is not read.
- No value, or an empty or whitespace one: the server runs as before, on `127.0.0.1:8100`.
- One allowed value sets RoomKit's `DefaultPort` (`ControlRoomApp.Options with { DefaultPort = <port> }`). Allowed is
  exactly `http://127.0.0.1:<port>` or `http://localhost:<port>` (any case, an optional trailing `/`), `<port>` 1 to
  65535 without a leading zero. `localhost` still listens on `127.0.0.1` only.
- Anything else stops the server before a host is built, with exit code 1 and the fixed text `ServerUrls.RefusedText`
  on stderr (it never repeats the value): `0.0.0.0`, `*`, `+`, `[::]`, `[::1]` (the server has no IPv6 listen and the
  Host check no IPv6 form), a LAN address or DNS name, `https`, no or a bad port, more than one address (`;`), a path,
  user info or surrounding spaces.
- `version` and `token` (as `args[0]`) ignore the setting: they open no port, so a bad value never stops them.

## What follows the port
RoomKit is unchanged: it listens on `127.0.0.1:<DefaultPort>` only (Kestrel's own `urls` and `Kestrel:Endpoints` stay
ignored; Kestrel logs one "Overriding address(es)" warning), and `HostCheck` allows `127.0.0.1:<port>` and
`localhost:<port>` of that port, so `Host: 127.0.0.1:8100` on another port gets `421 {"error":"bad_host"}`. The tailnet
name rules are the same. The launch agent, its plist and the updater never pass `--urls`, so the installed server
stays on 8100.

## Tests
`ServerUrlsTests` covers the parsing as pure theories. `ServerEndpointTests` builds hosts through
`ServerApp.Create(args, environmentUrls, error, onListen)` (the environment value as a seam; the two older overloads
pass none) without starting them. `RoomContext` is one value per process, so tests on a port other than 8100 are in
`ServerEndpointTests.OtherPort`, collection `OtherPortCollection` (`DisableParallelization = true`), and put
`ControlRoomApp.Options` back in a `finally`. `Program` reads the real `ASPNETCORE_URLS`, so a machine that sets it
would move `ServerFactory`'s in-memory hosts off 8100.
