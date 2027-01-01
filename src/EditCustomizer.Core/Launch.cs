using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace EditCustomizer.Core;

/// <summary>A program about to be started. No program path means Windows' own Notepad.</summary>
public sealed record LaunchStep(string? Program, string Arguments);

/// <summary>Works out what to start, and starts it.</summary>
public static partial class Launch
{
    /// <summary>
    /// For each file the programs to try, best first: the rule's, the default and at last Windows' Notepad,
    /// so a program that was uninstalled never means that a file can't be opened.
    /// </summary>
    public static List<List<LaunchStep>> Plan(NotepadCommand command, RuleSet rules, Func<string, bool>? fileExists = null, string? launcher = null)
    {
        fileExists ??= File.Exists;
        if (command.OnlyNotepadCanDoThis) return [[new(null, command.Tail)]];
        if (command.Files.Count == 0) return [Steps(null)];
        return command.Files.Select(Steps).ToList();

        List<LaunchStep> Steps(string? file)
        {
            var steps = new List<LaunchStep>();
            var full = file == null ? null : FullPath(file);
            foreach (var program in new[] { rules.RuleFor(file), rules.Default })
            {
                if (program == null) continue;
                var path = ProgramPath(program);
                if (path == null) break; // Windows' Notepad was chosen
                if (fileExists(path) && !string.Equals(path, launcher, StringComparison.OrdinalIgnoreCase))
                    steps.Add(new(path, Arguments(program.Arguments, full)));
            }
            steps.Add(new(null, full == null ? "" : Quote(full)));
            return steps;
        }
    }

    /// <summary>The full path of a program; null for Windows' Notepad, also when that was picked by hand.</summary>
    public static string? ProgramPath(EditorProgram program)
    {
        if (string.IsNullOrWhiteSpace(program.Path)) return null;
        var path = Environment.ExpandEnvironmentVariables(program.Path.Trim().Trim('"'));
        return IsWindowsNotepad(path) ? null : path;
    }

    private static bool IsWindowsNotepad(string path)
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return Path.GetFileName(path).Equals("notepad.exe", StringComparison.OrdinalIgnoreCase)
            && (!Path.IsPathRooted(path) || path.StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Puts the file into the arguments, always in quotes.</summary>
    public static string Arguments(string? template, string? file)
    {
        var text = template?.Trim() ?? "";
        var quoted = file == null ? "" : Quote(file);
        return FilePlace().IsMatch(text) ? FilePlace().Replace(text, _ => quoted).Trim() : $"{text} {quoted}".Trim();
    }

    [GeneratedRegex(@"""\{file\}""|\{file\}", RegexOptions.IgnoreCase)]
    private static partial Regex FilePlace();

    /// <summary>A path in quotes. A backslash at the end is doubled, or it would hide the closing quote.</summary>
    public static string Quote(string path) => path.EndsWith('\\') ? $"\"{path}\\\"" : $"\"{path}\"";

    private static string FullPath(string file)
    {
        try { return Path.GetFullPath(file); }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException) { return file; }
    }

    public static string WindowsNotepad
    {
        get
        {
            var inSystem = Path.Combine(Environment.SystemDirectory, "notepad.exe");
            return File.Exists(inSystem) ? inSystem : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe");
        }
    }

    /// <summary>Starts a program and returns its process handle, or 0 when it can't be started.</summary>
    public static unsafe nint Start(LaunchStep step)
    {
        const uint debugOnlyThisProcess = 0x2;
        var program = step.Program ?? WindowsNotepad;
        // Windows sends every start of notepad.exe to the launcher, which would go round in circles. It leaves
        // programs alone that are started by a debugger, so be one for a moment and then let go.
        var flags = step.Program == null ? debugOnlyThisProcess : 0;

        var commandLine = new StringBuilder(Quote(program)).Append(' ').Append(step.Arguments).ToString().TrimEnd() + "\0";
        var startup = new StartupInfo { Size = sizeof(StartupInfo) };
        ProcessInformation process;
        fixed (char* line = commandLine.ToCharArray())
            if (CreateProcessW(program, line, 0, 0, 0, flags, 0, null, &startup, &process) == 0) return 0;

        if (flags != 0)
        {
            DebugSetProcessKillOnExit(0);
            DebugActiveProcessStop(process.ProcessId);
        }
        AllowSetForegroundWindow(process.ProcessId);
        CloseHandle(process.Thread);
        return process.Process;
    }

    public static void WaitAndClose(nint process, bool wait)
    {
        if (wait) _ = WaitForSingleObject(process, uint.MaxValue);
        CloseHandle(process);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
        public short ShowWindow, Reserved2Size;
        public nint Reserved2, StdInput, StdOutput, StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public nint Process, Thread;
        public uint ProcessId, ThreadId;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static unsafe partial int CreateProcessW(string application, char* commandLine, nint processSecurity, nint threadSecurity,
        int inheritHandles, uint flags, nint environment, string? folder, StartupInfo* startup, ProcessInformation* process);

    [LibraryImport("kernel32.dll")] private static partial int DebugSetProcessKillOnExit(int kill);
    [LibraryImport("kernel32.dll")] private static partial int DebugActiveProcessStop(uint processId);
    [LibraryImport("kernel32.dll")] private static partial int CloseHandle(nint handle);
    [LibraryImport("kernel32.dll")] private static partial uint WaitForSingleObject(nint handle, uint milliseconds);
    [LibraryImport("user32.dll")] private static partial int AllowSetForegroundWindow(uint processId);
}
