using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Fixed WinRT bridge for Windows 11. Only base64 JPEG bytes cross stdin.
// Captured text is data on stdout, never code or a command argument.
internal sealed class LocalReader : IDisposable
{
    const string Bridge = """
    $ErrorActionPreference='Stop'
    Add-Type -AssemblyName System.Runtime.WindowsRuntime
    $null=[Windows.Media.Ocr.OcrEngine,Windows.Foundation,ContentType=WindowsRuntime]
    $null=[Windows.Graphics.Imaging.BitmapDecoder,Windows.Foundation,ContentType=WindowsRuntime]
    $null=[Windows.Storage.Streams.InMemoryRandomAccessStream,Windows.Foundation,ContentType=WindowsRuntime]
    $m=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 -and $_.GetGenericArguments().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -like 'IAsyncOperation*' } | Select-Object -First 1
    function Wait-Operation($op,$type){$m.MakeGenericMethod($type).Invoke($null,@($op)).GetAwaiter().GetResult()}
    $ocr=[Windows.Media.Ocr.OcrEngine]::TryCreateFromUserProfileLanguages()
    if(!$ocr){exit 1}
    while($null -ne ($line=[Console]::ReadLine())){
      $stream=[Windows.Storage.Streams.InMemoryRandomAccessStream]::new()
      $writer=[Windows.Storage.Streams.DataWriter]::new($stream)
      $writer.WriteBytes([Convert]::FromBase64String($line))
      $null=Wait-Operation $writer.StoreAsync() ([uint32])
      $null=$writer.DetachStream()
      $writer.Dispose()
      $stream.Seek(0)
      $decoder=Wait-Operation ([Windows.Graphics.Imaging.BitmapDecoder]::CreateAsync($stream)) ([Windows.Graphics.Imaging.BitmapDecoder])
      $bmp=Wait-Operation $decoder.GetSoftwareBitmapAsync() ([Windows.Graphics.Imaging.SoftwareBitmap])
      $result=Wait-Operation $ocr.RecognizeAsync($bmp) ([Windows.Media.Ocr.OcrResult])
      $bmp.Dispose()
      $stream.Dispose()
      [Console]::WriteLine([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($result.Text)))
    }
    """;
    Process? proc;
    public long Bytes { get { if (proc == null || proc.HasExited) return 0; proc.Refresh(); return proc.WorkingSet64; } }
    public void Start(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (proc == null)
        {
            var config = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-Command", Bridge }) config.ArgumentList.Add(arg);
            proc = Process.Start(config)!;
            proc.BeginErrorReadLine();
        }
    }
    public async Task<string> Read(byte[] image,CancellationToken token){
        Start(token);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(5000);
        await proc!.StandardInput.WriteLineAsync(Convert.ToBase64String(image).AsMemory(), timeout.Token).ConfigureAwait(false);
        var line = await proc!.StandardOutput.ReadLineAsync(timeout.Token).ConfigureAwait(false) ?? throw new IOException("OCR unavailable");
        var text = Encoding.UTF8.GetString(Convert.FromBase64String(line));
        return text[..Math.Min(text.Length, 2400)];
    }
    public void Dispose()
    {
        if (proc == null) return;
        try { proc.StandardInput.Close(); if (!proc.HasExited) proc.Kill(); } catch { }
        proc.Dispose(); proc = null;
    }
}
