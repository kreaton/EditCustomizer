using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Media;
using EditCustomizer.Core;

namespace EditCustomizer;

public abstract class Model : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed(name);
    }

    protected void Changed(string name) => PropertyChanged?.Invoke(this, new(name));
}

/// <summary>One program in the window: the default one, or one with file types.</summary>
public sealed class ProgramModel : Model
{
    private string? _path;
    private string _arguments = "", _extensions = "", _warning = "";

    public ProgramModel(EditorProgram program)
    {
        _arguments = program.Arguments ?? "";
        _extensions = program is Rule rule ? string.Join(", ", rule.Extensions) : "";
        Path = program.Path;
        Describe();
    }

    /// <summary>Null is Windows' own Notepad.</summary>
    public string? Path { get => _path; set { Set(ref _path, value); Describe(); Changed(nameof(Name)); Changed(nameof(Icon)); Changed(nameof(Location)); } }
    public string Arguments { get => _arguments; set => Set(ref _arguments, value); }
    public string Extensions { get => _extensions; set => Set(ref _extensions, value); }
    public string Warning { get => _warning; set => Set(ref _warning, value); }

    public string Name { get; private set; } = "";
    public string Location { get; private set; } = "";
    public ImageSource? Icon { get; private set; }

    public EditorProgram ToProgram() => new() { Path = Path, Arguments = Arguments.Trim() };
    public Rule ToRule() => new() { Path = Path, Arguments = Arguments.Trim(), Extensions = RuleSet.ParseExtensions(Extensions) };

    /// <summary>The program's path; null for Windows' Notepad.</summary>
    public string? FullPath => Launch.ProgramPath(new() { Path = Path });
    public bool IsMissing => FullPath is { } path && !File.Exists(path);

    private void Describe()
    {
        var file = FullPath ?? Launch.WindowsNotepad;
        Location = file;
        Icon = ProgramIcon.Of(file);
        Name = FullPath == null ? "Windows Notepad" : NameOf(file);
    }

    public static string NameOf(string file)
    {
        try
        {
            if (FileVersionInfo.GetVersionInfo(file).FileDescription is { } name && name.Trim().Length > 0) return name.Trim();
        }
        catch (Exception e) when (e is IOException or ArgumentException) { }
        return System.IO.Path.GetFileNameWithoutExtension(file);
    }
}

/// <summary>Everything the window shows. Each change is saved at once.</summary>
public sealed class MainModel : Model
{
    private readonly string _folder;
    private readonly Replacement _replacement;
    private bool _wait;
    private string _tryName = "", _tryResult = "", _title = "", _details = "";
    private bool _isOn, _canUpdate, _busy;

    public MainModel(string folder, Replacement replacement)
    {
        (_folder, _replacement) = (folder, replacement);
        var rules = Load();
        _wait = rules.WaitForEditor;
        Default = new(rules.Default);
        Default.PropertyChanged += OnProgramChanged;
        foreach (var rule in rules.Rules) Watch(new(rule));
        Check();
        Refresh();
    }

    public ProgramModel Default { get; }
    public ObservableCollection<ProgramModel> Programs { get; } = [];
    public bool WaitForEditor { get => _wait; set { Set(ref _wait, value); Save(); } }

    public string TryName { get => _tryName; set { Set(ref _tryName, value); Try(); } }
    public string TryResult { get => _tryResult; private set => Set(ref _tryResult, value); }

    public string StateTitle { get => _title; private set => Set(ref _title, value); }
    public string StateDetails { get => _details; private set => Set(ref _details, value); }
    public bool IsOn { get => _isOn; private set => Set(ref _isOn, value); }
    public bool CanUpdate { get => _canUpdate; private set => Set(ref _canUpdate, value); }
    public bool IsIdle => !_busy;
    public bool HasNoPrograms => Programs.Count == 0;

    public RuleSet ToRules() => new()
    {
        Default = Default.ToProgram(),
        WaitForEditor = WaitForEditor,
        Rules = Programs.Select(p => p.ToRule()).ToList(),
    };

    public void Add(string path) { Watch(new(new Rule { Path = path })); Save(); }
    public void Remove(ProgramModel program) { Programs.Remove(program); Changed(nameof(HasNoPrograms)); Save(); }

    public async Task Switch(bool on)
    {
        _busy = true;
        Changed(nameof(IsIdle));
        try
        {
            if (on) { ToRules().Save(_folder); await Program.RunTurnOn(_folder); }
            else await Program.RunTurnOff();
        }
        finally
        {
            _busy = false;
            Changed(nameof(IsIdle));
            Refresh();
        }
    }

    /// <summary>Reads from Windows what happens to Notepad now.</summary>
    public void Refresh()
    {
        var state = _replacement.State;
        IsOn = state == ReplacementState.On;
        var newLauncher = IsOn && _replacement.IsLauncherOutdated(Program.BundledLauncher);
        CanUpdate = newLauncher || IsOn && _replacement.AreRulesOutdated(ToRules().ToJson());
        (StateTitle, StateDetails) = state switch
        {
            ReplacementState.On when newLauncher => ("Edit Customizer replaces Notepad",
                "This version comes with a newer launcher. Update to start using it."),
            ReplacementState.On when CanUpdate => ("Edit Customizer replaces Notepad",
                "Your changes are in use. Programs running as administrator still get the earlier rules until you update."),
            ReplacementState.On => ("Edit Customizer replaces Notepad", "When a program opens Notepad, your rules decide what opens instead."),
            ReplacementState.OtherProgram => ($"{ProgramModel.NameOf(_replacement.CurrentProgram!)} replaces Notepad now",
                "Turn on Edit Customizer to take over. If you turn it off again, the other program gets Notepad back."),
            _ => ("Notepad is not replaced", "Turn on Edit Customizer to open your own programs instead of Notepad."),
        };
    }

    private RuleSet Load()
    {
        try { return RuleSet.Load(_folder) ?? new(); }
        catch (JsonException)
        {
            // Keep the damaged file: the next change would otherwise write over it.
            var file = System.IO.Path.Combine(_folder, RuleSet.FileName);
            File.Copy(file, file + ".damaged", true);
            return new();
        }
    }

    private void Watch(ProgramModel program)
    {
        Programs.Add(program);
        program.PropertyChanged += OnProgramChanged;
        Changed(nameof(HasNoPrograms));
    }

    private void OnProgramChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProgramModel.Path) or nameof(ProgramModel.Arguments) or nameof(ProgramModel.Extensions)) Save();
    }

    private void Save()
    {
        ToRules().Save(_folder);
        Check();
        Try();
        Refresh();
    }

    private void Check()
    {
        const string missing = "This program is not there any more. ";
        Default.Warning = Default.IsMissing ? missing + "Windows Notepad opens instead." : "";
        var used = new HashSet<string>();
        foreach (var program in Programs)
        {
            var extensions = RuleSet.ParseExtensions(program.Extensions);
            var twice = extensions.Where(used.Contains).ToList();
            used.UnionWith(extensions);
            program.Warning = program.IsMissing ? missing + "The default program opens instead."
                : extensions.Count == 0 ? "Type the file types this program should open."
                : twice.Count > 0 ? $"Already used by a program above: {string.Join(", ", twice)}"
                : "";
        }
    }

    private void Try()
    {
        if (TryName.Trim().Length == 0) { TryResult = ""; return; }
        var command = new NotepadCommand();
        command.Files.Add(TryName.Trim());
        var program = Launch.Plan(command, ToRules())[0][0].Program;
        TryResult = "Opens in " + (program == null ? "Windows Notepad" : ProgramModel.NameOf(program));
    }
}
