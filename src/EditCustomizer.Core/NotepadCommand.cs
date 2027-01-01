namespace EditCustomizer.Core;

/// <summary>
/// What a command line asks for. Notepad has its own rules: everything after its name is one file name, quoted or not, so
/// <c>notepad C:\My files\a.txt</c> works. The normal splitting at spaces would take that apart.
/// </summary>
public sealed class NotepadCommand
{
    /// <summary>In the registry value: what follows is the command line that was meant for Notepad.</summary>
    public const string NotepadMarker = "--notepad";
    public const string DataOption = "--data";

    public List<string> Files { get; } = [];

    /// <summary>Everything that came after Notepad's own name, untouched.</summary>
    public string Tail { get; private set; } = "";

    /// <summary>Another folder to read the rules from, for tests.</summary>
    public string? DataFolder { get; private set; }

    /// <summary>Printing and Windows' own setup switch: other editors don't know these.</summary>
    public bool OnlyNotepadCanDoThis { get; private set; }

    /// <param name="commandLine">The launcher's whole command line, starting with its own name.</param>
    public static NotepadCommand Parse(string commandLine, Func<string, bool>? fileExists = null)
    {
        fileExists ??= File.Exists;
        var command = new NotepadCommand();
        var rest = commandLine.AsSpan();
        NextToken(ref rest);

        while (true)
        {
            var before = rest;
            var token = NextToken(ref rest);
            if (token == DataOption) { command.DataFolder = NextToken(ref rest); continue; }
            if (token == NotepadMarker)
            {
                NextToken(ref rest); // notepad.exe itself
                command.Tail = rest.Trim().ToString();
                command.ReadNotepadTail(fileExists);
                return command;
            }
            // Started directly, for example from "Open with": ordinary arguments.
            command.Tail = before.Trim().ToString();
            command.Files.AddRange(Tokens(command.Tail));
            return command;
        }
    }

    private void ReadNotepadTail(Func<string, bool> fileExists)
    {
        var tail = Tail;
        while (tail.StartsWith('/'))
        {
            var end = tail.AsSpan().IndexOfAny(' ', '\t');
            var option = end < 0 ? tail : tail[..end];
            if (option.ToLowerInvariant() is "/p" or "/pt" or "/.setup") { OnlyNotepadCanDoThis = true; return; }
            if (option.ToLowerInvariant() is not ("/a" or "/w")) break; // those two only name the encoding
            tail = end < 0 ? "" : tail[end..].TrimStart();
        }
        if (tail.Length == 0) return;

        var tokens = Tokens(tail);
        if (tail.StartsWith('"')) { Files.AddRange(tokens.Where(t => t.Length > 0)); return; }
        if (tokens.Count > 1 && !Exists(tail) && tokens.TrueForAll(Exists)) { Files.AddRange(tokens); return; }
        Files.Add(Resolve(tail));

        bool Exists(string name) => fileExists(name) || fileExists(Resolve(name));
        // Notepad adds .txt to a name without an extension.
        string Resolve(string name) => !fileExists(name) && !Path.HasExtension(name) && fileExists(name + ".txt") ? name + ".txt" : name;
    }

    private static List<string> Tokens(ReadOnlySpan<char> text)
    {
        var tokens = new List<string>();
        while (!(text = text.TrimStart()).IsEmpty) tokens.Add(NextToken(ref text));
        return tokens;
    }

    /// <summary>Takes the next word off the front. Quotes hold words together; file names can't contain any.</summary>
    private static string NextToken(ref ReadOnlySpan<char> text)
    {
        text = text.TrimStart();
        var quoted = false;
        var i = 0;
        for (; i < text.Length && (quoted || !char.IsWhiteSpace(text[i])); i++)
            if (text[i] == '"') quoted = !quoted;
        var token = text[..i].ToString().Replace("\"", "");
        text = text[i..];
        return token;
    }
}
