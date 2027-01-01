using EditCustomizer.Core;

namespace EditCustomizer.Tests;

public class NotepadCommandTests
{
    private static NotepadCommand Parse(string tail, params string[] existing) =>
        NotepadCommand.Parse($@"""C:\Program Files\Edit Customizer\EditCustomizerLauncher.exe"" --notepad {tail}", f => existing.Contains(f));

    [Theory]
    [InlineData(@"C:\Windows\system32\NOTEPAD.EXE C:\a.txt")]
    [InlineData(@"""C:\Windows\system32\notepad.exe"" ""C:\a.txt""")]
    [InlineData(@"notepad   C:\a.txt  ")]
    [InlineData(@"notepad /W C:\a.txt")]
    public void Finds_the_file(string commandLine) => Assert.Equal([@"C:\a.txt"], Parse(commandLine).Files);

    [Fact]
    public void An_unquoted_path_with_spaces_is_one_file() =>
        Assert.Equal([@"C:\My files\to do.txt"], Parse(@"C:\Windows\system32\NOTEPAD.EXE C:\My files\to do.txt", @"C:\My files\to do.txt").Files);

    [Fact]
    public void A_new_file_with_spaces_is_one_file() => Assert.Equal(["to do.txt"], Parse("notepad to do.txt").Files);

    [Fact]
    public void Several_existing_files_are_taken_apart() => Assert.Equal(["a.md", "b.txt"], Parse("notepad a.md b.txt", "a.md", "b.txt").Files);

    [Fact]
    public void Several_quoted_files() => Assert.Equal(["a b.md", "c.txt"], Parse(@"notepad ""a b.md"" ""c.txt""").Files);

    [Fact]
    public void Adds_txt_like_Notepad() => Assert.Equal(["notes.txt"], Parse("notepad notes", "notes.txt").Files);

    [Fact]
    public void No_file() => Assert.Empty(Parse("notepad.exe").Files);

    [Theory]
    [InlineData("notepad /p C:\\a.txt", "/p C:\\a.txt")]
    [InlineData("notepad /PT a.txt printer", "/PT a.txt printer")]
    public void Printing_is_left_to_Notepad(string commandLine, string tail)
    {
        var command = Parse(commandLine);
        Assert.True(command.OnlyNotepadCanDoThis);
        Assert.Equal(tail, command.Tail);
    }

    [Fact]
    public void Started_directly_with_files()
    {
        var command = NotepadCommand.Parse(@"launcher.exe --data ""C:\my data"" ""C:\a b.md"" c.txt");
        Assert.Equal(@"C:\my data", command.DataFolder);
        Assert.Equal([@"C:\a b.md", "c.txt"], command.Files);
    }

    [Fact]
    public void Options_after_the_marker_are_not_for_the_launcher() => Assert.Null(Parse("notepad --data C:\\evil").DataFolder);
}
