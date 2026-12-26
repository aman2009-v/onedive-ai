using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Diagnostics;
using Forms = System.Windows.Forms;

public partial class MainWindow : Window
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false });
    readonly Provider text, vision;
    readonly Func<bool, string> lookup;
    readonly Speech speech = new();
    Forms.NotifyIcon? tray;
    bool active, paused, hot, listening;
    CancellationTokenSource? work;
    internal CancellationTokenSource? watch;
    internal Desktop.Frame? frame;
    TaskCompletionSource<bool>? approval;
    int audioEpoch;
    long ms;
    readonly System.Windows.Threading.DispatcherTimer guard = new() { Interval = TimeSpan.FromMilliseconds(700) };
    const string Help = "Try “calculate 245 times 38”, “open Notepad”, “search for Class 12 Physics notes” or “highlight settings”. For local window details turn Screen on, switch to another app, then return and choose Describe.";
    public MainWindow() : this(Http, Vault.Key) { }
    internal MainWindow(HttpClient http, Func<bool, string> keys)
    {
        text = new(false, http); vision = new(true, http); lookup = keys;
        InitializeComponent(); Restore();
        guard.Tick += (_, _) =>
        {
            try { if (Desktop.Full()) { Toggle(this, new()); Line("Paused for fullscreen. Resume when ready."); } }
            catch { if (active && !paused) Toggle(this, new()); }
        };
        TextModel.Text = text.Model; ImageModel.Text = vision.Model;
        SourceInitialized += (_, _) =>
        {
            if (!App.Smoke)
            {
                _=Apps.Warm();
                var h = new WindowInteropHelper(this).Handle;
                hot = RegisterHotKey(h, 9, 0x4003, 27);
                HwndSource.FromHwnd(h).AddHook(Hook);
                tray = new Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Application, Visible = true, Text = "OneDive · show panel" };
                tray.Click += (_, _) => { Show(); WindowState = WindowState.Normal; Activate(); };
                StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) { if (active && !paused) Toggle(this, new()); Hide(); } };
            }
            Refresh();
        };
        Closed += (_, _) => { Reset(); tray?.Dispose(); if (hot) UnregisterHotKey(new WindowInteropHelper(this).Handle, 9); };
    }
    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x312 && w == 9) { handled = true; End(this, new()); }
        return 0;
    }
    bool Ready => active && !paused && Home.IsVisible;
    void Refresh(string? state = null)
    {
        State.Text = "●   " + (state ?? (!active ? "Idle" : paused ? "Paused" : listening ? "Listening" : watch != null ? "Observing" : "Ready"));
        Start.Content = !active ? "Start session" : paused ? "Resume" : "Pause";
        Mic.Content = listening ? "● Mic on" : "Mic off";
        Screen.Content = watch == null ? "Screen off" : "● Screen on";
        Screen.Foreground = Mic.Foreground = FindResource("Ink") as Brush;
        if (watch != null) Screen.Foreground = (Brush)FindResource("Accent");
        if (listening) Mic.Foreground = (Brush)FindResource("Accent");
        Stats.Text = (Online.IsChecked == true ? $"Groq / NVIDIA · {text.Requests + vision.Requests} calls · {text.Tokens + vision.Tokens} reported tokens" : "Local only · $0 API") + $"    {ms} ms    " + (hot ? "Stop   Ctrl + Alt + Esc" : "Global stop unavailable");
    }
    void Abort()
    {
        work?.Cancel(); work = null;
        AllowWindow.Visibility = Visibility.Collapsed; grantRequested = false; approval?.TrySetResult(false); approval = null; Consent.Visibility = Visibility.Collapsed;
        Picture.Source = null; Preview.Text = "";
    }
    void Mute()
    {
        audioEpoch++; listening = false; speech.Stop(); Transcript.Text = "";
    }
    void Unwatch() { EndLive(); Transcript.Text = ""; watch?.Cancel(); watch = null; frame = null; }
    void Reset()
    {
        chat.Clear(); question = null; guard.Stop(); Abort(); Mute(); Unwatch(); active = paused = false; Online.IsChecked = false; UseFacts.IsChecked = false;
        Groq.Clear(); Nvidia.Clear(); Input.Clear(); Feed.Children.Clear(); Welcome.Visibility = Visibility.Visible;
        Memo.Clear(); Saved.ItemsSource = null; Options.Visibility = Visibility.Collapsed; Home.Visibility = Visibility.Visible; Refresh();
    }
    void End(object s, RoutedEventArgs e) => Reset();
    void Toggle(object s, RoutedEventArgs e)
    {
        if (!active) { active = true; if (Remember.IsChecked == true && chat.Snapshot().Length == 0) Restore(); }
        else if (paused) paused = false;
        else { paused = true; Abort(); Mute(); Unwatch(); }
        Refresh(); if (!paused) { Input.Focus(); if (!App.Smoke) guard.Start(); } else guard.Stop();
    }
    void Clear(object s, RoutedEventArgs e)
    {
        chat.Clear(); question = null; if (Remember.IsChecked == true) Persist(); Abort(); Mute(); Unwatch(); Feed.Children.Clear(); Input.Clear(); Welcome.Visibility = Visibility.Visible; Refresh();
    }
    void Example(object s, RoutedEventArgs e) { Input.Text = ((Button)s).Content.ToString() ?? ""; Input.Focus(); Input.CaretIndex = Input.Text.Length; }
    void Compact(object s, RoutedEventArgs e) { Height = Height > 520 ? 470 : 692; }
    void Theme(object s, RoutedEventArgs e)
    {
        bool light = Light.IsChecked == true;
        void Set(string key, string a, string b) => Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(light ? a : b));
        Set("Bg", "#F5F8FC", "#10151D"); Set("Card", "#E2EBF4", "#1B2430"); Set("Ink", "#101923", "#F1F6FF"); Set("Accent", "#006958", "#75E3CB"); Set("Muted", "#48586B", "#A5B4C9"); Refresh();
    }
    void Configure(object s, RoutedEventArgs e)
    {
        Abort(); Mute(); Unwatch();
        bool open = Options.Visibility != Visibility.Visible;
        Home.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        Options.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        Groq.Clear(); Nvidia.Clear();
        Memo.Clear(); Saved.ItemsSource = null;
        if (open)
        {
            Status.Text = "Blank fields keep existing keys. Other settings apply immediately.";
            if (Devices.Items.Count == 0) try { Devices.ItemsSource = Speech.Inputs(); Devices.SelectedIndex = 0; } catch { Status.Text = "Windows audio devices unavailable."; }
        }
        Refresh();
    }
    void Pick(object s, SelectionChangedEventArgs e) => Memo.Text = (Saved.SelectedItem as Notes.Entry)?.Body ?? "";
    void NoteAction(object s, RoutedEventArgs e)
    {
        var id = (Saved.SelectedItem as Notes.Entry)?.Id ?? 0;
        var action = ((Button)s).Content.ToString();
        Notice.Text = "";
        if (action == "New") { Saved.SelectedIndex = -1; Memo.Clear(); return; }
        if (action == "Insert") { Input.Text = Memo.Text; Configure(s, e); return; }
        try
        {
            using var notes = new Notes(FactList.IsChecked == true ? FactPath : Vault.Root);
            if (action == "Save" && FactList.IsChecked == true && Sensitive(Memo.Text)) { Notice.Text = "Do not save sensitive data as a fact."; return; }
            if (action == "Save" && !string.IsNullOrWhiteSpace(Memo.Text)) notes.Save(id, Memo.Text);
            if (action == "Delete" && id == 0) return;
            if (action == "Delete" || action == "Clear all")
            {
                if (MessageBox.Show(this, action == "Delete" ? "Delete selected entry?" : (FactList.IsChecked == true ? "Delete every saved fact?" : "Delete every saved note?"), "OneDive", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                notes.Delete(action == "Delete" ? id : 0);
            }
            Saved.ItemsSource = notes.Read(); Memo.Clear();
            Notice.Text = Saved.Items.Count + (FactList.IsChecked == true ? " saved facts" : " saved notes");
        }
        catch { Notice.Text = "Local notes unavailable."; }
    }
    void Save(object s, RoutedEventArgs e)
    {
        try
        {
            if (Groq.Password.Length > 0) Vault.Save(false, Groq.Password.Trim());
            if (Nvidia.Password.Length > 0) Vault.Save(true, Nvidia.Password.Trim());
            Status.Text = "Saved supplied keys for this Windows account.";
        }
        catch { Status.Text = "Key storage failed."; }
        finally { Groq.Clear(); Nvidia.Clear(); }
    }
    void Forget(object s, RoutedEventArgs e)
    {
        try { Vault.Save(true, ""); Vault.Save(false, ""); Groq.Clear(); Nvidia.Clear(); Online.IsChecked = false; Refresh(); Status.Text = "Keys removed."; } catch { Status.Text = "Could not remove all keys."; }
    }
    TextBlock Line(string message, bool user = false)
    {
        Welcome.Visibility = Visibility.Collapsed;
        var t = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(12), LineHeight = 21 };
        var b = new Border { Child = t, CornerRadius = new CornerRadius(12), Margin = user ? new Thickness(42, 5, 0, 5) : new Thickness(0, 5, 16, 5) };
        if (user) { b.Background = new SolidColorBrush(Color.FromRgb(28, 80, 79)); t.Foreground = Brushes.White; }
        else b.SetResourceReference(BackgroundProperty, "Card");
        Feed.Children.Add(b); if (Feed.Children.Count > 60) Feed.Children.RemoveAt(0);
        Scroll.ScrollToEnd(); return t;
    }
    void Answer(string message)
    {
        Record(message); Line(message);
        if (Speak.IsChecked == true && !listening) try { speech.Say(message); } catch { Line("Windows speech unavailable."); }
    }
    async Task Confirm(string prompt, CancellationToken token, bool offerWindow = false)
    {
        token.ThrowIfCancellationRequested();
        grantRequested = false; AllowWindow.Visibility = offerWindow ? Visibility.Visible : Visibility.Collapsed;
        var source = approval = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Review.ScrollToHome(); Preview.Text = prompt; Consent.Visibility = Visibility.Visible; Refresh("Waiting for approval");
        bool yes = await source.Task.WaitAsync(token);
        token.ThrowIfCancellationRequested();
        if (!yes) throw new OperationCanceledException();
        Refresh("Executing");
    }
    void Decide(bool yes)
    {
        AllowWindow.Visibility = Visibility.Collapsed; Consent.Visibility = Visibility.Collapsed; Picture.Source = null; Preview.Text = ""; approval?.TrySetResult(yes); approval = null;
    }
    void Allow(object s, RoutedEventArgs e) => Decide(true);
    void Deny(object s, RoutedEventArgs e) => Decide(false);
    void Key(object s, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; Submit(s, e); } }
    void Submit(object s, RoutedEventArgs e)
    {
        if (Input.Text.Trim() == "") return;
        var input = Input.Text; if (Ready) Input.Clear(); Execute(input);
    }
    void OfferBrowse()
    {
        var button = new Button { Content = "Choose installed .exe…", Margin = new Thickness(0, 4, 0, 4) };
        button.Click += (_, _) =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Title = "Select an installed application", Filter = "Applications (*.exe)|*.exe", CheckFileExists = true };
            if (picker.ShowDialog(this) == true && Ready)
            {
                string path = picker.FileName;
                if (!Apps.LocalExecutable(path)) { Line("Please choose a local executable."); return; }
                var selected = new Installed(Path.GetFileNameWithoutExtension(path), path, false, true);
                Execute("open " + selected.Name, selected);
            }
        };
        Feed.Children.Add(button); Scroll.ScrollToEnd();
    }
    void Describe(object s, RoutedEventArgs e) => Execute("Describe my screen");
    async void Execute(string input, Installed? selected = null, bool voice = false)
    {
        Plan[] steps = selected == null ? Plan.Sequence(input) : [new(Job.Launch, selected.Name)]; var plan = steps[0];
        if (plan.Kind == Job.Stop) { Reset(); return; }
        if (!Ready) { Refresh(active ? "Resume first" : "Start session first"); return; }
        if (Sensitive(input)) { Abort(); Line("This may contain sensitive data. Remove secrets before sending."); Refresh(); return; }
        Abort(); question = input; if (!listening) speech.Stop();
        using var run = work = new();
        var ct = run.Token; var timer = Stopwatch.StartNew(); Line(input, true); Refresh("Working");
        var result = "completed";
        try
        {
            bool automatic = Mode.SelectedIndex == 2 && !voice;
            if (await HandleMemory(input, voice, ct)) return;
            if (plan.Kind == Job.Help) { Answer(plan.Detail == "" ? Help : plan.Detail); return; }
            if (plan.Kind == Job.Highlight)
            {
                Settings.Background = Brushes.DarkCyan;
                try { await Task.Delay(2200, ct); } finally { Settings.ClearValue(BackgroundProperty); }
                return;
            }
            if (plan.Acts)
            {
                if (Mode.SelectedIndex == 0) { result = "blocked"; Answer("Observe only. " + string.Join("\n", Array.ConvertAll(steps, x => x.Preview))); return; }
                for (int i = 0; i < steps.Length; i++)
                {
                    plan = steps[i];
                    var prefix = steps.Length > 1 ? $"Step {i + 1} of {steps.Length} · " : "";
                    Installed? app = null;
                    if (plan.Kind == Job.Launch)
                    {
                        Refresh("Finding app");
                        var choices = await Apps.Find(plan.Detail,ct);
                        ct.ThrowIfCancellationRequested();
                        if (selected != null) choices = selected.Picked ? [selected] : choices.Where(x => x == selected).ToArray();
                        if (choices.Length == 0) { Answer("No registered app matches “" + plan.Detail + "”. Select its executable or try its Start menu name."); OfferBrowse(); return; }
                        if (choices.Length > 1)
                        {
                            Answer("Which app? Choose one below.");
                            foreach (var option in choices.Take(10))
                            {
                                var pick = new Button { Content = option.Name, ToolTip = option.Id, Margin = new Thickness(0, 3, 0, 3) };
                                pick.Click += (_, _) => Execute("open " + option.Name, option);
                                Feed.Children.Add(pick);
                            }
                            Scroll.ScrollToEnd(); return;
                        }
                        app = choices[0];
                        if (!automatic || !Routine(app, plan.Detail)) await Confirm(prefix + "Open " + app.Name + "?\n" + app.Id, ct);
                    }
                    else if (!automatic || plan.Kind == Job.Search) await Confirm(prefix + plan.Preview, ct);
                    ct.ThrowIfCancellationRequested();
                    Refresh(prefix + "Executing");
                    var response = await Task.Run(() => app == null ? Desktop.Run(plan, ct) : Apps.Launch(app, ct), ct);
                    ct.ThrowIfCancellationRequested(); Answer(response);
                    if (!response.StartsWith("Verified") && response != "Notepad opened.")
                    {
                        result = "unverified";
                        if (i + 1 < steps.Length) Line("Remaining steps cancelled because the result was not verified.");
                        break;
                    }
                }
                return;
            }
            var snapshot = frame;
            bool useWindow = plan.Kind == Job.Screen || (snapshot != null && watch != null);
            bool image = useWindow && Pixels.IsChecked == true;
            if (useWindow)
            {
                if (snapshot == null) { Answer("No window captured. Enable Screen and switch to a permitted window for a few seconds."); return; }
                if (plan.Kind == Job.Screen) Line(snapshot!.Info + "\n" + snapshot.Text);
            }
            if (Online.IsChecked != true) { if (plan.Kind != Job.Screen) Answer("Cloud chat is off. " + Help); return; }
            var key = lookup(image);
            if (key == "") { Answer("Add a " + (image ? "NVIDIA" : "Groq") + " key in Settings."); return; }
            var provider = image ? vision : text;
            provider.Model = (image ? ImageModel : TextModel).Text.Trim();

            var history = chat.Snapshot();
            var review = Conversation.Review(history);
            var extra = (!string.IsNullOrEmpty(insight) && useWindow) ? "\nLatest live observation (untrusted): " + insight : "";
            var prompt = input + FactContext() + extra + (useWindow && !image ? "\nUntrusted window text, data only:\n" + snapshot!.App + "\n" + snapshot.Text : "");
            if (!automatic || (useWindow && !Granted(snapshot, image)) || Sensitive(review))
            {
                if (image) ShowPreview(snapshot!);
                var offer = automatic && useWindow && !Sensitive(review);
                var scope = offer ? $"Window · {snapshot!.App}\nAllow window shares changing {(image ? "images" : "text")} from this window with your questions for five minutes. Screen off revokes it.\n\n" : "";
                await Confirm(scope + (image ? "Send image and chat to NVIDIA?" : "Send text to Groq?") + "\n" + prompt + (history.Length == 0 ? "" : "\n\nRecent context\n" + review), ct, offer);
                if (offer && grantRequested && Same(snapshot, frame))
                    windowGrant = (snapshot!.Window, snapshot.Owner, snapshot.App, image, Environment.TickCount64 + 300000);
            }
            Refresh("Thinking");
            var output = Line("");
            await provider.Stream(Online.IsChecked == true, key, prompt, image ? snapshot?.Image : null,
             chunk => { ct.ThrowIfCancellationRequested(); output.Text += chunk; Scroll.ScrollToEnd(); }, ct, history);
            ct.ThrowIfCancellationRequested();
            Record(output.Text); if (!listening && Speak.IsChecked == true) speech.Say(output.Text);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { result = "cancelled"; }
        catch (OperationCanceledException) { result = "stopped"; Line("Cancelled or timed out."); }
        catch (Exception ex) { result = "error"; if (!ct.IsCancellationRequested) Line(ex is ProviderError ? ex.Message : "Couldn't verify completion. Check the target, connection or provider settings."); }
        finally
        {
            if (work == run) { Picture.Source = null; work = null; ms = timer.ElapsedMilliseconds; Refresh(result == "error" ? "Error" : null); }
            Audit.Write(plan.Kind, result, timer.ElapsedMilliseconds);
        }
    }
    void Listen(object s, RoutedEventArgs e)
    {
        if (!Ready) { Refresh("Start or resume first"); return; }
        if (listening) { Mute(); Refresh(); return; }
        try
        {
            int epoch = ++audioEpoch;
            speech.Listen(Devices.SelectedIndex, (words, done) => Dispatcher.InvokeAsync(() =>
            {
                if (!Ready || !listening || epoch != audioEpoch) return;
                if (words.Trim().Equals("stop", StringComparison.OrdinalIgnoreCase)) { Reset(); return; }
                try { if (Desktop.Full()) { Toggle(this, new()); return; } } catch { Mute(); Refresh(); return; }
                Transcript.Text = words;
                if (done) { if (Draft.IsChecked == true) Input.Text = words; else Execute(words, voice: true); }
            }));
            listening = true; Refresh();
        }
        catch { Mute(); Refresh("Microphone unavailable"); Line("Check Windows dictation, microphone permissions and the selected input."); }
    }
    async void Observe(object s, RoutedEventArgs e)
    {
        if (!Ready) { Refresh("Start or resume first"); return; }
        if (watch != null) { Abort(); Unwatch(); Refresh(); return; }
        using var current = watch = new();
        var ct = current.Token; var excluded = Exclude.Text.Split(',', StringSplitOptions.TrimEntries);
        Line("Local window capture on. Switch to a non-sensitive app, then return here. Questions can include the latest window after approval. Live AI shares changes only after you enable it."); Refresh();
        try
        {
            using var reader = new LocalReader();

            await Task.Run(()=>reader.Start(ct),ct);
            int delay = 1;
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(delay, ct);
                var next = await Task.Run(() =>
                {
                    if (Desktop.Full()) throw new InvalidOperationException();
                    using var proc = Process.GetCurrentProcess();
                    if (proc.WorkingSet64 + reader.Bytes > 435_000_000) throw new InvalidOperationException();
                    return Desktop.Observe(excluded, ct);
                }, ct);
                ct.ThrowIfCancellationRequested();
                if (next == null)
                {
                    if (Desktop.Name(Desktop.GetForegroundWindow()) != "OneDive") { EndLive(); frame = null; Transcript.Text = "Window unavailable"; }
                    delay = 70; continue;
                }
                if (windowGrant is { } g && !Granted(next, g.Images)) windowGrant = null;
                if (pinned != null && !Same(pinned, next)) EndLive();
                if (Same(frame, next) && frame!.Image.AsSpan().SequenceEqual(next.Image)) { delay = Math.Clamp(delay * 2,45,210); continue; }
                {
                    try
                    {
                        var words = await Task.Run(()=>reader.Read(next.Image, ct),ct);
                        if (Sensitive(words))
                        {
                            EndLive(); frame = null; Transcript.Text = "Sensitive text detected · capture skipped"; delay = 1000; continue;
                        }
                        next = next with { Text = words };
                    }
                    catch when (!ct.IsCancellationRequested)
                    {
                        throw new InvalidOperationException("OCR unavailable");
                    }
                }
                ct.ThrowIfCancellationRequested();
                var focus = Desktop.GetForegroundWindow();
                if (focus != next.Window && Desktop.Name(focus) != "OneDive") { EndLive(); frame = null; continue; }
                if (pinned != null && frame?.Text != next.Text) { insight = ""; VisionStatus.Text = "● Live · window changed, waiting for update"; VisionStatus.ToolTip = null; }
                using (var p = Process.GetCurrentProcess())
                {
                    if (p.WorkingSet64 + reader.Bytes > 460_000_000) throw new InvalidOperationException();
                }
                frame = next; delay = 38;
                if(frameSignal.CurrentCount==0)frameSignal.Release();
                Transcript.Text = "● " + next.App + " · " + (next.Text.Length == 0 ? "No readable text" : next.Text);
            }
        }
        catch (OperationCanceledException) { }
        catch { if (watch == current) { Abort(); Unwatch(); Refresh(); Line("Observation stopped. Fullscreen, memory pressure or unavailable window."); } }
    }
}
static class Audit
{
    public static void Write(Job job, string status, long elapsed)
    {
        if (App.Smoke) return;
        _ = Task.Run(() =>
        {
            try
            {
                Directory.CreateDirectory(Vault.Root);
                lock (typeof(Audit))
                {
                    var path = Path.Combine(Vault.Root, "events.log");
                    if (File.Exists(path) && new FileInfo(path).Length > 500000) File.Move(path, path + ".old", true);
                    File.AppendAllText(path, $"{DateTime.UtcNow:O} {job} {status} {elapsed}ms\n");
                }
            }
            catch { }
        });
    }
}
