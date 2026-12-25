using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ControlRoom.Server.Tests;

public sealed class ServerEndpointTests
{
    [Fact]
    public void Endpoint_IsLoopbackPort8100()
    {
        Assert.Equal(IPAddress.Loopback, ServerEndpoint.Address.Address);
        Assert.Equal(8100, ServerEndpoint.Address.Port);
    }

    [Fact]
    public async Task Kestrel_WithNoUrls_ListensOnlyOn8100_WhateverKestrelConfigSays()
    {
        using TempFactoryRoot root = new();
        using TempTokenFolder tokens = new();
        List<IPEndPoint?> listening = [];
        WebApplication? app = ServerApp.Create(
            [
                "--FactoryRoot", root.Path,
                "--TokenFile", tokens.TokenFile,
                "--Kestrel:Endpoints:Other:Url", "http://0.0.0.0:5998",
            ],
            null,
            TextWriter.Null,
            listen => listening.Add(listen.IPEndPoint));
        Assert.NotNull(app);
        await using WebApplication built = app;

        KestrelServerOptions options = built.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

        Assert.Equal([new IPEndPoint(IPAddress.Loopback, 8100)], listening);
        Assert.NotNull(options.ConfigurationLoader);
        Assert.Empty(options.ConfigurationLoader.Configuration.GetChildren());
    }

    [Theory]
    [InlineData("http://0.0.0.0:5999", null)]
    [InlineData(null, "http://0.0.0.0:5999")]
    [InlineData("http://192.168.1.20:5999", null)]
    [InlineData(null, "http://*:5999")]
    public void Kestrel_WithANonLoopbackUrl_IsRefusedBeforeAnyHostIsBuilt(string? urls, string? environment)
    {
        using TempFactoryRoot root = new();
        using TempTokenFolder tokens = new();
        StringWriter error = new();
        List<IPEndPoint?> listening = [];
        string[] args = urls is null
            ? ["--FactoryRoot", root.Path, "--TokenFile", tokens.TokenFile]
            : ["--FactoryRoot", root.Path, "--TokenFile", tokens.TokenFile, "--urls", urls];

        WebApplication? app = ServerApp.Create(args, environment, error, listen => listening.Add(listen.IPEndPoint));

        Assert.Null(app);
        Assert.Empty(listening);
        Assert.Equal(ServerUrls.RefusedText + Environment.NewLine, error.ToString());
        Assert.DoesNotContain("5999", error.ToString(), StringComparison.Ordinal);
        // Refused before the token step, so nothing was started.
        Assert.False(File.Exists(tokens.TokenFile));
        Assert.Equal(8100, ServerEndpoint.Port);
    }

    /// <summary>Hosts built on a port other than 8100. <c>RoomContext</c> is one value for the whole process, so these
    /// run alone (after every parallel collection) and put Control Room's own options back when done.</summary>
    [Collection(OtherPortCollection.Name)]
    public sealed class OtherPort
    {
        [Theory]
        [InlineData("http://127.0.0.1:5999", null, 5999)]
        [InlineData("http://localhost:6001", null, 6001)]
        [InlineData(null, "http://127.0.0.1:6002", 6002)]
        [InlineData(null, "http://LOCALHOST:6003/", 6003)]
        [InlineData("http://127.0.0.1:6004", "http://127.0.0.1:6005", 6004)]
        public async Task Kestrel_ListensOnlyOnLoopbackWithTheGivenPort(string? urls, string? environment, int port)
        {
            using TempFactoryRoot root = new();
            using TempTokenFolder tokens = new();
            List<IPEndPoint?> listening = [];
            List<string> args =
            [
                "--FactoryRoot", root.Path,
                "--TokenFile", tokens.TokenFile,
                "--Kestrel:Endpoints:Other:Url", "http://0.0.0.0:5998",
            ];
            if (urls is not null)
            {
                args.AddRange(["--urls", urls]);
            }

            try
            {
                WebApplication? app = ServerApp.Create(
                    [.. args], environment, TextWriter.Null, listen => listening.Add(listen.IPEndPoint));
                Assert.NotNull(app);
                await using WebApplication built = app;

                KestrelServerOptions options =
                    built.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

                Assert.Equal([new IPEndPoint(IPAddress.Loopback, port)], listening);
                Assert.NotNull(options.ConfigurationLoader);
                Assert.Empty(options.ConfigurationLoader.Configuration.GetChildren());
            }
            finally
            {
                RoomContext.Use(ControlRoomApp.Options, ControlRoomApp.Jobs);
            }
        }

        [Fact]
        public async Task HostCheck_FollowsTheGivenPort()
        {
            const int Port = 5999;
            using TempFactoryRoot root = new();
            using TempTokenFolder tokens = new();
            string[] args =
                ["--FactoryRoot", root.Path, "--TokenFile", tokens.TokenFile, "--urls", "http://127.0.0.1:" + Port];
            try
            {
                RoomKitOptions? options = ServerUrls.Resolve(args, null, TextWriter.Null);
                Assert.NotNull(options);
                // The same build as ServerApp.Create, on RoomKit's in-memory test seam, so no real port opens.
                WebApplication? app = RoomKitApp.Create(
                    args,
                    TextWriter.Null,
                    options,
                    ControlRoomApp.Map,
                    null,
                    new FactoryModule(ControlRoomApp.Jobs),
                    null,
                    builder => builder.WebHost.UseTestServer());
                Assert.NotNull(app);
                await using WebApplication built = app;
                await built.StartAsync(CancellationToken.None);
                using HttpClient client = built.GetTestClient();

                foreach (string host in new[] { "127.0.0.1:" + Port, "localhost:" + Port, "LOCALHOST:" + Port })
                {
                    using HttpResponseMessage allowed = await Send(client, host);
                    Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
                    using JsonDocument health = JsonDocument.Parse(await allowed.Content.ReadAsStringAsync());
                    Assert.True(health.RootElement.TryGetProperty("version", out _));
                }

                string[] otherHosts = ["127.0.0.1:8100", "localhost:8100", "127.0.0.1:5998", "0.0.0.0:" + Port];
                foreach (string host in otherHosts)
                {
                    using HttpResponseMessage refused = await Send(client, host);
                    Assert.Equal(HttpStatusCode.MisdirectedRequest, refused.StatusCode);
                    Assert.Equal("{\"error\":\"bad_host\"}", await refused.Content.ReadAsStringAsync());
                }

                await built.StopAsync(CancellationToken.None);
            }
            finally
            {
                RoomContext.Use(ControlRoomApp.Options, ControlRoomApp.Jobs);
            }
        }

        private static Task<HttpResponseMessage> Send(HttpClient client, string host)
        {
            HttpRequestMessage request = new(HttpMethod.Get, "http://" + host + "/health");
            request.Headers.Host = host;
            return client.SendAsync(request);
        }
    }
}

/// <summary>The tests that move <c>RoomContext</c> off port 8100; xUnit runs this collection on its own.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OtherPortCollection
{
    public const string Name = "Other port";
}
