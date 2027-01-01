using System.Text.Json;
using System.Text.Json.Serialization;

namespace EditCustomizer.Core;

/// <summary>A program to open files with. No path means the Notepad that comes with Windows.</summary>
public class EditorProgram
{
    public string? Path { get; set; }

    /// <summary>Extra arguments. {file} marks where the file goes; without it the file comes last.</summary>
    public string? Arguments { get; set; }
}

/// <summary>A program for certain file types.</summary>
public sealed class Rule : EditorProgram
{
    /// <summary>Lower case, without the leading dot: "md", "d.ts".</summary>
    public List<string> Extensions { get; set; } = [];
}

/// <summary>The user's choices: which program opens which files.</summary>
public sealed class RuleSet
{
    public const string FileName = "rules.json";

    public EditorProgram Default { get; set; } = new();
    public List<Rule> Rules { get; set; } = [];

    /// <summary>Stay running until the editor closes, as Notepad would. Programs such as git wait for that.</summary>
    public bool WaitForEditor { get; set; } = true;

    /// <summary>The rule for a file, or null when the default program opens it. The longest extension wins: d.ts before ts.</summary>
    public Rule? RuleFor(string? file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        var name = System.IO.Path.GetFileName(file.TrimEnd());
        Rule? best = null;
        var length = 0;
        foreach (var rule in Rules)
            foreach (var extension in rule.Extensions)
                if (extension.Length > length && name.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase))
                    (best, length) = (rule, extension.Length);
        return best;
    }

    /// <summary>Reads what a user types: "*.md, .markdown txt" gives md, markdown and txt.</summary>
    public static List<string> ParseExtensions(string text) =>
        text.Split([' ', ',', ';', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.TrimStart('*').TrimStart('.').ToLowerInvariant())
            .Where(e => e.Length > 0).Distinct().ToList();

    /// <summary>The folder with the signed-in user's rules.</summary>
    public static string UserFolder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EditCustomizer");

    /// <summary>Reads the rules in a folder; null when there are none. Throws when the file is there but can't be used.</summary>
    public static RuleSet? Load(string folder)
    {
        string text;
        try { text = File.ReadAllText(System.IO.Path.Combine(folder, FileName)); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
        return Parse(text);
    }

    public static RuleSet Parse(string json)
    {
        var set = JsonSerializer.Deserialize(json, RulesJson.Default.RuleSet) ?? new();
        // The file can be edited by hand, so nothing in it is certain to be there.
        set.Default ??= new();
        set.Rules = (set.Rules ?? []).Where(r => r != null).ToList();
        foreach (var rule in set.Rules) rule.Extensions = ParseExtensions(string.Join(' ', rule.Extensions ?? []));
        return set;
    }

    public string ToJson() => JsonSerializer.Serialize(this, RulesJson.Default.RuleSet);

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        // Write next to the target, then swap, so a crash never leaves half a file.
        var path = System.IO.Path.Combine(folder, FileName);
        File.WriteAllText(path + ".tmp", ToJson());
        File.Move(path + ".tmp", path, true);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(RuleSet))]
internal sealed partial class RulesJson : JsonSerializerContext;
