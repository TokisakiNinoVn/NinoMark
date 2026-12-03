using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace NinoMark.Services;

/// <summary>Thông tin một bản phát hành mới trên GitHub.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string? AssetName, string? AssetUrl, long AssetSize, string? Sha256);

/// <summary>
/// Kiểm tra / cài bản cập nhật. CHỈ chạy khi người dùng bấm nút trong cửa sổ About — app không tự kết nối mạng.
/// Chỉ nói chuyện với api.github.com và github.com (tải bộ cài của chính repo NinoMark), kiểm SHA-256 trước khi chạy.
/// </summary>
public static class UpdateService
{
    private const string ApiUrl = "https://api.github.com/repos/TokisakiNinoVn/NinoMark/releases/latest";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"NinoMark/{AppInfo.Version}");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Bản cài đặt thường (có unins000.exe cạnh exe) mới tự cập nhật được; bản portable thì mở trang tải.</summary>
    public static bool CanSelfUpdate
    {
        get
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || PackageHelper.IsPackaged) return false;
            return File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "unins000.exe"));
        }
    }

    /// <summary>Hỏi GitHub bản mới nhất. Trả về null nếu đang dùng bản mới nhất. Ném exception nếu lỗi mạng/dữ liệu.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync(ApiUrl, ct);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) throw new InvalidDataException("bad tag: " + tag);
        if (!Version.TryParse(AppInfo.Version, out var current) || latest <= current) return null;

        string? name = null, url = null, sha = null; long size = 0;
        if (root.TryGetProperty("assets", out var assets))
            foreach (var a in assets.EnumerateArray())
            {
                var n = a.GetProperty("name").GetString() ?? "";
                if (!n.StartsWith("NinoMark-", StringComparison.OrdinalIgnoreCase) || !n.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase)) continue;
                name = n;
                url = a.GetProperty("browser_download_url").GetString();
                size = a.TryGetProperty("size", out var s) ? s.GetInt64() : 0;
                if (a.TryGetProperty("digest", out var d) && d.GetString() is { } dg && dg.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    sha = dg[7..];
                break;
            }
        return new UpdateInfo(latest, tag, name, url, size, sha);
    }

    /// <summary>Tải bộ cài vào thư mục tạm, kiểm SHA-256. Trả về đường dẫn file; ném exception nếu lỗi hoặc sai checksum.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double> progress, CancellationToken ct = default)
    {
        if (info.AssetUrl is null || info.AssetName is null || info.Sha256 is null) throw new InvalidOperationException("no verifiable asset");
        if (!Uri.TryCreate(info.AssetUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("unexpected download host");

        var dir = Path.Combine(Path.GetTempPath(), "NinoMark-update");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, Path.GetFileName(info.AssetName));

        using var resp = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? info.AssetSize;
        using (var src = await resp.Content.ReadAsStreamAsync(ct))
        using (var dst = File.Create(file))
        {
            var buf = new byte[81920]; long read = 0; int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                read += n;
                if (total > 0) progress.Report((double)read / total);
            }
        }

        string actual;
        using (var fs = File.OpenRead(file)) actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
        if (!actual.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(file); } catch { }
            throw new InvalidDataException("checksum mismatch");
        }
        return file;
    }

    /// <summary>Chạy bộ cài im lặng (tự đóng app, cài đè, mở lại app). Gọi xong thì app nên thoát.</summary>
    public static bool LaunchInstaller(string setupPath)
    {
        try
        {
            Process.Start(new ProcessStartInfo(setupPath, "/SILENT /SUPPRESSMSGBOXES /NOCANCEL /CLOSEAPPLICATIONS /RELAUNCH=1") { UseShellExecute = true });
            return true;
        }
        catch { return false; }
    }
}
