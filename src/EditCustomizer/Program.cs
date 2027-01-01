using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using EditCustomizer.Core;
using Velopack;

namespace EditCustomizer;

/// <summary>
/// The entry point. The window runs without administrator rights; turning the replacement on or off starts a second copy
/// that has them, does that one thing and ends.
/// </summary>
internal static class Program
{
    private const string TurnOn = "--turn-on", TurnOff = "--turn-off";

    /// <summary>The launcher that came with this copy of the app.</summary>
    public static string BundledLauncher => Path.Combine(AppContext.BaseDirectory, "launcher", Replacement.LauncherName);

    [STAThread]
    private static int Main(string[] args)
    {
        // Must be the first thing to run: handles Velopack's install/update/uninstall hooks
        // and may exit the process. Don't swallow exceptions here.
        // It installs an update that was downloaded earlier, but not while another copy is open: that would close it.
        VelopackApp.Build()
            .SetAutoApplyOnStartup(args is not [TurnOn or TurnOff, ..] && !Updater.IsAnotherCopyRunning())
            .OnBeforeUninstallFastCallback(_ => TurnOffBeforeUninstall())
            .Run();

        switch (args)
        {
            case [TurnOn, var folder]:
                return Change(() => Replacement.Default.TurnOn(BundledLauncher, RuleSet.Load(folder) ?? new()));
            case [TurnOff]:
                return Change(Replacement.Default.TurnOff);
        }

        // Check GitHub for a newer version in the background; it installs after the app closes.
        Updater.Start(BuildInfo.RepoUrl);

        var app = new App { DataFolder = args is [NotepadCommand.DataOption, var data, ..] ? Path.GetFullPath(data) : RuleSet.UserFolder };
        app.InitializeComponent();
        var exitCode = app.Run();

        Updater.InstallOnExit();
        return exitCode;
    }

    private static int Change(Action change)
    {
        try { change(); return 0; }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "Edit Customizer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return 1;
        }
    }

    /// <summary>Gives Notepad back. If the user says no to Windows' question, the launcher in Program Files goes on working.</summary>
    private static void TurnOffBeforeUninstall()
    {
        try
        {
            if (Replacement.Default.State == ReplacementState.On) RunTurnOff().GetAwaiter().GetResult();
        }
        catch (Exception) { } // never stop the uninstaller
    }

    public static Task RunTurnOn(string dataFolder) => RunAsAdministrator(TurnOn, dataFolder);
    public static Task RunTurnOff() => RunAsAdministrator(TurnOff);

    private static async Task RunAsAdministrator(params string[] args)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        try
        {
            using var process = Process.Start(start);
            if (process != null) await process.WaitForExitAsync();
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { } // the user said no to Windows' question
    }
}
