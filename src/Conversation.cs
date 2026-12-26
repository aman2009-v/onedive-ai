using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;

public record Turn(string User, string Reply);
public class Conversation
{
    readonly Queue<Turn> turns = new();
    public Turn[] Snapshot() => turns.ToArray();
    public void Clear() => turns.Clear();
    public void Add(string question, string reply)
    {
        if (string.IsNullOrWhiteSpace(reply)) return;
        turns.Enqueue(new(question[..Math.Min(1200, question.Length)], reply[..Math.Min(1800, reply.Length)]));
        while (turns.Count > 12 || turns.Sum(t => t.User.Length + t.Reply.Length) > 6500) turns.Dequeue();
    }
    public static string Review(IEnumerable<Turn> history) => string.Join("\n\n", history.Select(t => "You · " + t.User + "\nOneDive · " + t.Reply));
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".tmp", Vault.Seal(JsonSerializer.Serialize(Snapshot())));
        File.Move(path + ".tmp", path, true);
    }
    public void Load(string path)
    {
        if (!File.Exists(path)) return;
        var rows = JsonSerializer.Deserialize<Turn[]>(Vault.Open(File.ReadAllBytes(path))) ?? [];
        Clear();
        foreach (var t in rows) Add(t.User, t.Reply);
    }
}
