namespace ControlRoom.Server.Tests;

/// <summary><see cref="ServerUrls"/> as pure functions of the arguments and the <c>ASPNETCORE_URLS</c> value: one
/// loopback address sets the port, no value keeps 8100, anything else is refused with a fixed text. No host is
/// built.</summary>
public sealed class ServerUrlsTests
{
    public static TheoryData<string> Refused =>
    [
        "http://0.0.0.0:5999",
        "http://*:5999",
        "http://+:5999",
        "http://[::]:5999",
        "http://[::1]:5999",
        "http://192.168.1.20:5999",
        "http://10.0.0.5:5999",
        "http://example.com:5999",
        "http://mac.tail1234.ts.net:5999",
        "https://127.0.0.1:5999",
        "https://localhost:5999",
        "http://127.0.0.1",
        "http://localhost",
        "http://127.0.0.1:",
        "http://127.0.0.1:0",
        "http://127.0.0.1:65536",
        "http://127.0.0.1:99999",
        "http://127.0.0.1:05999",
        "http://127.0.0.1:5999;http://127.0.0.1:5998",
        "http://127.0.0.1:5999;http://0.0.0.0:5998",
        "http://127.0.0.1:5999/board",
        "http://127.0.0.1:5999//",
        "http://127.1:5999",
        "http://user@127.0.0.1:5999",
        "127.0.0.1:5999",
        "localhost:5999",
        " http://127.0.0.1:5999",
        "http://localhoſt:5999",
        "5999",
    ];

    [Theory]
    [InlineData("http://127.0.0.1:5999", 5999)]
    [InlineData("http://localhost:5999", 5999)]
    [InlineData("HTTP://LOCALHOST:5999", 5999)]
    [InlineData("http://LocalHost:5999/", 5999)]
    [InlineData("http://127.0.0.1:1", 1)]
    [InlineData("http://127.0.0.1:65535", 65535)]
    [InlineData("http://127.0.0.1:8100", 8100)]
    public void UrlsArgument_SetsTheGivenPort(string value, int port)
    {
        foreach (string[] args in new[]
        {
            new[] { "--urls", value },
            new[] { "--urls=" + value },
            new[] { "--URLS", value },
            new[] { "/urls", value },
            new[] { "--FactoryRoot", "/tmp/root", "--Urls", value, "--TokenFile", "/tmp/token" },
        })
        {
            StringWriter error = new();

            RoomKitOptions? options = ServerUrls.Resolve(args, null, error);

            Assert.NotNull(options);
            Assert.Equal(ControlRoomApp.Options with { DefaultPort = port }, options);
            Assert.Equal("", error.ToString());
        }
    }

    [Theory]
    [InlineData("http://127.0.0.1:5999", 5999)]
    [InlineData("http://localhost:6001", 6001)]
    public void EnvironmentValueAlone_SetsTheGivenPort(string value, int port)
    {
        StringWriter error = new();

        RoomKitOptions? options = ServerUrls.Resolve(["--FactoryRoot", "/tmp/root"], value, error);

        Assert.Equal(ControlRoomApp.Options with { DefaultPort = port }, options);
        Assert.Equal("", error.ToString());
    }

    [Theory]
    [InlineData("http://127.0.0.1:6001")]
    [InlineData("http://0.0.0.0:6001")]
    [InlineData("nonsense")]
    public void UrlsArgument_WinsOverTheEnvironmentValue(string environment)
    {
        StringWriter error = new();

        RoomKitOptions? options = ServerUrls.Resolve(["--urls", "http://localhost:5999"], environment, error);

        Assert.Equal(5999, options?.DefaultPort);
        Assert.Equal("", error.ToString());
    }

    [Fact]
    public void BadUrlsArgument_IsRefusedEvenWithAGoodEnvironmentValue()
    {
        StringWriter error = new();

        RoomKitOptions? options = ServerUrls.Resolve(["--urls", "http://0.0.0.0:5999"], "http://127.0.0.1:6001", error);

        Assert.Null(options);
        Assert.Equal(ServerUrls.RefusedText + Environment.NewLine, error.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void NoValue_KeepsPort8100(string? environment)
    {
        StringWriter error = new();

        RoomKitOptions? options = ServerUrls.Resolve(["--FactoryRoot", "/tmp/root"], environment, error);

        Assert.Same(ControlRoomApp.Options, options);
        Assert.Equal(8100, options!.DefaultPort);
        Assert.Equal("", error.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void EmptyUrlsArgument_KeepsPort8100(string value)
    {
        StringWriter error = new();

        RoomKitOptions? options = ServerUrls.Resolve(["--urls=" + value], null, error);

        Assert.Same(ControlRoomApp.Options, options);
        Assert.Equal("", error.ToString());
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public void OtherUrlsArgument_IsRefusedWithAFixedText(string value)
    {
        StringWriter error = new();

        RoomKitOptions? options = ServerUrls.Resolve(["--urls", value], null, error);

        Assert.Null(options);
        Assert.Equal(ServerUrls.RefusedText + Environment.NewLine, error.ToString());
        Assert.DoesNotContain(value.Trim(), ServerUrls.RefusedText, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public void OtherEnvironmentValue_IsRefusedWithAFixedText(string value)
    {
        StringWriter error = new();

        RoomKitOptions? options = ServerUrls.Resolve(["--FactoryRoot", "/tmp/root"], value, error);

        Assert.Null(options);
        Assert.Equal(ServerUrls.RefusedText + Environment.NewLine, error.ToString());
    }
}
