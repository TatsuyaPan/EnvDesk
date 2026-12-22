using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using EnvDesk;

static class UpdateTests
{
    static readonly byte[] Package = "test release data"u8.ToArray();
    const string Name = "EnvDesk-1.4.0-osx-arm64.zip";
    const string Url = "https://github.com/TatsuyaPan/EnvDesk/releases/download/v1.4.0/" + Name;
    internal static string Release(string tag = "v1.4.0", string rid = "osx-arm64", string? hash = null,
        string? url = null, bool preview = false, bool draft = false)
    {
        var name = $"EnvDesk-{tag[1..]}-{rid}.zip";
        return JsonSerializer.Serialize(new
        {
            tag_name = tag, draft, prerelease = preview, body = "改进托盘体验",
            assets = new[] { new { name, size = Package.Length, state = "uploaded",
                digest = "sha256:" + (hash ?? Convert.ToHexStringLower(SHA256.HashData(Package))),
                browser_download_url = url ?? $"https://github.com/TatsuyaPan/EnvDesk/releases/download/{tag}/{name}" } }
        });
    }

    internal sealed class Fake(string json) : HttpMessageHandler
    {
        public readonly List<string> Requests = new();
        public string Redirect = "https://release-assets.githubusercontent.com/test";
        public byte[] Bytes = Package;
        public bool Block;
        public Stream? Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var address = request.RequestUri!.AbsoluteUri;
            Requests.Add(address);
            if (request.Method != HttpMethod.Get || request.Content != null || request.Headers.Authorization != null ||
                request.Headers.UserAgent.Count == 0 || request.Headers.Contains("Cookie")) throw new Exception("unexpected data");
            if (Block) await Task.Delay(Timeout.Infinite, token);
            if (address == "https://api.github.com/repos/TatsuyaPan/EnvDesk/releases/latest")
                return new(HttpStatusCode.OK) { Content = new StringContent(json) };
            if (address == Url) return new(HttpStatusCode.Found) { Headers = { Location = new Uri(Redirect) } };
            if (address == Redirect) return new(HttpStatusCode.OK)
                { Content = Body == null ? new ByteArrayContent(Bytes) : new StreamContent(Body) };
            throw new Exception("unexpected URL");
        }
    }

    sealed class SlowBody() : MemoryStream(Package)
    {
        public readonly TaskCompletionSource Waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            if (Position == 0) return await base.ReadAsync(buffer[..3], token);
            Waiting.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            return 0;
        }
    }

    static void Require(bool ok) { if (!ok) throw new Exception("update assertion failed"); }

    public static void Run(string tmp, Action<string, Action> check)
    {
        void Test(string name, Func<string, Task> run) => check("updates " + name, () =>
        {
            var dir = Directory.CreateDirectory(Path.Combine(tmp, Guid.NewGuid().ToString("N"))).FullName;
            run(dir).GetAwaiter().GetResult();
        });
        Test("default offline, explicit manual mode and persisted consent", async dir =>
        {
            var http = new Fake(Release());
            using var updates = new Updates(dir, http, "osx-arm64");
            await updates.CheckAsync();
            await updates.CheckAsync(scheduled: true);
            Require(http.Requests.Count == 0 && updates.Mode == UpdateMode.Offline);
            updates.SetMode(UpdateMode.Manual);
            await updates.CheckAsync(scheduled: true);
            Require(http.Requests.Count == 0);
            await updates.CheckAsync();
            Require(http.Requests.Count == 1 && updates.Available?.Name == Name && updates.Available.Notes == "改进托盘体验");
            using var again = new Updates(dir, http, "osx-arm64");
            Require(again.Mode == UpdateMode.Manual && again.LastCheck != null);
            updates.SetMode(UpdateMode.Offline);
            await updates.DownloadAsync(dir);
            Require(updates.Available == null && http.Requests.Count == 1);
        });
        Test("daily check respects 24h even after restart", async dir =>
        {
            var now = DateTimeOffset.UtcNow;
            var http = new Fake(Release());
            using var updates = new Updates(dir, http, "osx-arm64", () => now);
            updates.SetMode(UpdateMode.Daily);
            await updates.CheckAsync(true);
            now = now.AddHours(23);
            using var again = new Updates(dir, http, "osx-arm64", () => now);
            await again.CheckAsync(true);
            Require(http.Requests.Count == 1);
            now = now.AddHours(1);
            await again.CheckAsync(true);
            Require(http.Requests.Count == 2);
            updates.SetMode(UpdateMode.Offline);
            now = now.AddDays(1);
            await again.CheckAsync(true);
            Require(http.Requests.Count == 2);
        });
        Test("only newer stable releases and exact packages", async dir =>
        {
            foreach (var json in new[] { Release($"v{GitHubReleases.Current}"), Release("v1.3.0"), Release("v1.2.1"), Release(preview:true), Release(draft:true),
                Release("v1.4.0-beta"), Release(rid:"win-arm64"), Release(hash:"bad"), Release(url:"https://invalid.example/a.zip"), "{}" })
            {
                using var u = new Updates(dir, new Fake(json), "osx-arm64");
                u.SetMode(UpdateMode.Manual);
                await u.CheckAsync();
                Require(u.Available == null && !u.Busy);
            }
            foreach (var rid in new[] { "osx-x64", "osx-arm64", "win-x64", "win-arm64" })
            {
                using var u = new Updates(dir, new Fake(Release("v1.10.0", rid)), rid);
                await u.CheckAsync();
                Require(u.Available?.Name == $"EnvDesk-1.10.0-{rid}.zip");
            }
        });
        Test("verified ZIP via GitHub redirect, existing file preserved", async dir =>
        {
            var http = new Fake(Release());
            using var u = new Updates(dir, http, "osx-arm64");
            u.SetMode(UpdateMode.Manual);
            await u.CheckAsync();
            await u.DownloadAsync(dir);
            var path = Path.Combine(dir,Name);
            Require(File.ReadAllBytes(path).SequenceEqual(Package) && http.Requests.Count == 3 && u.Status.Contains("校验通过"));
            File.WriteAllText(path,"keep");
            await u.DownloadAsync(dir);
            Require(File.ReadAllText(path) == "keep" && http.Requests.Count == 3);
        });
        Test("block untrusted redirect before sending request", async dir =>
        {
            foreach (var url in new[] { "http://release-assets.githubusercontent.com/file", "https://release-assets.githubusercontent.com.evil.example/path",
                "https://example.com@release-assets.githubusercontent.com/path", "https://localhost/a", "https://release-assets.githubusercontent.com:8000/path" })
            {
                var http = new Fake(Release()) { Redirect = url };
                using var u = new Updates(dir,http,"osx-arm64");
                u.SetMode(UpdateMode.Manual);
                await u.CheckAsync();
                await u.DownloadAsync(dir);
                Require(http.Requests.Count == 2 && !File.Exists(Path.Combine(dir,Name)));
            }
        });
        Test("hash or size mismatch leaves no ZIP or partial file", async dir =>
        {
            foreach (var bytes in new[] { Package[..^1], Package.Reverse().ToArray(), new byte[100] })
            {
                var http = new Fake(Release()) { Bytes = bytes };
                using var u = new Updates(dir,http,"osx-arm64");
                u.SetMode(UpdateMode.Manual);
                await u.CheckAsync();
                await u.DownloadAsync(dir);
                Require(!u.Busy && !File.Exists(Path.Combine(dir,Name)) && !Directory.GetFiles(dir,"*.part").Any() && u.Status.Contains("校验失败"));
            }
        });
        Test("cancel in progress removes partial file", async dir =>
        {
            var body = new SlowBody();
            var http = new Fake(Release()) { Body = body };
            using var u = new Updates(dir,http,"osx-arm64");
            u.SetMode(UpdateMode.Manual);
            await u.CheckAsync();
            var download = u.DownloadAsync(dir);
            await body.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Require(Directory.GetFiles(dir, "*.part").Length == 1);
            u.Cancel();
            await download.WaitAsync(TimeSpan.FromSeconds(3));
            Require(!u.Busy && !Directory.GetFiles(dir,"*.part").Any() && !File.Exists(Path.Combine(dir,Name)));
        });
        Test("invalid consent defaults to offline", async dir =>
        {
            var http = new Fake(Release());
            File.WriteAllText(Path.Combine(dir, "update-mode.txt"), "true");
            using var u = new Updates(dir, http);
            await u.CheckAsync();
            await u.CheckAsync(true);
            Require(u.Mode == UpdateMode.Offline && http.Requests.Count == 0);
        });
        Test("offline cancels an active operation and avoids duplicate requests", async dir =>
        {
            var http = new Fake(Release()) { Block = true };
            using var u = new Updates(dir,http,"osx-arm64");
            u.SetMode(UpdateMode.Manual);
            var first = u.CheckAsync();
            await u.CheckAsync();
            u.SetMode(UpdateMode.Offline);
            await first.WaitAsync(TimeSpan.FromSeconds(3));
            Require(!u.Busy && http.Requests.Count == 1 && u.Available == null);
        });
    }
}
