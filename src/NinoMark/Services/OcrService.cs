using System.Reflection;
using System.Windows.Media.Imaging;
using InteropDotNet;
using Tesseract;

namespace NinoMark.Services;

/// <summary>
/// Nhận dạng chữ trong ảnh bằng Tesseract (offline, không AI/cloud/API key).
/// Dữ liệu ngôn ngữ nằm trong exe, không cần cài language pack của Windows; đọc được nhiều ngôn ngữ cùng lúc.
/// Thêm ngôn ngữ: thả file .traineddata vào thư mục tessdata (Assets/tessdata để nhúng sẵn) rồi thêm mã vào <see cref="Languages"/>.
/// </summary>
public static class OcrService
{
    /// <summary>Các ngôn ngữ đọc cùng lúc (mã Tesseract, nối bằng '+').</summary>
    public const string Languages = "vie+eng";

    private static readonly object Gate = new();
    private static string? _dataDir;

    /// <summary>Giải nén dữ liệu ngôn ngữ nhúng trong exe ra thư mục dữ liệu của app (chỉ khi thiếu hoặc khác kích thước).</summary>
    private static string EnsureData()
    {
        if (_dataDir is not null) return _dataDir;
        var root = SettingsService.DataFolder;
        var dir = Path.Combine(root, "tessdata");
        var asm = Assembly.GetExecutingAssembly();
        Extract(asm, "tessdata.", dir);
        Extract(asm, "native.x64.", Path.Combine(root, "ocr-native", "x64"));
        // Bản single-file không có DLL cạnh assembly nên Tesseract tự tìm sẽ lỗi: chỉ định thư mục chứa x64\*.dll.
        LibraryLoader.Instance.CustomSearchPath = Path.Combine(root, "ocr-native");
        return _dataDir = dir;
    }

    private static void Extract(Assembly asm, string prefix, string dir)
    {
        Directory.CreateDirectory(dir);
        foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
        {
            var file = Path.Combine(dir, res[prefix.Length..]);
            using var src = asm.GetManifestResourceStream(res)!;
            if (File.Exists(file) && new FileInfo(file).Length == src.Length) continue;
            using var dst = File.Create(file);
            src.CopyTo(dst);
        }
    }

    /// <summary>Đọc chữ trong ảnh, trả về chuỗi rỗng nếu không thấy chữ. Chạy nền để không đơ giao diện.</summary>
    public static Task<string> RecognizeAsync(BitmapSource image) => Task.Run(() =>
    {
        var png = ToPng(Prepare(image));
        lock (Gate)
        {
            // Tạo rồi huỷ engine sau mỗi lần dùng để không giữ RAM khi app chạy nền.
            using var engine = new TesseractEngine(EnsureData(), Languages, EngineMode.LstmOnly);
            using var pix = Pix.LoadFromMemory(png);
            using var page = engine.Process(pix, PageSegMode.Auto);
            var lines = page.GetText().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);
            return string.Join(Environment.NewLine, lines);
        }
    });

    /// <summary>
    /// Tiền xử lý cho Tesseract (chỉ đọc tốt chữ tối trên nền sáng, cỡ chữ đủ lớn):
    /// phóng to, chuyển xám, tự đảo màu nếu ảnh tối (giao diện dark mode), thêm viền trắng.
    /// </summary>
    private static BitmapSource Prepare(BitmapSource src)
    {
        var big = Math.Max(src.PixelWidth, src.PixelHeight);
        var scale = Math.Clamp(4000.0 / big, 1, 2);
        BitmapSource work = src;
        if (scale > 1.01)
        {
            var tb = new TransformedBitmap(src, new System.Windows.Media.ScaleTransform(scale, scale));
            tb.Freeze();
            work = tb;
        }
        var gray = new FormatConvertedBitmap(work, System.Windows.Media.PixelFormats.Gray8, null, 0);
        int w = gray.PixelWidth, h = gray.PixelHeight;
        var px = new byte[w * h];
        gray.CopyPixels(px, w, 0);

        long sum = 0;
        for (var i = 0; i < px.Length; i += 7) sum += px[i];
        var invert = sum / Math.Max(1, (px.Length + 6) / 7) < 128;

        const int pad = 16;
        var pw = w + pad * 2;
        var padded = new byte[pw * (h + pad * 2)];
        Array.Fill(padded, (byte)255);
        for (var y = 0; y < h; y++)
        {
            var row = (y + pad) * pw + pad;
            if (invert) for (var x = 0; x < w; x++) padded[row + x] = (byte)(255 - px[y * w + x]);
            else Buffer.BlockCopy(px, y * w, padded, row, w);
        }
        var result = BitmapSource.Create(pw, h + pad * 2, 96, 96, System.Windows.Media.PixelFormats.Gray8, null, padded, pw);
        result.Freeze();
        return result;
    }

    private static byte[] ToPng(BitmapSource bmp)
    {
        using var ms = new MemoryStream();
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        enc.Save(ms);
        return ms.ToArray();
    }
}
