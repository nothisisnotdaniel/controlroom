# Running the server

How to start the server by hand and its start options.
Moved word for word from the Stack part of `CLAUDE.md` (#238).
Starting it at login is in `docs/scripts.md`.

Run: `dotnet run --project src/ControlRoom.Server` (listens on `127.0.0.1:8100` only; the factory root is the
parent of the folder holding `ControlRoom.slnx`, or `--FactoryRoot <path>`).
Browser check on a free port (8100 is the user's): `dotnet run --project src/ControlRoom.Server -- --urls
http://127.0.0.1:<free port> --FactoryRoot <temp root> --TokenFile <temp folder>/access-token`, then open that
port; only one `http://127.0.0.1|localhost:<port>` is accepted (`docs/server-port.md`).
`--PushSubject <mailto:…>` sets the VAPID `sub` (default `mailto:controlroom@localhost`).
`--TailnetHost <mac>.<tailnet>.ts.net` is needed before the iPhone works through Tailscale.
