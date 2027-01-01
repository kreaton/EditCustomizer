using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using Microsoft.Win32;

namespace EditCustomizer;

/// <summary>The only window: the switch, the default program and the programs for certain file types.</summary>
public partial class MainWindow : Window
{
    private readonly MainModel _model;

    public MainWindow(MainModel model)
    {
        DataContext = _model = model;
        InitializeComponent();
        Activated += (_, _) => _model.Refresh(); // another program may have changed it meanwhile
        Loaded += async (_, _) => await ShowUpdateNotice();
        KeyDown += (_, e) => { if (e.Key == Key.F1) OnAbout(this, e); };
    }

    private void OnAbout(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private async Task ShowUpdateNotice()
    {
        try
        {
            if (await Updater.DownloadLatestAsync() is not { } update) return;
            SetUpdateText($"Version {update.Version} is ready. It installs when you close the app.");
        }
        catch (Exception)
        {
            // Offline, or GitHub can't be reached: nothing to tell, the next start tries again
        }
    }

    private void SetUpdateText(string text)
    {
        UpdateText.Text = text;
        UpdateNotice.Visibility = Visibility.Visible;
        // Has a screen reader read it out
        UIElementAutomationPeer.CreatePeerForElement(UpdateText).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void OnUpdateNow(object sender, RoutedEventArgs e)
    {
        // Installing would close the other copies, so the last one to close does it
        if (Updater.IsAnotherCopyRunning())
            SetUpdateText("Edit Customizer is open more than once. The new version installs when you close all of them.");
        else
            Updater.CloseAndInstall(this);
    }

    private void OnUpdateLater(object sender, RoutedEventArgs e) => UpdateNotice.Visibility = Visibility.Collapsed;

    private async void OnSwitch(object sender, RoutedEventArgs e) => await _model.Switch(!_model.IsOn);
    private async void OnTurnOn(object sender, RoutedEventArgs e) => await _model.Switch(true);

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        if (AskForProgram(null) is { } path) _model.Add(path);
    }

    private void OnChoose(object sender, RoutedEventArgs e)
    {
        var program = ModelOf(sender);
        if (AskForProgram(program.FullPath) is { } path) program.Path = path;
    }

    private void OnUseNotepad(object sender, RoutedEventArgs e) => ModelOf(sender).Path = null;
    private void OnRemove(object sender, RoutedEventArgs e) => _model.Remove(ModelOf(sender));

    private static ProgramModel ModelOf(object sender) => (ProgramModel)((FrameworkElement)sender).DataContext;

    /// <summary>Starts in the Start menu, where every installed program has a shortcut; the dialog returns the program behind it.</summary>
    private string? AskForProgram(string? current)
    {
        var mine = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        var everyone = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
        var dialog = new OpenFileDialog
        {
            Title = "Choose a program",
            Filter = "Programs|*.exe;*.lnk",
            DereferenceLinks = true,
            InitialDirectory = Path.GetDirectoryName(current) is { } folder && Directory.Exists(folder) ? folder : mine,
        };
        foreach (var place in new[] { mine, everyone, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
            dialog.CustomPlaces.Add(new FileDialogCustomPlace(place));
        if (dialog.ShowDialog(this) != true) return null;
        if (Path.GetExtension(dialog.FileName).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return dialog.FileName;
        MessageBox.Show(this, "That shortcut doesn't lead to a program file. Choose the program's .exe file instead.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
        return null;
    }
}
