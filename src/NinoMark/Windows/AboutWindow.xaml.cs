using System.Windows;
using NinoMark.Services;

namespace NinoMark.Windows;

/// <summary>Cửa sổ nhỏ giới thiệu app và người làm.</summary>
public partial class AboutWindow : Window
{
    public AboutWindow(Window owner)
    {
        InitializeComponent();
        Owner = owner;
        Icon = AppIcon.LoadImage();
        LogoImage.Source = AppIcon.LoadLogo();
        // dùng cùng bảng màu (sáng/tối) với cửa sổ chính
        foreach (var key in new[] { "WindowBrush", "PanelBrush", "TextBrush", "BorderBrushX" })
            if (owner.Resources[key] is { } brush) Resources[key] = brush;

        Title = Loc.T("info.title");
        NameText.Text = AppInfo.AppName;
        TaglineText.Text = Loc.T("about.heading");
        DescText.Text = Loc.T("about.desc");
        AuthorLabel.Text = Loc.T("info.author"); AuthorValue.Text = AppInfo.Author;
        VersionLabel.Text = Loc.T("gen.version"); VersionValue.Text = AppInfo.Version;
        WebsiteLabel.Text = Loc.T("info.website"); WebsiteText.Text = AppInfo.WebsiteUrl;
        SupportLabel.Text = Loc.T("about.support"); CoffeeText.Text = "☕ " + Loc.T("about.coffee");
        BuiltLabel.Text = Loc.T("info.built"); BuiltValue.Text = "C# · WPF · .NET 10 · Material Design Icons";
        ThanksText.Text = Loc.T("info.thanks");
        CopyrightText.Text = $"© {DateTime.Now.Year} {AppInfo.Author}";
        UpdateButton.Content = "⟳ " + Loc.T("about.update");
        // Bản Microsoft Store do Store tự cập nhật nên không hiện nút này.
        if (PackageHelper.IsPackaged) UpdateButton.Visibility = Visibility.Collapsed;
        CloseButton.Content = Loc.T("info.close");
    }

    private void Website_Click(object sender, RoutedEventArgs e)
    {
        if (!AppInfo.OpenUrl(AppInfo.WebsiteUrl)) MessageBox.Show(this, Loc.T("about.openFailed"), AppInfo.AppName);
    }

    private UpdateInfo? _update;
    private bool _busy;

    private void ShowStatus(string text)
    {
        UpdateStatus.Text = text;
        UpdateStatus.Visibility = Visibility.Visible;
    }

    private void OpenReleases()
    {
        if (!AppInfo.OpenUrl(AppInfo.ReleasesUrl)) MessageBox.Show(this, Loc.T("about.openFailed"), AppInfo.AppName);
    }

    // Chỉ khi bấm nút này app mới kết nối GitHub để hỏi bản mới nhất.
    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true; UpdateButton.IsEnabled = false; InstallButton.Visibility = Visibility.Collapsed;
        ShowStatus(Loc.T("update.checking"));
        try
        {
            _update = await UpdateService.CheckAsync();
            if (_update is null) { ShowStatus(Loc.T("update.latest")); return; }
            if (!UpdateService.CanSelfUpdate || _update.AssetUrl is null || _update.Sha256 is null)
            {
                ShowStatus(Loc.F("update.manual", _update.Version.ToString(3)));
                OpenReleases();
                return;
            }
            ShowStatus(Loc.F("update.available", _update.Version.ToString(3)));
            InstallButton.Content = Loc.T("update.install");
            InstallButton.Visibility = Visibility.Visible;
        }
        catch { ShowStatus(Loc.T("update.failed")); }
        finally { _busy = false; UpdateButton.IsEnabled = true; }
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _update is null) return;
        _busy = true; InstallButton.IsEnabled = false; UpdateButton.IsEnabled = false;
        UpdateProgress.Value = 0; UpdateProgress.Visibility = Visibility.Visible;
        ShowStatus(Loc.T("update.downloading"));
        try
        {
            var path = await UpdateService.DownloadAsync(_update, new Progress<double>(p => UpdateProgress.Value = p));
            ShowStatus(Loc.T("update.installing"));
            if (!UpdateService.LaunchInstaller(path)) throw new InvalidOperationException("launch failed");
            // Bộ cài sẽ tự đóng app (nếu còn chạy), cài đè rồi mở lại; ta thoát luôn để không bị khoá file.
            Application.Current.Shutdown();
        }
        catch (InvalidDataException) { ShowStatus(Loc.T("update.verifyFailed")); Reset(); }
        catch { ShowStatus(Loc.T("update.failed")); Reset(); }

        void Reset()
        {
            _busy = false; InstallButton.IsEnabled = true; UpdateButton.IsEnabled = true;
            UpdateProgress.Visibility = Visibility.Collapsed;
        }
    }

    private void Coffee_Click(object sender, RoutedEventArgs e)
    {
        if (!AppInfo.OpenUrl(AppInfo.CoffeeUrl)) MessageBox.Show(this, Loc.T("about.openFailed"), AppInfo.AppName);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
