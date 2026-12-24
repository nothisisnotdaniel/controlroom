using System.Net;
using System.Text;

namespace ControlRoom.Server.Tests;

/// <summary><c>GET /api/usage</c> (#26): the last plan usage report from PRWatch's <c>status.json</c>, read from a
/// temp file per test (<see cref="ServerFactory.PrwatchStatusFile"/>) against the fake clock; the exact answer, the
/// rounding, the age, no data, the refused files, the fields kept, the route rules and the source rules (no process,
/// network or credential).</summary>
public sealed class UsageApiTests
{
    private const string Route = "/api/usage";

    private const string Failed = "{\"error\":\"usage_failed\"}";

    private const string NoUsage = "{\"usage\":null}";

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 22, 0, 0, TimeSpan.Zero);

    /// <summary>PRWatch's real shape, with its other keys.</summary>
    private const string Sample =
        "{\"lastPoll\":\"2026-12-24T21:59:00.000Z\",\"runs\":[],\"taps\":[],\"prs\":[],\"skipped\":[],\"pick\":null,"
        + "\"brake\":null,\"login\":{\"credentialExpiresAt\":\"2026-12-26T10:00:00.000Z\",\"expiresSoon\":false},"
        + "\"planUsage\":{\"fiveHour\":{\"utilization\":0,\"resetsAt\":\"2026-12-25T02:00:00.000Z\"},"
        + "\"sevenDay\":{\"utilization\":0.34,\"resetsAt\":\"2026-12-29T19:00:00.000Z\"},\"limited\":false,"
        + "\"at\":\"2026-12-24T21:25:00.000Z\"},\"updateLock\":null,\"lastError\":null,\"rootErrors\":{}}";

    [Fact]
    public async Task Sample_GivesTheExactAnswerWithNoStore()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = Server(root, Sample);
        using HttpClient client = factory.CreateTokenClient();

        using HttpResponseMessage get = await client.GetAsync(Route);
        using HttpRequestMessage headRequest = new(HttpMethod.Head, Route);
        using HttpResponseMessage head = await client.SendAsync(headRequest);

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal("application/json", get.Content.Headers.ContentType?.MediaType);
        Assert.True(get.Headers.CacheControl?.NoStore);
        Assert.Equal(
            "{\"usage\":{\"fiveHour\":{\"percent\":0,\"resetsAt\":\"2026-12-25T02:00:00Z\"},"
            + "\"sevenDay\":{\"percent\":34,\"resetsAt\":\"2026-12-29T19:00:00Z\"},"
            + "\"at\":\"2026-12-24T21:25:00Z\",\"ageSeconds\":2100}}",
            await get.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.True(head.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("0.345", "{\"percent\":35,\"resetsAt\":\"2026-12-25T02:00:00Z\"}")]
    [InlineData("1.2", "{\"percent\":100,\"resetsAt\":\"2026-12-25T02:00:00Z\"}")]
    [InlineData("-0.1", "{\"percent\":0,\"resetsAt\":\"2026-12-25T02:00:00Z\"}")]
    [InlineData("0.994", "{\"percent\":99,\"resetsAt\":\"2026-12-25T02:00:00Z\"}")]
    [InlineData("1", "{\"percent\":100,\"resetsAt\":\"2026-12-25T02:00:00Z\"}")]
    [InlineData("\"0.3\"", "null")]
    [InlineData("null", "null")]
    [InlineData("1e400", "null")]
    public async Task Utilization_IsClampedRoundedOrANullWindow(string utilization, string window)
    {
        using TempFactoryRoot root = new();
        string status = "{\"planUsage\":{\"fiveHour\":{\"utilization\":" + utilization
            + ",\"resetsAt\":\"2026-12-25T02:00:00.000Z\"},\"at\":\"2026-12-24T21:59:00.000Z\"}}";
        using ServerFactory factory = Server(root, status);

        string body = await Get(factory, HttpStatusCode.OK);

        Assert.Equal(
            "{\"usage\":{\"fiveHour\":" + window + ",\"sevenDay\":null,\"at\":\"2026-12-24T21:59:00Z\",\"ageSeconds\":60}}",
            body);
    }

    [Theory]
    [InlineData(",\"resetsAt\":\"soon\"")]
    [InlineData(",\"resetsAt\":null")]
    [InlineData(",\"resetsAt\":12")]
    [InlineData("")]
    public async Task ResetsAt_ThatIsNoUtcTime_IsNull(string resets)
    {
        using TempFactoryRoot root = new();
        string status = "{\"planUsage\":{\"sevenDay\":{\"utilization\":0.5" + resets
            + "},\"at\":\"2026-12-24T22:00:00Z\"}}";
        using ServerFactory factory = Server(root, status);

        string body = await Get(factory, HttpStatusCode.OK);

        Assert.Equal(
            "{\"usage\":{\"fiveHour\":null,\"sevenDay\":{\"percent\":50,\"resetsAt\":null},\"at\":\"2026-12-24T22:00:00Z\",\"ageSeconds\":0}}",
            body);
    }

    [Fact]
    public async Task Age_IsTruncatedToWholeSecondsAndAtHasNoMilliseconds()
    {
        using TempFactoryRoot root = new();
        // 35 min and 0.999 s before now.
        using ServerFactory factory = Server(root, "{\"planUsage\":{\"at\":\"2026-12-24T21:24:59.001Z\"}}");

        string body = await Get(factory, HttpStatusCode.OK);

        Assert.Equal(
            "{\"usage\":{\"fiveHour\":null,\"sevenDay\":null,\"at\":\"2026-12-24T21:24:59Z\",\"ageSeconds\":2100}}",
            body);
    }

    [Fact]
    public async Task Age_OfAFutureReport_IsZero()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = Server(root, "{\"planUsage\":{\"at\":\"2026-12-24T23:00:00.500Z\"}}");

        string body = await Get(factory, HttpStatusCode.OK);

        Assert.Equal(
            "{\"usage\":{\"fiveHour\":null,\"sevenDay\":null,\"at\":\"2026-12-24T23:00:00Z\",\"ageSeconds\":0}}",
            body);
    }

    [Theory]
    [InlineData("{\"planUsage\":null}")]
    [InlineData("{\"runs\":[]}")]
    [InlineData("{\"planUsage\":{\"fiveHour\":{\"utilization\":0.2}}}")]
    [InlineData("{\"planUsage\":{\"at\":\"yesterday\"}}")]
    [InlineData("{\"planUsage\":{\"at\":\"2026-12-24T21:00:00+01:00\"}}")]
    [InlineData("{\"planUsage\":{\"at\":null}}")]
    [InlineData("{\"planUsage\":\"later\"}")]
    public async Task NoReportOrNoValidAt_IsUsageNull(string status)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = Server(root, status);

        Assert.Equal(NoUsage, await Get(factory, HttpStatusCode.OK));
    }

    [Fact]
    public async Task NoFile_IsUsageNull()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        factory.PrwatchStatusFile = Path.Combine(root.Path, "nowhere", "status.json");

        Assert.Equal(NoUsage, await Get(factory, HttpStatusCode.OK));
    }

    [Fact]
    public async Task DefaultFactory_NeverReadsTheRealFile()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);

        Assert.Equal(NoUsage, await Get(factory, HttpStatusCode.OK));
    }

    [Fact]
    public async Task Symlink_Is502AndItsTargetIsNotShown()
    {
        using TempFactoryRoot root = new();
        string target = Path.Combine(root.Path, "elsewhere.json");
        File.WriteAllText(target, Sample);
        string link = Path.Combine(root.Path, "status.json");
        File.CreateSymbolicLink(link, target);
        using ServerFactory factory = new(root.Path);
        factory.PrwatchStatusFile = link;

        await AssertFailed(factory, root);
    }

    [Fact]
    public async Task DanglingSymlink_Is502()
    {
        using TempFactoryRoot root = new();
        string link = Path.Combine(root.Path, "status.json");
        File.CreateSymbolicLink(link, Path.Combine(root.Path, "gone.json"));
        using ServerFactory factory = new(root.Path);
        factory.PrwatchStatusFile = link;

        await AssertFailed(factory, root);
    }

    [Fact]
    public async Task Fifo_Is502WithoutOpeningIt()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using TempFactoryRoot root = new();
        string fifo = Path.Combine(root.Path, "status.json");
        TempFactoryRoot.MakeFifo(fifo);
        using ServerFactory factory = new(root.Path);
        factory.PrwatchStatusFile = fifo;

        await AssertFailed(factory, root);
    }

    [Fact]
    public async Task Folder_Is502()
    {
        using TempFactoryRoot root = new();
        string folder = Path.Combine(root.Path, "status.json");
        Directory.CreateDirectory(folder);
        using ServerFactory factory = new(root.Path);
        factory.PrwatchStatusFile = folder;

        await AssertFailed(factory, root);
    }

    [Fact]
    public async Task FileOverTheCap_Is502()
    {
        using TempFactoryRoot root = new();
        string file = Path.Combine(root.Path, "status.json");
        byte[] data = new byte[PlanUsageReader.MaxBytes + 1];
        byte[] head = Encoding.UTF8.GetBytes("{\"planUsage\":{\"at\":\"2026-12-24T21:59:00Z\"}}");
        head.CopyTo(data, 0);
        Array.Fill(data, (byte)' ', head.Length, data.Length - head.Length);
        File.WriteAllBytes(file, data);
        using ServerFactory factory = new(root.Path);
        factory.PrwatchStatusFile = file;

        await AssertFailed(factory, root);
    }

    [Theory]
    [InlineData("{\"planUsage\":")]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[]")]
    public async Task BrokenJson_Is502(string status)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = Server(root, status);

        await AssertFailed(factory, root);
    }

    [Fact]
    public async Task OtherKeys_NeverReachTheAnswer()
    {
        using TempFactoryRoot root = new();
        string status = Sample
            .Replace("\"credentialExpiresAt\":\"2026-12-26T10:00:00.000Z\"", "\"credentialExpiresAt\":\"SECRET-X\"",
                StringComparison.Ordinal)
            .Replace("\"runs\":[]", "\"runs\":[{\"token\":\"SECRET-Y\",\"pr\":\"SECRET-Y\"}]", StringComparison.Ordinal)
            .Replace("\"limited\":false", "\"limited\":false,\"note\":\"SECRET-Y\"", StringComparison.Ordinal)
            .Replace("\"utilization\":0.34", "\"utilization\":0.34,\"token\":\"sk-ant-SECRET-Y\"", StringComparison.Ordinal);
        using ServerFactory factory = Server(root, status);

        string body = await Get(factory, HttpStatusCode.OK);

        Assert.DoesNotContain("SECRET-X", body, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-Y", body, StringComparison.Ordinal);
        Assert.DoesNotContain("login", body, StringComparison.Ordinal);
        Assert.DoesNotContain("runs", body, StringComparison.Ordinal);
        Assert.DoesNotContain("limited", body, StringComparison.Ordinal);
        Assert.StartsWith("{\"usage\":{\"fiveHour\":{\"percent\":0,", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("?x=1")]
    [InlineData("?x")]
    public async Task AQueryParameter_Is400Invalid(string query)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = Server(root, Sample);
        using HttpClient client = factory.CreateTokenClient();

        using HttpResponseMessage response = await client.GetAsync(Route + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("{\"error\":\"invalid\"}", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task WithoutTheToken_Is401()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = Server(root, Sample);
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("usage", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultPath_IsPrwatchsStatusFileUnderLocalApplicationData()
    {
        string expected = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "PRWatch",
            "status.json");

        Assert.Equal(expected, PlanUsageReader.DefaultPath());
        Assert.Equal(expected, PlanUsageReader.FilePath(null));
        Assert.Equal(expected, PlanUsageReader.FilePath(string.Empty));
        Assert.Equal("/x/status.json", PlanUsageReader.FilePath("/x/status.json"));
    }

    [Theory]
    [InlineData("PlanUsageReader.cs")]
    [InlineData("UsageEndpoint.cs")]
    public void Source_StartsNoProcessAndCallsNoNetworkOrCredential(string name)
    {
        string text = File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), "src", "ControlRoom.Server", name));

        foreach (string banned in new[]
        {
            "Process", "HttpClient", "HttpMessageHandler", "Socket", "Keychain", "security ", "credentials",
            ".claude", "\"claude\"", "find-generic-password",
        })
        {
            Assert.DoesNotContain(banned, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static ServerFactory Server(TempFactoryRoot root, string status)
    {
        string file = Path.Combine(root.Path, "prwatch", "status.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, status);
        ServerFactory factory = new(root.Path);
        factory.PrwatchStatusFile = file;
        factory.Time.Now = Now;
        return factory;
    }

    private static async Task<string> Get(ServerFactory factory, HttpStatusCode expected)
    {
        factory.Time.Now = Now;
        using HttpClient client = factory.CreateTokenClient();
        using HttpResponseMessage response = await client.GetAsync(Route);
        Assert.Equal(expected, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return await response.Content.ReadAsStringAsync();
    }

    private static async Task AssertFailed(ServerFactory factory, TempFactoryRoot root)
    {
        Assert.Equal(Failed, await Get(factory, HttpStatusCode.BadGateway));
        Assert.DoesNotContain(factory.Logs.Lines, line => line.Contains(root.Path, StringComparison.Ordinal));
        Assert.DoesNotContain(factory.Logs.Lines, line => line.Contains("status.json", StringComparison.Ordinal));
    }
}
