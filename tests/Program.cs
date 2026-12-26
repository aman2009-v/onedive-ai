using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Text;
using System.Windows.Threading;

class Checks
{
    static int passed;
    static void Test(bool ok, string test)
    {
        if (!ok) throw new Exception(test);
        Console.WriteLine("PASS " + test); passed++;
    }
    static async Task Throws<T>(Func<Task> job, string name) where T : Exception
    {
        try { await job(); } catch (T) { Test(true, name); return; }
        throw new Exception(name);
    }
    [STAThread]
    static void Main(string[] args)
    {
        App.Smoke = true;
        if (args.Length == 1 && args[0] is "ai" or "vision" or "screen" or "mic" or "phrase" or "ocr-live" or "perf") { Live.Run(args[0]); return; }
        if (args.Length == 1 && args[0] == "note")
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var message = Task.Run(() => Desktop.Run(Plan.Parse("Open Notepad and write a short introduction."), timeout.Token)).WaitAsync(timeout.Token).GetAwaiter().GetResult();
            Test(message.StartsWith("Verified"), message); return;
        }
        if (args.Length == 1 && args[0] == "launch")
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var chosen = Apps.Match(Apps.All(), "Calculator").Single();
            Console.WriteLine(Task.Run(() => Apps.Launch(chosen, timeout.Token)).WaitAsync(timeout.Token).GetAwaiter().GetResult()); return;
        }
        if (args.Length == 1 && args[0] == "apps")
        {
            var apps = Apps.All(); Console.WriteLine(apps.Count + " registered entries");
            Test(Apps.Match(apps, "whatsapp").Single().Name == "WhatsApp Beta", "WhatsApp Beta resolution");
            Test(Apps.Match(apps, "notepad").Length > 0, "Notepad found");
            return;
        }
        if (Environment.GetEnvironmentVariable("ONEDIVE_CALCULATOR_TEST") == "1")
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var plan = Plan.Parse("Open Calculator and calculate 245 multiplied by 38.");
            var result = Task.Run(() => Desktop.Run(plan, limit.Token)).WaitAsync(limit.Token).GetAwaiter().GetResult();
            Test(result == "Verified in Calculator: 9310", result); return;
        }
        Test(Plan.Parse("Open Notepad and write a short introduction.").Detail.Length > 30, "introduction");
        Test(Plan.Parse("What is currently visible on my screen?").Kind == Job.Screen, "screen intent");
        Test(Plan.Parse("Open Calculator and calculate 245 multiplied by 38.").Result == "9310", "arithmetic");
        Test(Plan.Parse("Open a browser and search for Class 12 Physics notes.").Detail == "Class 12 Physics notes", "search");
        Test(Plan.Parse("Highlight the settings button without clicking it.").Kind == Job.Highlight, "highlight");
        Test(Plan.Sequence("calculate 2+3 then open notepad").Length == 2, "two-step plan");
        Test(!Plan.Sequence("open notepad then open notepad")[0].Acts, "duplicate blocked");
        Test(!Plan.Sequence("open notepad then send a message")[0].Acts, "mixed actions refused");
        Test(Plan.Parse("STOP.").Kind == Job.Stop, "stop");
        Test(!Plan.Parse("Open Notepad and delete all files").Acts && !Plan.Parse("cmd.exe /c dir").Acts, "no arbitrary commands");
        Test(!Plan.Parse("1/0").Acts, "zero division");
        Test(Plan.Parse("open WhatsApp").Kind == Job.Launch, "installed app intent");
        Test(Plan.Parse("please launch Visual Studio Code").Detail == "Visual Studio Code", "multiword launch");
        Test(!Plan.Parse("run cmd /c anything").Acts, "arguments disallowed");
        Test(Apps.Match([new("WhatsApp Beta", "id")], "whats app").Single().Id == "id", "normalized name");
        Test(Apps.Match([new("Paint", "1"), new("Paint 3D", "2")], "Paint").Single().Id == "1", "exact first");
        Test(Apps.Match([new("Editor Basic", "1"), new("Editor Pro", "2")], "editor").Length == 2, "preserve ambiguity");
        Test(MainWindow.Sensitive("Verification code: 000000") && !MainWindow.Sensitive("Open calculator"), "sensitive screen text guard");
        Test(!MainWindow.Same(new("a", [], 1, 100, "test"), new("b", [], 1, 101, "test")), "block reused window handles");
        var dir = Directory.CreateTempSubdirectory("OneDiveTest").FullName;
        var chat = new Conversation();
        for (int i = 0; i < 20; i++) chat.Add("turn" + i, "test response");
        var path = Path.Combine(dir, "recent.bin"); chat.Save(path); chat.Clear(); chat.Load(path);
        Test(chat.Snapshot().Length == 12 && chat.Snapshot().Last().User == "turn19", "encrypted history bounded and restored");
        Test(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("turn19"), "history encrypted"); File.Delete(path);
        using (var db = new Notes(dir))
        {
            db.Save(0, "synthetic marker 7531");
            var row = db.Read().Single();
            Test(row.Body == "synthetic marker 7531", "DPAPI SQLite read");
            using var read = new FileStream(Path.Combine(dir, "notes.db"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var bytes = new byte[read.Length]; read.ReadExactly(bytes); read.Close();
            Test(!Encoding.UTF8.GetString(bytes).Contains(row.Body), "no cleartext note");
            db.Save(row.Id, "שלום"); Test(db.Read().Single().Body == "שלום", "Unicode update");
            db.Delete(row.Id); Test(db.Read().Count == 0, "delete one");
            db.Save(0, "first"); db.Save(0, "second"); db.Delete(0); Test(db.Read().Count == 0, "delete all");
        }
        File.Delete(Path.Combine(dir, "notes.db")); Directory.Delete(dir);
        Remote().GetAwaiter().GetResult();
        var app = new Application();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var transport = new Fake();
        var w = new MainWindow(new HttpClient(transport), _ => "test") { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
        w.Show(); w.UpdateLayout();
        if (Environment.GetEnvironmentVariable("ONEDIVE_RENDER_TEST") == "1")
        {
            var view = (FrameworkElement)w.Content;
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(510, 692, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var png = File.Create("log/Codex/interface02.png"); encoder.Save(png);
        }
        void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Send(string s) { w.Input.Text = s; Click(w.Send); }
        void Pump() => w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        void Finish()
        {
            var timer = Stopwatch.StartNew();
            do { Pump(); Thread.Sleep(10); } while (!w.State.Text.Contains(w.watch == null ? "Ready" : "Observing") && timer.ElapsedMilliseconds < 2500);
            Test(w.State.Text.Contains(w.watch == null ? "Ready" : "Observing"), "UI returned to session after stream");
        }
        Send("open notepad"); Test(!w.Consent.IsVisible, "idle gate");
        Test(w.Mode.SelectedIndex == 2, "supervised default");
        Test(MainWindow.Routine(new("WhatsApp Beta", "test"), "whatsapp"), "routine installed launch");
        Test(!MainWindow.Routine(new("Uninstall Widget", "id"), "Uninstall Widget") && !MainWindow.Routine(new("Tool", "path", false, true), "Tool"), "risky launches gated");
        w.Mode.SelectedIndex = 1;
        Click(w.Start); Send("open notepad"); Test(w.Consent.IsVisible, "approval required");
        Send("help"); Pump(); Test(!w.Consent.IsVisible, "superseded approval");
        Send("search for physics"); Click(w.Stop); Pump();
        Test(!w.Consent.IsVisible && w.Feed.Children.Count == 0 && !w.Online.IsChecked!.Value, "emergency stop clears pending work");
        Click(w.Start); w.Mode.SelectedIndex = 0; Send("open notepad"); Test(!w.Consent.IsVisible && w.Feed.Children.Count == 2, "observe only");
        Click(w.Start); Send("open notepad"); Test(w.State.Text.Contains("Resume"), "paused gate");
        Click(w.Start); Send("stop"); Test(w.State.Text.Contains("Idle"), "typed stop");
        Click(w.Settings); Pump();
        Test(w.Options.IsVisible && !w.Home.IsVisible, "settings panel");
        Console.WriteLine($"Local SAPI input devices enumerated (no listening): {w.Devices.Items.Count}");
        Click(w.Stop); Pump();
        Test(!w.Options.IsVisible && w.Home.IsVisible, "stop from settings");
        Click(w.Start);
        w.Mode.SelectedIndex = 1;
        Send("calculate 2 + 3 then open notepad"); Pump();
        Test(w.Consent.IsVisible && w.Preview.Text.Contains("Step 1 of 2"), "multistep preview");
        Click(w.Stop); Pump();
        Test(!w.Consent.IsVisible && w.Feed.Children.Count == 0, "sequence cancelled");
        Click(w.Start); w.Online.IsChecked = true;
        Send("remember code 4290"); Pump();
        Test(w.Consent.IsVisible && transport.Calls == 0, "cloud approval before first turn");
        Click(w.ApproveButton); Finish();
        Send("why?"); Pump();
        Test(w.Preview.Text.Contains("4290") && w.Preview.Text.Contains("demo"), "follow-up preview includes both roles");
        Click(w.ApproveButton); Finish();
        Test(transport.Body.Contains("4290") && transport.Body.Contains("why?") && transport.Body.Contains("assistant"), "follow-up request includes both roles");
        w.watch = new(); w.frame = new("demo", [], 1, 10, "Test", "Window marker 814");
        Send("what is this?"); Pump();
        Test(w.Preview.Text.Contains("814") && transport.Calls == 2, "automatic screen context with consent");
        Click(w.ApproveButton); Finish();
        Test(transport.Body.Contains("814") && !transport.HasImage, "text only screen payload");
        Click(w.Live); Pump();
        Test(w.Preview.Text.Contains("Groq") && w.Preview.Text.Contains("814") && transport.Calls == 3, "live opt-in previews target");
        Click(w.ApproveButton);
        var until = Stopwatch.StartNew();
        do { Pump(); Thread.Sleep(10); } while (!w.VisionStatus.Text.Contains("demo") && until.ElapsedMilliseconds < 2500);
        Test(transport.Calls == 4 && transport.Body.Contains("814") && w.VisionStatus.Text.Contains("demo"), "live summary");
        Click(w.Live); Pump();
        Test(w.VisionStatus.Text == "" && w.Live.Content.ToString() == "Live AI", "live cancellation");
        Click(w.Stop); Pump(); Click(w.Start); w.Online.IsChecked = true;
        Send("new session"); Pump();
        Test(!w.Preview.Text.Contains("4290") && !w.Preview.Text.Contains("814"), "private reset");
        Click(w.Stop); Pump();
        w.Mode.SelectedIndex = 2; Click(w.Start); w.Online.IsChecked = true;
        var temp = Directory.CreateTempSubdirectory("OneDiveFacts").FullName;
        w.FactPath = temp;
        Send("remember that my test marker is saffron"); Pump();
        Send("what do you remember?"); Pump();
        using (var facts = new Notes(temp)) Test(facts.Read().Single().Body.Contains("saffron") && transport.Calls == 4, "encrypted local facts without network");
        Send("Hi"); Finish();
        Test(transport.Calls == 5 && !transport.Body.Contains("saffron") && !w.Consent.IsVisible, "routine chat, private memory");
        w.UseFacts.IsChecked = true;
        Send("my test marker?"); Finish();
        Test(transport.Body.Contains("saffron"), "opted in to facts");
        w.watch = new(); w.frame = new("test", [], 1, 2, "Editor", "test text");
        Send("describe this"); Pump(); Test(w.AllowWindow.IsVisible, "window consent offered");
        Click(w.AllowWindow); Finish();
        Send("explain again"); Finish();
        Test(transport.Calls == 8 && !w.Consent.IsVisible, "same window without repeated prompts");
        w.frame = new("different", [], 2, 2, "Editor", "other text");
        Send("anything else?"); Pump(); Test(w.Consent.IsVisible && transport.Calls == 8, "window change requires consent");
        Click(w.Stop); Pump(); Test(!w.UseFacts.IsChecked!.Value, "sharing reset");
        File.Delete(Path.Combine(temp, "notes.db")); Directory.Delete(temp);
        w.Close();
        var samples = new List<double>();
        for (int i = 0; i < 2000; i++)
        {
            long t = Stopwatch.GetTimestamp(); Plan.Parse("calculate 245 multiplied by 38"); samples.Add(Stopwatch.GetElapsedTime(t).TotalMicroseconds);
        }
        samples.Sort(); Console.WriteLine($"Local intent parsing n=2000 median {samples[1000]:F2} us p95 {samples[1900]:F2} us");
        Console.WriteLine($"{passed} checks passed");
    }
    static async Task Remote()
    {
        var fake = new Fake(); var http = new HttpClient(fake);
        var provider = new Provider(false, http);
        string output = "";
        Task Call(bool enabled = true, CancellationToken ct = default) => provider.Stream(enabled, "synthetic", "hello", null, x => output += x, ct);
        await Throws<ProviderError>(() => Call(false), "zero spend gate");
        await Throws<OperationCanceledException>(() => Call(true, new(true)), "cancel before request");
        Test(fake.Calls == 0, "no requests while blocked");
        await Call();
        Test(output == "demo" && provider.Tokens == 8 && fake.Host == "api.groq.com", "simulated Groq stream");
        await new Provider(true, http).Stream(true, "synthetic", "describe", new byte[] { 1, 2 }, _ => { }, default);
        Test(fake.Host == "integrate.api.nvidia.com" && fake.HasImage, "simulated NVIDIA image");
        fake.Code = 429; await Throws<ProviderError>(() => Call(), "rate limited");
        fake.Code = 200; await Throws<ProviderError>(() => Call(), "cooldown");
        fake.Code = 0; await Throws<HttpRequestException>(() => new Provider(false, http).Stream(true, "synthetic", "test", null, _ => { }, default), "offline");
        fake.Code = 401; await Throws<ProviderError>(() => new Provider(false, http).Stream(true, "synthetic", "test", null, _ => { }, default), "invalid key");
    }
    class Fake : HttpMessageHandler
    {
        public string Body = ""; public int Calls, Code = 200; public string Host = ""; public bool HasImage;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            Calls++; Host = req.RequestUri!.Host;
            Body = await req.Content!.ReadAsStringAsync(ct); HasImage = Body.Contains("image/jpeg");
            if (Code == 0) throw new HttpRequestException();
            return new((HttpStatusCode)Code) { Content = new StringContent("data: {\"choices\":[{\"delta\":{\"content\":\"demo\"}}],\"usage\":{\"total_tokens\":8}}\n\ndata: [DONE]\n") };
        }
    }
}
