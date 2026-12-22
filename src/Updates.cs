using System.Globalization;
using System.Text;
using System.Text.Json;

namespace EnvDesk;

internal enum UpdateMode { Offline, Manual, Daily }

// Only the desktop window owns a session. MCP never starts a timer or loads update preferences.
internal sealed class Updates : IDisposable
{
    readonly string modePath, timePath;
    readonly Func<DateTimeOffset> clock;
    readonly GitHubReleases releases;
    CancellationTokenSource? operation;
    bool disposed;
    public UpdateMode Mode { get; private set; }
    public DateTimeOffset? LastCheck { get; private set; }
    public ReleasePackage? Available { get; private set; }
    public string Status { get; private set; } = "";
    public bool Busy => operation != null;
    public int? Percent { get; private set; }
    public event Action? Changed;

    public Updates(string directory, HttpMessageHandler? handler = null, string? platform = null, Func<DateTimeOffset>? clock = null)
    {
        modePath = Path.Combine(directory, "update-mode.txt");
        timePath = Path.Combine(directory, "update-check.txt");
        this.clock = clock ?? (() => DateTimeOffset.UtcNow);
        releases = new(handler, platform);
        Mode = ReadMode();
        LastCheck = ReadTime();
    }

    static string? Read(string path)
    {
        try { return File.ReadAllText(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    UpdateMode ReadMode() => Read(modePath) switch
    {
        "Manual" => UpdateMode.Manual, "Daily" => UpdateMode.Daily, _ => UpdateMode.Offline
    };
    DateTimeOffset? ReadTime() => DateTimeOffset.TryParseExact(Read(timePath), "O", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var value) ? value : null;

    public void SetMode(UpdateMode mode)
    {
        if (mode == Mode) return;
        Cancel();
        try
        {
            LocalFile.Write(modePath, Encoding.UTF8.GetBytes(mode.ToString()));
            Mode = mode;
            Status = "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Mode = UpdateMode.Offline;
            Status = "无法保存设置。本次运行已离线，请检查目录权限。";
        }
        Available = null;
        Changed?.Invoke();
    }

    bool Allowed()
    {
        if (disposed || Busy || Mode == UpdateMode.Offline) return false;
        var saved = ReadMode();
        if (saved == Mode) return true;
        Mode = saved;
        Available = null;
        Status = "更新偏好已变更。";
        Changed?.Invoke();
        return false;
    }

    public async Task CheckAsync(bool scheduled = false)
    {
        if ((scheduled && Mode != UpdateMode.Daily) || !Allowed()) return;
        var now = clock();
        LastCheck = ReadTime();
        if (scheduled && LastCheck is { } prior && prior <= now && now - prior < TimeSpan.FromDays(1)) return;
        Available = null;
        Status = "正在检查 GitHub 正式版…";
        await RunAsync(TimeSpan.FromSeconds(20), async token =>
        {
            // Record attempts as well as successes so an offline device does not retry every tick.
            LocalFile.Write(timePath, Encoding.UTF8.GetBytes(now.ToString("O", CultureInfo.InvariantCulture)));
            LastCheck = now;
            var result = await releases.LatestAsync(GitHubReleases.Current, token);
            token.ThrowIfCancellationRequested();
            Available = result;
            Status = result == null ? "没有更新的正式版本。" : $"发现新版本 v{result.Version}";
        });
    }

    public async Task DownloadAsync(string directory)
    {
        if (!Allowed() || Available is not { } package) return;
        Percent = 0;
        Status = "正在连接 GitHub…";
        await RunAsync(TimeSpan.FromMinutes(15), async token =>
        {
            var progress = new Progress<int>(percent =>
            {
                if (operation?.Token != token || token.IsCancellationRequested) return;
                Percent = percent;
                Status = percent == 100 ? "正在校验 SHA-256…" : $"正在下载  {percent}%";
                Changed?.Invoke();
            });
            await releases.DownloadAsync(package, directory, progress, token);
            Status = "SHA-256 校验通过，已保存到 " + Path.Combine(directory, package.Name);
        });
    }

    async Task RunAsync(TimeSpan timeout, Func<CancellationToken, Task> action)
    {
        using var cancel = new CancellationTokenSource(timeout);
        operation = cancel;
        Changed?.Invoke();
        try { await action(cancel.Token); }
        catch (OperationCanceledException) { Status = "操作已取消或超时。"; }
        catch (InvalidDataException e) { Status = e.Message; }
        catch (HttpRequestException) { Status = "无法连接 GitHub，请检查网络后重试。"; }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        { Status = "无法识别 GitHub 返回的版本信息。"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { Status = "读写失败或下载中断，请检查网络、磁盘空间和目录权限。"; }
        finally
        {
            operation = null;
            Percent = null;
            if (Mode == UpdateMode.Offline) Available = null;
            if (!disposed) Changed?.Invoke();
        }
    }

    public void Cancel() => operation?.Cancel();
    public void Dispose()
    {
        disposed = true;
        Cancel();
        releases.Dispose();
    }
}
