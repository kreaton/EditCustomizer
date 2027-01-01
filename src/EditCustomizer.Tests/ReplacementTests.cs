using EditCustomizer.Core;
using Microsoft.Win32;

namespace EditCustomizer.Tests;

/// <summary>Works on a registry key and folder of its own, never on the real Notepad setting.</summary>
public sealed class ReplacementTests : IDisposable
{
    private readonly string _key = @"Software\EditCustomizerTests\" + Guid.NewGuid().ToString("N");
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private readonly string _launcher, _other;
    private readonly Replacement _replacement;

    public ReplacementTests()
    {
        _launcher = Path.Combine(_folder, "new launcher.exe");
        _other = Path.Combine(_folder, "Other Replacer.exe");
        File.WriteAllText(_launcher, "one");
        File.WriteAllText(_other, "");
        _replacement = new(RegistryHive.CurrentUser, _key, Path.Combine(_folder, "Program Files", "Edit Customizer"));
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_key, false);
        Directory.Delete(_folder, true);
    }

    private RegistryKey Notepad() => Registry.CurrentUser.CreateSubKey(_key + @"\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\notepad.exe");
    private object? Read(string name) { using var k = Notepad(); return k.GetValue(name); }
    private void Write(string name, object value) { using var k = Notepad(); k.SetValue(name, value); }

    [Fact]
    public void Turns_on_and_off()
    {
        Assert.Equal(ReplacementState.Off, _replacement.State);
        _replacement.TurnOn(_launcher, new());
        Assert.Equal(ReplacementState.On, _replacement.State);
        Assert.Equal($"\"{_replacement.Launcher}\" --notepad", Read("Debugger"));
        Assert.Null(Read("UseFilter"));

        _replacement.TurnOff();
        Assert.Equal(ReplacementState.Off, _replacement.State);
        Assert.Null(Read("Debugger"));
        Assert.False(Directory.Exists(_replacement.Folder));
    }

    [Fact]
    public void Gives_Notepad_back_to_the_program_that_had_it()
    {
        Write("Debugger", _other); // without quotes, as Binary Fortress writes it
        Write("UseFilter", 1);
        Assert.Equal(ReplacementState.OtherProgram, _replacement.State);
        Assert.Equal(_other, _replacement.CurrentProgram);

        _replacement.TurnOn(_launcher, new());
        _replacement.TurnOn(_launcher, new()); // an update must not save our own value as the earlier one
        Assert.Equal(0, Read("UseFilter"));

        _replacement.TurnOff();
        Assert.Equal(_other, Read("Debugger"));
        Assert.Equal(1, Read("UseFilter"));
    }

    [Fact]
    public void Does_not_bring_back_a_program_that_is_gone()
    {
        Write("Debugger", _other);
        _replacement.TurnOn(_launcher, new());
        File.Delete(_other);
        _replacement.TurnOff();
        Assert.Null(Read("Debugger"));
    }

    [Fact]
    public void Leaves_a_program_alone_that_took_over_later()
    {
        _replacement.TurnOn(_launcher, new());
        Write("Debugger", _other);
        _replacement.TurnOff();
        Assert.Equal(_other, Read("Debugger"));
    }

    [Fact]
    public void Updates_a_launcher_that_is_running()
    {
        _replacement.TurnOn(_launcher, new());
        File.WriteAllText(_launcher, "two");
        Assert.True(_replacement.IsLauncherOutdated(_launcher));
        // Shared like a running program: it can be renamed but not overwritten.
        using (new FileStream(_replacement.Launcher, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            _replacement.TurnOn(_launcher, new());
        Assert.Equal("two", File.ReadAllText(_replacement.Launcher));
        Assert.False(_replacement.IsLauncherOutdated(_launcher));
        Assert.False(_replacement.AreRulesOutdated(new RuleSet().ToJson()));
        Assert.True(_replacement.AreRulesOutdated(new RuleSet { WaitForEditor = false }.ToJson()));
    }
}
