using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Diagnostics;

static class Live
{
    public static void Run(string test)
    {
        var app = new Application();
        var label = new TextBlock { Text = "OneDive test\nBLUE  728", Foreground = Brushes.White, FontSize = 50, Margin = new Thickness(50) };
        var w = new Window { Title = "OneDive validation", Width = 600, Height = 310, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Brushes.Navy, Content = label };
        var speech = new Speech();
        int exit = 0;
        w.ContentRendered += async (_, _) =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(140));
                var ct = timeout.Token;
                if (test == "mic" || test == "phrase")
                {
                    var heard = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    label.Text = "Say:  hello world\nLocal microphone test"; label.FontSize = 34;
                    speech.Listen(0, (words, done) =>
                    {
                        w.Dispatcher.InvokeAsync(() => label.Text = "Say: hello world\nHeard: " + words);
                        if (done) { Console.WriteLine("Final phrase recognized"); if (words.Contains("hello world", StringComparison.OrdinalIgnoreCase)) heard.TrySetResult(true); }
                    }, test == "phrase");
                    Console.WriteLine("Mic ready");
                    await heard.Task.WaitAsync(TimeSpan.FromSeconds(25));
                    Console.WriteLine("PASS local phrase matched");
                }
                else
                {
                    var handle = new WindowInteropHelper(w).Handle;
                    w.Activate(); await Task.Delay(600);
                    var frame = await Task.Run(() => Desktop.Observe([], ct, handle));
                    if (frame == null || frame.Window != handle) throw new Exception("Synthetic window unavailable");
                    Console.WriteLine("PASS real capture " + frame.Image.Length + " JPEG bytes");
                    label.Text = "OneDive test\nGREEN  312"; w.Background = Brushes.DarkGreen;
                    await Task.Delay(500);
                    var next = await Task.Run(() => Desktop.Observe([], ct, handle));
                    if (next == null || next.Image.SequenceEqual(frame.Image)) throw new Exception("Change undetected");
                    Console.WriteLine("PASS live screen change");
                    if(test=="perf"){
                        static void Report(string name,List<double> times){
                            times.Sort(); Console.WriteLine($"{name} n={times.Count} median {times[times.Count/2]:F2} ms p95 {times[(int)Math.Ceiling(times.Count*.95)-1]:F2} ms");
                        }
                        using var reader=new LocalReader();
                        var sw=Stopwatch.StartNew();
                        if(!(await reader.Read(frame.Image,ct)).Contains("728"))throw new Exception();
                        Console.WriteLine($"OCR startup {sw.Elapsed.TotalMilliseconds:F1} ms");
                        var capture=new List<double>();var ocr=new List<double>();var lookup=new List<double>();var verify=new List<double>();
                        for(int i=0;i<24;i++){
                            sw.Restart();var shot=await Task.Run(()=>Desktop.Observe([],ct,handle));
                            capture.Add(sw.Elapsed.TotalMilliseconds);
                            sw.Restart();var words=await reader.Read(i%2==0?shot!.Image:frame.Image,ct);
                            ocr.Add(sw.Elapsed.TotalMilliseconds);
                            if(!words.Contains(i%2==0?"312":"728"))throw new Exception();
                        }
                        Report("Synthetic window capture",capture);Report("OCR",ocr);
                        w.Hide();
                        for(int i=0;i<21;i++){
                            sw.Restart();
                            var choices=await Apps.Find("whatsapp",ct);
                            if(!choices.Any())throw new Exception();
                            if(i==0)Console.WriteLine($"First app lookup {sw.Elapsed.TotalMilliseconds:F1} ms");
                            else lookup.Add(sw.Elapsed.TotalMilliseconds);
                            sw.Restart();if(!await Task.Run(()=>Apps.ResolveShell(choices.Single(),ct,false)))throw new Exception("Registration failed");verify.Add(sw.Elapsed.TotalMilliseconds);
                        }
                        Report("App lookup",lookup);Report("Registration recheck",verify);
                        Console.WriteLine($"Combined working set {(Process.GetCurrentProcess().WorkingSet64+reader.Bytes)/1000000} MB");
                    }
                    if (test is "screen" or "ocr-live")
                    {
                        using var reader = new LocalReader();
                        var first = await reader.Read(frame.Image, ct);
                        var second = await reader.Read(next.Image, ct);
                        if (!first.Contains("728") || !second.Contains("312")) throw new Exception("OCR failed");
                        if (test == "ocr-live")
                        {
                            var panel = new MainWindow { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
                            panel.Show();
                            try
                            {
                                void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                Click(panel.Start); panel.Online.IsChecked = true; panel.watch = new();
                                panel.frame = next with { Text = second };
                                Click(panel.Live);
                                if (!panel.Preview.Text.Contains("312")) throw new Exception("Wrong preview");
                                var started = Stopwatch.StartNew();
                                Click(panel.ApproveButton);
                                while (panel.VisionStatus.ToolTip == null && started.ElapsedMilliseconds < 52000 && panel.Live.Content.ToString() != "Live AI") await Task.Delay(100, ct);
                                if (panel.VisionStatus.ToolTip is not string summary || string.IsNullOrWhiteSpace(summary)) throw new Exception("No summary");
                                Console.WriteLine("PASS live Groq result in " + started.ElapsedMilliseconds + "ms. Synthetic marker present: " + (summary.Contains("312") || summary.Contains("green", StringComparison.OrdinalIgnoreCase)));
                                Console.WriteLine("Combined sampled working set " + (Process.GetCurrentProcess().WorkingSet64 + reader.Bytes) / 1000000 + " MB");
                                Click(panel.Live);
                            }
                            finally { panel.Close(); }
                        }
                        Console.WriteLine("PASS changed numbers through Windows OCR. OCR helper " + reader.Bytes / 1000000 + " MB");
                    }
                    w.Hide();
                    if (test == "ai" || test == "vision")
                    {
                        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
                        foreach (bool image in test == "vision" ? new[] { true } : new[] { false, true })
                        {
                            try
                            {
                                var provider = new Provider(image, client);
                                if (image && test == "vision") provider.Model = "nvidia/nemotron-3.5-super-vl-120b-a12b";
                                var output = "";
                                await provider.Stream(true, Vault.Key(image), image ? "Return only the three-digit number on this test window." : "What was the numeric code I gave you? Return only the digits.", image ? frame.Image : null, x => output += x, ct, image ? [] : [new Turn("Remember the code 419.", "Okay.")]);
                                Console.WriteLine((image ? "NVIDIA vision" : "Groq context") + " " + (output.Contains(image ? "728" : "419") ? "PASS" : "unexpected response") + " tokens " + provider.Tokens);
                                if (!output.Contains(image ? "728" : "419")) exit = 1;
                            }
                            catch (Exception ex) { exit = 1; Console.WriteLine((image ? "NVIDIA" : "Groq") + " " + (ex is ProviderError ? ex.Message : ex.GetType().Name)); }
                        }
                    }
                }
            }
            catch (Exception ex) { Console.WriteLine(ex.GetType().Name + " " + ex.HResult + " at " + ex.TargetSite?.Name); exit = 1; }
            finally { speech.Stop(); Console.WriteLine("Peak working set " + Process.GetCurrentProcess().PeakWorkingSet64 / 1000000 + " MB"); w.Close(); }
        };
        app.Run(w); Environment.ExitCode = exit;
    }
}
