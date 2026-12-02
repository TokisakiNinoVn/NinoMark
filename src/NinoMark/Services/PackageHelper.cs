using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace NinoMark.Services;

/// <summary>Nhận biết app đang chạy dưới dạng gói MSIX (bản Microsoft Store) hay bản cài / portable thường.</summary>
public static class PackageHelper
{
    private const int AppModelErrorNoPackage = 15700;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, char[]? packageFullName);

    private static bool? _isPackaged;

    /// <summary>true khi app chạy trong gói MSIX (Store tự cập nhật, khởi động cùng Windows qua StartupTask).</summary>
    public static bool IsPackaged
    {
        get
        {
            if (_isPackaged is { } cached) return cached;
            try
            {
                var len = 0;
                _isPackaged = GetCurrentPackageFullName(ref len, null) != AppModelErrorNoPackage;
            }
            catch { _isPackaged = false; }
            return _isPackaged.Value;
        }
    }

    /// <summary>true nếu Windows vừa khởi chạy app qua StartupTask (đăng nhập), để ẩn thẳng xuống khay.</summary>
    public static bool LaunchedByStartupTask()
    {
        if (!IsPackaged) return false;
        try { return AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask; }
        catch { return false; }
    }
}
