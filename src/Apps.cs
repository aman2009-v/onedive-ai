using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;

internal record Installed(string Name, string Id, bool Shell = true, bool Picked = false)
{
    public override string ToString() => Name;
}
internal static class Apps
{
    static string Key(string name) => new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    static dynamic Folder()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!)!;
        return shell.NameSpace("shell:AppsFolder");
    }
    public static bool LocalExecutable(string file) => file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathFullyQualified(file) && file.Length > 3 && file[1] == ':' && new DriveInfo(file[..3]).DriveType == DriveType.Fixed && File.Exists(file);
    // Share an in-flight index across commands. Cancelling a waiter never cancels another command's index.
    static readonly object gate=new();
    static Task<List<Installed>>? index;
    static long indexedAt;
    static Task<List<Installed>> Catalog(bool missing=false){
        lock(gate){
            if(index==null||index.IsFaulted||index.IsCanceled||
                (index.IsCompleted && Environment.TickCount64-indexedAt>(missing?3000:60000))){
                indexedAt=Environment.TickCount64;
                index=Task.Run(All);
            }
            return index;
        }
    }
    public static async Task Warm(){
        try{await Catalog().ConfigureAwait(false);}catch{/* Next explicit search retries. */}
    }
    public static async Task<Installed[]> Find(string name,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        var items=await Catalog().WaitAsync(ct).ConfigureAwait(false);
        var choices=Match(items,name);
        if(choices.Length==0){
            var fresh=await Catalog(true).WaitAsync(ct).ConfigureAwait(false);
            if(fresh!=items)choices=Match(fresh,name);
        }
        ct.ThrowIfCancellationRequested();
        return choices;
    }
    public static List<Installed> All()
    {
        var apps = new List<Installed>();
        dynamic items = Folder().Items();
        foreach (dynamic item in items)
        {
            try
            {
                string name = item.Name, id = item.Path;
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id)) apps.Add(new(name, id));
            }
            catch (COMException) { }
            finally { Marshal.ReleaseComObject(item); }
        }
        var known=apps.Select(a=>Key(a.Name)).ToHashSet();
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var root = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
            if (root == null) continue;
            foreach (var sub in root.GetSubKeyNames())
            {
                try
                {
                    using var entry = root.OpenSubKey(sub);
                    var file = (entry?.GetValue("") as string)?.Trim('"');
                    if (file == null || !LocalExecutable(file)) continue;
                    string name = Path.GetFileNameWithoutExtension(sub);
                    if (known.Add(Key(name))) apps.Add(new(name, file, false));
                }
                catch (UnauthorizedAccessException) { }
            }
        }
        return apps.Distinct().OrderBy(a => a.Name).ToList();
    }
    public static Installed[] Match(IEnumerable<Installed> catalog, string name)
    {
        var key = Key(name);
        if (key == "") return [];
        var exact = catalog.Where(x => Key(x.Name) == key).ToArray();
        if (exact.Length > 0) return exact;
        var matches = catalog.Where(x => Key(x.Name).Contains(key)).ToArray();
        var prefix = matches.Where(x => Key(x.Name).StartsWith(key, StringComparison.Ordinal)).ToArray();
        return prefix.Length > 0 ? prefix : matches;
    }
    internal static bool ResolveShell(Installed app,CancellationToken ct,bool invoke){
        dynamic folder=Folder();
        dynamic? item=null;
        try{
            try{item=folder.ParseName(app.Id);}catch(COMException){}
            if(item==null){
                foreach(dynamic candidate in folder.Items()){
                    if((string)candidate.Path==app.Id&&(string)candidate.Name==app.Name){item=candidate;break;}
                    Marshal.ReleaseComObject(candidate);
                    ct.ThrowIfCancellationRequested();
                }
            }
            if(item is null)return false;
            if((string)item.Path!=app.Id||(string)item.Name!=app.Name)return false;
            ct.ThrowIfCancellationRequested();
            if(invoke){if(Desktop.Full())return false;item.InvokeVerb();}
            return true;
        }finally{
            if(item!=null)Marshal.ReleaseComObject(item);
            Marshal.ReleaseComObject(folder);
        }
    }
    public static async Task<string> Launch(Installed app, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (Desktop.Full()) return "Paused for fullscreen.";
        if (app.Shell)
        {
            if (!ResolveShell(app,ct,true)) return "App registration changed. Try again.";
        }
        else
        {
            if (!LocalExecutable(app.Id) || (!app.Picked && !All().Contains(app))) return "App registration changed. Try again.";
            ct.ThrowIfCancellationRequested();
            Process.Start(new ProcessStartInfo(app.Id) { UseShellExecute = true })?.Dispose();
        }
        for (int i = 0; i < 28; i++)
        {
            await Task.Delay(i<8?25:140, ct);
            try
            {
                var h = Desktop.GetForegroundWindow();
                var proc = Desktop.Name(h);
                if (proc == "OneDive" || h == 0) continue;
                var name = Key(app.Name);
                var title = Key(System.Windows.Automation.AutomationElement.FromHandle(h).Current.Name);
                if (Key(proc) == name || title.EndsWith(name, StringComparison.Ordinal)) return "Verified foreground window · " + app.Name;
            }
            catch (Exception) when (!ct.IsCancellationRequested) { }
        }
        return "Requested " + app.Name + " from Windows. Foreground window unverified.";
    }
}
