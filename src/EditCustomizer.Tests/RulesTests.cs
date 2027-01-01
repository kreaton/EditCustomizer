using EditCustomizer.Core;

namespace EditCustomizer.Tests;

public class RulesTests
{
    private const string Md = @"C:\Apps\md.exe", Ts = @"C:\Apps\ts.exe", Def = @"C:\Apps\default.exe";

    private static RuleSet Rules() => new()
    {
        Default = new() { Path = Def },
        Rules =
        [
            new() { Path = Md, Extensions = ["md", "ts"], Arguments = "-x" },
            new() { Path = Ts, Extensions = ["d.ts", "gitignore"] },
        ],
    };

    private static List<LaunchStep> Plan(string? file, RuleSet rules, params string[] existing)
    {
        var command = new NotepadCommand();
        if (file != null) command.Files.Add(file);
        return Launch.Plan(command, rules, existing.Contains)[0];
    }

    [Theory]
    [InlineData(@"C:\a\README.MD", Md)]
    [InlineData(@"C:\a\x.ts", Md)]
    [InlineData(@"C:\a\x.d.ts", Ts)]
    [InlineData(@"C:\a\.gitignore", Ts)]
    [InlineData(@"C:\a\x.txt", Def)]
    [InlineData(@"C:\a.md\hosts", Def)]
    [InlineData(@"C:\a\md", Def)]
    [InlineData(null, Def)]
    public void Picks_the_program(string? file, string program) => Assert.Equal(program, Plan(file, Rules(), Md, Ts, Def)[0].Program);

    [Fact]
    public void A_missing_program_falls_back_to_the_default_and_then_to_Notepad()
    {
        Assert.Equal([Def, null], Plan(@"C:\x.md", Rules(), Def).Select(s => s.Program));
        Assert.Equal([new LaunchStep(null, @"""C:\x.md""")], Plan(@"C:\x.md", Rules()));
    }

    [Fact]
    public void The_launcher_never_starts_itself()
    {
        var command = new NotepadCommand();
        var step = Assert.Single(Launch.Plan(command, Rules(), _ => true, launcher: Def.ToUpperInvariant())[0]);
        Assert.Null(step.Program);
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\notepad.exe", true)]
    [InlineData("notepad.exe", true)]
    [InlineData(@"%windir%\notepad.exe", true)]
    [InlineData(@"D:\Tools\notepad.exe", false)]
    public void Recognizes_Windows_Notepad(string path, bool windows) => Assert.Equal(windows, Launch.ProgramPath(new() { Path = path }) == null);

    [Theory]
    [InlineData(null, @"""C:\a b.md""")]
    [InlineData("-n 1", @"-n 1 ""C:\a b.md""")]
    [InlineData("{file} -r", @"""C:\a b.md"" -r")]
    [InlineData(@"--open=""{FILE}"" -r", @"--open=""C:\a b.md"" -r")]
    public void Puts_the_file_in_the_arguments(string? template, string expected) => Assert.Equal(expected, Launch.Arguments(template, @"C:\a b.md"));

    [Fact]
    public void No_file_leaves_only_the_arguments() => Assert.Equal("-r", Launch.Arguments("{file} -r", null));

    [Fact]
    public void Reads_typed_extensions() => Assert.Equal(["md", "d.ts", "txt"], RuleSet.ParseExtensions("*.md, .D.TS;txt  md ."));

    [Fact]
    public void Saves_and_loads()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.Null(RuleSet.Load(folder));
            Rules().Save(folder);
            Assert.Equal(Rules().ToJson(), RuleSet.Load(folder)!.ToJson());
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"Default":null,"Rules":null}""")]
    [InlineData("""{"Rules":[null,{"Path":"x","Extensions":null}]}""")]
    public void Survives_a_file_with_holes(string json) => Assert.Null(RuleSet.Parse(json).RuleFor("a.md"));
}
