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

    private void Update_Click(object sender, RoutedEventArgs e)
    {
        if (!AppInfo.OpenUrl(AppInfo.ReleasesUrl)) MessageBox.Show(this, Loc.T("about.openFailed"), AppInfo.AppName);
    }

    private void Coffee_Click(object sender, RoutedEventArgs e)
    {
        if (!AppInfo.OpenUrl(AppInfo.CoffeeUrl)) MessageBox.Show(this, Loc.T("about.openFailed"), AppInfo.AppName);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
