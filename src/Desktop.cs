using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

static class Desktop
{
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Rect r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint options);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr a, string s, uint flags, uint timeout, out IntPtr result);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int x, y, r, b; }
    public static string Name(IntPtr h)
    {
        GetWindowThreadProcessId(h, out int pid);
        if (pid <= 0) return "";
        using var p = Process.GetProcessById(pid);
        return p.ProcessName;
    }
    public static bool Full()
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return false;
        var b = Screen.FromHandle(h).Bounds;
        return r.x <= b.Left && r.r >= b.Right && r.y <= b.Top && r.b >= b.Bottom && Name(h).ToLowerInvariant() is not ("explorer" or "onedive");
    }
    public record Frame(string Info, byte[] Image, IntPtr Window, int Owner, string App, string Text = "");
    public static Frame? Observe(string[] excluded, CancellationToken token, IntPtr expected = default)
    {
        var h = expected != 0 ? expected : GetForegroundWindow();
        GetWindowThreadProcessId(h, out int pid);
        var app = Name(h);
        if (app == "ApplicationFrameHost")
        {
            var content = AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ClassNameProperty, "Windows.UI.Core.CoreWindow"));
            if (content == null) return null;
            using var owner = Process.GetProcessById(content.Current.ProcessId);
            app = owner.ProcessName;
            if (app == "ApplicationFrameHost") return null;
        }
        if (h == IntPtr.Zero || app == "" || app.Equals("OneDive", StringComparison.OrdinalIgnoreCase) || IsIconic(h) || Full() ||
          excluded.Contains(app, StringComparer.OrdinalIgnoreCase) || !GetWindowRect(h, out var r)) return null;
        var area = Rectangle.FromLTRB(r.x, r.y, r.r, r.b);
        if (area.Width < 32 || area.Height < 32 || area.Width * (long)area.Height > 16000000) return null;
        token.ThrowIfCancellationRequested();
        var ui = AutomationElement.FromHandle(h);
        if (ui.Current.IsPassword) return null;
        var focus = AutomationElement.FocusedElement;
        if (focus != null && focus.Current.IsPassword) return null;
        using var bmp = new Bitmap(area.Width, area.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            var dc = g.GetHdc();
            try { if (!PrintWindow(h, dc, 2)) return null; } finally { g.ReleaseHdc(dc); }
        }
        if ((expected == 0 && GetForegroundWindow() != h) || !GetWindowRect(h, out var after) || !after.Equals(r)) return null;
        var scale = Math.Min(1, 1200d / Math.Max(area.Width, area.Height));
        using var small = scale==1?null:new Bitmap(bmp, new Size((int)(area.Width * scale), (int)(area.Height * scale)));
        using var stream = new MemoryStream();
        (small??bmp).Save(stream, ImageFormat.Jpeg);
        token.ThrowIfCancellationRequested();

        var types = ui.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Take(12).Select(x => x.Current.ControlType.ProgrammaticName.Replace("ControlType.", "")).Distinct();
        return new($"{app}  ·  {area.Width} × {area.Height} at ({area.X}, {area.Y})\nTop-level controls: {string.Join(", ", types)}", stream.ToArray(), h, pid, app);
    }
    static bool Target(IntPtr h, string app)
    {
        if (h == 0 || GetForegroundWindow() != h || Full()) return false;
        string name = Name(h);
        return name.Equals(app, StringComparison.OrdinalIgnoreCase) || (app == "CalculatorApp" && name == "ApplicationFrameHost");
    }
    static bool CalculatorControl(AutomationElement control)
    {
        using var owner = Process.GetProcessById(control.Current.ProcessId);
        return owner.ProcessName == "CalculatorApp";
    }
    static AutomationElement? Find(AutomationElement root, string id) => root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id, PropertyConditionFlags.IgnoreCase));
    static void Check(bool ok, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!ok) throw new IOException();
    }
    public static async Task<string> Run(Plan plan, CancellationToken ct)
    {
        Check(plan.Acts && plan.Kind != Job.Launch && !Full(), ct);
        if (plan.Kind == Job.Search)
        {
            Process.Start(new ProcessStartInfo("https://www.bing.com/search?q=" + Uri.EscapeDataString(plan.Detail)) { UseShellExecute = true })?.Dispose();
            return "Search handed to Windows. Page load unverified.";
        }
        bool note = plan.Kind == Job.Note;
        var name = note ? "Notepad" : "CalculatorApp";
        var existing = Process.GetProcessesByName(name);
        foreach (var p in existing) p.Dispose();
        if (existing.Length > 0) return $"Close existing {name} windows first to protect your work.";
        ct.ThrowIfCancellationRequested();
        using var launched = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, note ? "notepad.exe" : "calc.exe")) { UseShellExecute = false });
        for (int i = 0; i < 48; i++)
        {
            await Task.Delay(i<10?25:125, ct);
            var h = GetForegroundWindow();
            if (!Target(h, name)) continue;
            var root = AutomationElement.FromHandle(h);
            if (note)
            {
                if (plan.Detail == "") return "Notepad opened.";
                var editor = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                if (editor == null) continue;
                var handle = (IntPtr)editor.Current.NativeWindowHandle;
                var pattern = (TextPattern)editor.GetCurrentPattern(TextPattern.Pattern);
                Check(pattern.DocumentRange.GetText(-1).Trim('\r', '\n') == "" && handle != 0 && Name(handle).Equals(name, StringComparison.OrdinalIgnoreCase) && Target(h, name), ct);
                Check(SendMessageTimeout(handle, 0xC2, 1, plan.Detail, 2, 500, out _) != 0, ct);
                for(int attempt=0;attempt<10 && pattern.DocumentRange.GetText(250).Trim()!=plan.Detail;attempt++)await Task.Delay(20,ct);
                Check(pattern.DocumentRange.GetText(-1).Trim() == plan.Detail, ct);
                return "Verified the introduction in Notepad. Left unsaved.";
            }
            var display = Find(root, "CalculatorResults");
            if (display == null || !CalculatorControl(display)) continue;
            Check(display.Current.Name.Trim().EndsWith(" 0"), ct);
            if (plan.Detail.StartsWith('-') || plan.Detail[1..].Contains("--") || plan.Detail.Contains("*-") || plan.Detail.Contains("/-") || plan.Detail.Contains("+-")) return "Local result: " + plan.Result + ". Negative operands require manual entry.";
            foreach (char c in plan.Detail + "=")
            {
                var id = c switch { '+' => "plusButton", '-' => "minusButton", '*' => "multiplyButton", '/' => "divideButton", '=' => "equalButton", _ => "num" + c + "Button" };
                var key = Find(root, id) ?? throw new IOException();
                var invoke = (InvokePattern)key.GetCurrentPattern(InvokePattern.Pattern);
                Check(CalculatorControl(key) && key.Current.ProcessId == display.Current.ProcessId && Target(h, name), ct);
                invoke.Invoke();
                await Task.Delay(65, ct);
            }
            var shown = display.Current.Name;
            string Digits(string x) => new(x.Where(c => char.IsDigit(c) || c == '-' || c == '−' || c == System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator[0]).Select(c => c == '−' ? '-' : c).ToArray());
            Check(Digits(shown) == Digits(plan.Result), ct);
            return "Verified in Calculator: " + plan.Result;
        }
        return "Launch requested. Couldn't verify a supported window.";
    }
}
