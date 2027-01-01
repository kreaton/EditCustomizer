using System.Runtime.InteropServices;
using EditCustomizer.Core;

namespace EditCustomizer.Launcher;

/// <summary>Started by Windows instead of Notepad: picks the program for the file, starts it, and waits like Notepad would.</summary>
internal static partial class Program
{
    private static int Main()
    {
        var command = NotepadCommand.Parse(Environment.CommandLine);
        var rules = LoadRules(command.DataFolder);

        var running = new List<nint>();
        var failed = false;
        foreach (var steps in Launch.Plan(command, rules, launcher: Environment.ProcessPath))
        {
            var process = steps.Select(Launch.Start).FirstOrDefault(p => p != 0);
            if (process != 0) running.Add(process); else failed = true;
        }
        if (failed)
            _ = MessageBoxW(0, "No program could be started for this file. Check the programs in Edit Customizer.", "Edit Customizer", 0x10 /* error icon */);

        foreach (var process in running) Launch.WaitAndClose(process, rules.WaitForEditor);
        return failed ? 1 : 0;
    }

    /// <summary>
    /// An administrator's Notepad follows the copy of the rules in Program Files. The user's own file can be changed by any
    /// program, which could then have itself started with administrator rights.
    /// </summary>
    private static RuleSet LoadRules(string? dataFolder)
    {
        var folder = dataFolder ?? (Environment.IsPrivilegedProcess ? AppContext.BaseDirectory : RuleSet.UserFolder);
        try { return RuleSet.Load(folder) ?? new(); }
        catch (Exception) { return new(); } // unreadable rules: Windows' Notepad still works
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(nint owner, string text, string caption, uint type);
}
