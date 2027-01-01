using System.Windows;
using EditCustomizer.Core;

namespace EditCustomizer;

/// <summary>Opens the window, and shows unexpected errors instead of closing.</summary>
public partial class App : Application
{
    public string DataFolder { get; init; } = RuleSet.UserFolder;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, error) =>
        {
            MessageBox.Show(error.Exception.Message, "Edit Customizer", MessageBoxButton.OK, MessageBoxImage.Warning);
            error.Handled = true;
        };
        new MainWindow(new MainModel(DataFolder, Replacement.Default)).Show();
    }
}
