using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace EnvDesk;

internal sealed record ReleasePackage(Version Version, string Name, string Notes, long Size, string Sha256, Uri Url);

internal sealed class GitHubReleases : IDisposable
{
    const string Repo = "TatsuyaPan/EnvDesk";
    const long MaxSize = 512L * 1024 * 1024;
    readonly HttpClient client;
    readonly string rid;
    internal static readonly Version Current = Version.Parse(typeof(App).Assembly.GetName().Version!.ToString(3));

    internal GitHubReleases(HttpMessageHandler? handler, string? platform)
    {
        rid = platform ?? ((OperatingSystem.IsWindows() ? "win-" : "osx-") +
            RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant());
        client = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false,
            ActivityHeadersPropagator = null, ConnectTimeout = TimeSpan.FromSeconds(10)
        }) { MaxResponseContentBufferSize = 1024 * 1024, Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("EnvDesk-Update");
    }

    internal async Task<ReleasePackage?> LatestAsync(Version installed, CancellationToken token)
    {
        using var response = await client.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest", token).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            throw new InvalidDataException("GitHub 暂时限制了请求，请稍后重试。");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
        var root = document.RootElement;
        string? tag = root.GetProperty("tag_name").GetString();
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean() ||
            tag == null || !tag.StartsWith('v') || !Version.TryParse(tag.AsSpan(1), out var version) ||
            version.Build < 0 || version.Revision >= 0 || tag != $"v{version}")
            throw new InvalidDataException("未找到有效的正式版本。");
        if (version <= installed) return null;

        string name = $"EnvDesk-{version}-{rid}.zip";
        var url = new Uri($"https://github.com/{Repo}/releases/download/{tag}/{name}");
        var assets = root.GetProperty("assets").EnumerateArray()
            .Where(a => a.GetProperty("name").GetString() == name).ToArray();
        if (assets.Length != 1 || assets[0].GetProperty("state").GetString() != "uploaded")
            throw new InvalidDataException($"发现 v{version}，暂时没有适合本机的下载包。");
        var asset = assets[0];
        var size = asset.GetProperty("size").GetInt64();
        var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
        if (asset.GetProperty("browser_download_url").GetString() != url.AbsoluteUri ||
            size is <= 0 or > MaxSize || digest is not { Length: 71 } ||
            !digest.StartsWith("sha256:", StringComparison.Ordinal) || !digest[7..].All(Uri.IsHexDigit))
            throw new InvalidDataException("下载地址、大小或 SHA-256 信息无效，已阻止下载。");
        var notes = root.TryGetProperty("body", out var body) ? body.GetString()?.Trim() ?? "" : "";
        return new(version, name, notes.Length > 4000 ? notes[..4000] + "…" : notes, size, digest[7..], url);
    }

    async Task<HttpResponseMessage> OpenAssetAsync(Uri url, CancellationToken token)
    {
        for (int i = 0; i < 4; i++)
        {
            var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308))
                    throw new HttpRequestException("下载请求失败。");
                var next = response.Headers.Location;
                if (next == null || !next.IsAbsoluteUri || next.Scheme != Uri.UriSchemeHttps || !next.IsDefaultPort ||
                    next.UserInfo.Length != 0 || next.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                    throw new InvalidDataException("下载跳转地址不受信任，已停止。");
                url = next;
            }
        }
        throw new InvalidDataException("下载跳转次数过多。");
    }

    internal async Task DownloadAsync(ReleasePackage package, string directory, IProgress<int> progress, CancellationToken token)
    {
        if (!Path.IsPathFullyQualified(directory) || !LocalFile.Local(directory) || !Directory.Exists(directory))
            throw new InvalidDataException("请选择本机上的文件夹。");
        string dest = Path.Combine(directory, package.Name);
        if (File.Exists(dest)) throw new InvalidDataException("已存在同名文件，请选择其他文件夹。");
        using var response = await OpenAssetAsync(package.Url, token).ConfigureAwait(false);
        const string failed = "文件大小或 SHA-256 校验失败，已丢弃下载。";
        if (response.Content.Headers.ContentLength is long size && size != package.Size) throw new InvalidDataException(failed);
        await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        string temp = Path.Combine(directory, $".envdesk-{Guid.NewGuid():N}.part");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write,
            Share = FileShare.Delete, Options = FileOptions.Asynchronous };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var output = File.Open(temp, options);
        try
        {
            // Delete the partial file even if desktop shutdown stops the UI event loop.
            using var registration = token.Register(() =>
            {
                try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            });
            await using (output)
            {
                var buffer = new byte[81920];
                long total = 0;
                int percent = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
                {
                    total += count;
                    if (total > package.Size) throw new InvalidDataException(failed);
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                    int next = (int)(total * 100 / package.Size);
                    if (next != percent) progress.Report(percent = next);
                }
                if (total != package.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(package.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(failed);
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, dest);
        }
        finally { File.Delete(temp); }
    }

    public void Dispose() => client.Dispose();
}
