using System;
using System.Text.RegularExpressions;

public enum Job { Help, Stop, Screen, Note, Calculate, Search, Highlight, Launch, Chat }
public record Plan(Job Kind, string Detail = "", string Result = "")
{
    public static Plan[] Sequence(string input)
    {
        if (input.Length > 2000) return new[] { new Plan(Job.Help) };
        var parts = Regex.Split(input, @"\s+then\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        if (parts.Length == 1) return new[] { Parse(input) };
        if (parts.Length > 4) return new[] { new Plan(Job.Help, "Use at most four local steps.") };
        var steps = Array.ConvertAll(parts, x => Parse(x.TrimEnd(',')));
        if (Array.Exists(steps, x => x.Kind == Job.Stop)) return new[] { new Plan(Job.Stop) };
        if (Array.Exists(steps, x => !x.Acts)) return new[] { Parse(input) with { Kind = Job.Chat, Detail = input } };
        var seen = new System.Collections.Generic.HashSet<Job>();
        foreach (var step in steps)
            if (!seen.Add(step.Kind)) return new[] { new Plan(Job.Help, "Repeated action blocked. Send separate commands.") };
        return steps;
    }
    public static Plan Parse(string input)
    {
        var s = input.Trim().TrimEnd('.', '?').Trim();
        if (s.Length > 2000 || s.Length == 0 || s.Contains('\n')) return new(Job.Help);
        Match Match(string pattern) => Regex.Match(s, @"\A" + pattern + @"\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        if (Match("stop|cancel|stop session|रुको").Success) return new(Job.Stop);
        if (Match("help|commands").Success) return new(Job.Help);
        if (Match(@"(?:what(?: is|'s) (?:currently )?(?:visible )?on my screen|describe (?:my |the )?screen|screen)").Success) return new(Job.Screen);
        if (Match("highlight (?:the )?settings(?: button)?(?: without clicking it)?").Success) return new(Job.Highlight);
        if (Match("open notepad(?: and write a short introduction)?").Success)
            return new(Job.Note, s.Contains(' ') && s.Length > 12 ? "Hello! I'm OneDive, a desktop assistant built by Amanjeet. I can help you explore your screen and complete everyday tasks with your permission." : "");
        var m = Match(@"(?:open calculator and )?(?:calculate )?(-?[0-9]{1,8})\s*(multiplied by|times|plus|minus|divided by|[x×*/+-])\s*(-?[0-9]{1,8})");
        if (m.Success)
        {
            decimal a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[3].Value);
            var op = m.Groups[2].Value.ToLowerInvariant() switch { "plus" or "+" => "+", "minus" or "-" => "-", "divided by" or "/" => "/", _ => "*" };
            if (op == "/" && b == 0) return new(Job.Help, "Cannot divide by zero.");
            var answer = op switch { "+" => a + b, "-" => a - b, "/" => a / b, _ => a * b };
            return new(Job.Calculate, $"{a}{op}{b}", answer.ToString());
        }
        m = Match(@"(?:open (?:a |the )?browser and )?search for (.{1,200})");
        if (m.Success) return new(Job.Search, m.Groups[1].Value);
        m = Match(@"(?:(?:can|could|would) you |please )?(?:open|start|launch|run) (?:the )?([\p{L}\p{N}][\p{L}\p{N} ._+()#&'-]{0,100}?)(?: please)?");
        if (m.Success && !Regex.IsMatch(s, @"\s(?:and|then)\s", RegexOptions.IgnoreCase)) return new(Job.Launch, m.Groups[1].Value);
        return new(Job.Chat, input.Trim());
    }
    public string Preview => Kind switch
    {
        Job.Launch => "Open installed app · " + Detail,
        Job.Note => "Open Notepad" + (Detail == "" ? "" : " with this new, unsaved text\n" + Detail),
        Job.Calculate => $"Open Calculator for {Detail} = {Result}",
        Job.Search => "Send this search to Bing in your default browser\n" + Detail,
        _ => Detail
    };
    public bool Acts => Kind is Job.Launch or Job.Search or Job.Note or Job.Calculate;
}
