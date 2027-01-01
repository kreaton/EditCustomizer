using Microsoft.Win32;

namespace EditCustomizer.Core;

public enum ReplacementState { Off, On, OtherProgram }

/// <summary>
/// Turns the replacement of Notepad on and off. Windows starts the program in the registry value "Debugger" for notepad.exe
/// instead of Notepad. Since it does so for administrators too, the launcher and the rules they get lie in Program Files,
/// where ordinary programs can't change them.
/// </summary>
public sealed class Replacement(RegistryHive hive, string softwareKey, string folder)
{
    public const string LauncherName = "EditCustomizerLauncher.exe";

    public static readonly Replacement Default = new(RegistryHive.LocalMachine, "SOFTWARE",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Edit Customizer"));

    private static readonly RegistryView[] Views = [RegistryView.Registry64, RegistryView.Registry32];

    private string NotepadKey => softwareKey + @"\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\notepad.exe";
    private string StateKey => softwareKey + @"\EditCustomizer"; // what was there before; always in the 64-bit registry

    public string Folder => folder;
    public string Launcher => Path.Combine(folder, LauncherName);
    private string Debugger => $"\"{Launcher}\" {NotepadCommand.NotepadMarker}";

    public ReplacementState State => Current(RegistryView.Registry64) switch
    {
        null or "" => ReplacementState.Off,
        var value => IsOurs(value) ? ReplacementState.On : ReplacementState.OtherProgram,
    };

    /// <summary>The program that replaces Notepad now, ours or another.</summary>
    public string? CurrentProgram => Current(RegistryView.Registry64) is { Length: > 0 } value ? ProgramIn(value) : null;

    /// <summary>True when the launcher in Program Files is not the same as this one.</summary>
    public bool IsLauncherOutdated(string launcher) => Differs(() =>
        File.ReadAllBytes(Launcher).AsSpan().SequenceEqual(File.ReadAllBytes(launcher)));

    /// <summary>True when administrators still get other rules than these.</summary>
    public bool AreRulesOutdated(string rulesJson) => Differs(() =>
        File.ReadAllText(Path.Combine(folder, RuleSet.FileName)) == rulesJson);

    private static bool Differs(Func<bool> same)
    {
        try { return !same(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>Needs administrator rights. Also used to refresh the copies in Program Files.</summary>
    public void TurnOn(string launcher, RuleSet rules)
    {
        // Files first: from the moment the registry is changed, every Notepad goes through them.
        Directory.CreateDirectory(folder);
        ReplaceFile(launcher, Launcher);
        rules.Save(folder);

        // On current Windows both views show the same key, so read both before writing either.
        var before = Views.Select(view => (view, debugger: Current(view), filter: Value(view, NotepadKey, "UseFilter"))).ToList();
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using (var state = root.CreateSubKey(StateKey))
            foreach (var (view, debugger, filter) in before)
            {
                if (debugger != null && IsOurs(debugger)) continue; // already on: keep what was saved the first time
                SetOrDelete(state, "Debugger" + view, debugger);
                SetOrDelete(state, "UseFilter" + view, filter);
            }
        foreach (var (view, _, filter) in before)
        {
            using var hiveKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = hiveKey.CreateSubKey(NotepadKey);
            key.SetValue("Debugger", Debugger);
            if (filter != null) key.SetValue("UseFilter", 0); // with a filter on, Windows looks at the subkeys instead
        }
    }

    /// <summary>Needs administrator rights. Brings back what was there before, unless another program took over since.</summary>
    public void TurnOff()
    {
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        var ours = Views.Where(view => Current(view) is { } value && IsOurs(value)).ToList();
        using (var state = root.OpenSubKey(StateKey))
            foreach (var view in ours)
            {
                using var hiveKey = RegistryKey.OpenBaseKey(hive, view);
                using var key = hiveKey.CreateSubKey(NotepadKey);
                // Pointing Windows at a program that is gone would leave the PC without any Notepad.
                var previous = state?.GetValue("Debugger" + view) as string;
                SetOrDelete(key, "Debugger", previous != null && File.Exists(ProgramIn(previous)) ? previous : null);
                if (state?.GetValue("UseFilter" + view) is { } filter) key.SetValue("UseFilter", filter);
            }
        root.DeleteSubKeyTree(StateKey, false);

        if (Views.Any(view => Current(view) is { } value && IsOurs(value))) return;
        foreach (var file in new[] { Launcher, Launcher + ".old", Path.Combine(folder, RuleSet.FileName) }) TryDelete(file);
        try { Directory.Delete(folder); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private string? Current(RegistryView view) => Value(view, NotepadKey, "Debugger") as string;

    private object? Value(RegistryView view, string key, string name)
    {
        using var root = RegistryKey.OpenBaseKey(hive, view);
        using var k = root.OpenSubKey(key);
        return k?.GetValue(name);
    }

    private bool IsOurs(string debugger) => string.Equals(ProgramIn(debugger), Launcher, StringComparison.OrdinalIgnoreCase);

    /// <summary>The program in a command line. Without quotes the path may contain spaces, as Binary Fortress writes it.</summary>
    private static string ProgramIn(string commandLine)
    {
        var text = commandLine.Trim();
        if (text.StartsWith('"')) return text[1..].Split('"')[0];
        var end = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? text : text[..(end + 4)];
    }

    private static void SetOrDelete(RegistryKey key, string name, object? value)
    {
        if (value != null) key.SetValue(name, value); else key.DeleteValue(name, false);
    }

    /// <summary>The launcher may be running, waiting for an editor. A running program can't be overwritten, but it can be renamed.</summary>
    private static void ReplaceFile(string from, string to)
    {
        var old = to + ".old";
        TryDelete(old);
        try { File.Copy(from, to, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException && File.Exists(to))
        {
            File.Move(to, File.Exists(old) ? $"{to}.{Guid.NewGuid():N}.old" : old);
            File.Copy(from, to);
        }
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
