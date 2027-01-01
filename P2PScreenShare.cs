// P2PScreenShare.exe: opens the room in a window and feeds it the PC's sound, minus Discord's.
// Build: build.cmd (uses the compiler that ships with Windows)
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Reflection;
using System.Text; using Microsoft.Win32; using System.Windows.Forms;
using System.Net; using System.Net.WebSockets;
using System.Drawing; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Threading;

// Only loads DLLs from Windows, never one planted next to the .exe.
[assembly: AssemblyTitle("P2P Screen Share")]
[assembly: AssemblyProduct("P2P Screen Share")]
[assembly: AssemblyDescription("Peer-to-peer screen sharing room")]
[assembly: AssemblyVersion(Room.AppVersion)]
[assembly: AssemblyFileVersion(Room.AppVersion)]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

[ComImport, Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAgileObject { }
[ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivateOp { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivateHandler { void ActivateCompleted(IActivateOp op); }
[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioClient {
  void Initialize(int mode, uint flags, long buffer, long period, IntPtr format, IntPtr session);
  void GetBufferSize(out uint n); void GetStreamLatency(out long n); void GetCurrentPadding(out uint n);
  void IsFormatSupported(int mode, IntPtr f, out IntPtr closest); void GetMixFormat(out IntPtr f);
  void GetDevicePeriod(out long a, out long b); void Start(); void Stop(); void Reset(); void SetEventHandle(IntPtr h);
  void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}
[ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, IntPtr key); void GetValue(IntPtr key, IntPtr value); void SetValue(ref PropertyKey key, IntPtr value); void Commit(); }
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PropertyKey { public Guid Group; public int Id; }
[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ICapture {
  void GetBuffer(out IntPtr data, out uint frames, out uint flags, out long pos, out long qpc);
  void ReleaseBuffer(uint frames); void GetNextPacketSize(out uint frames);
}
public class Handler : IActivateHandler, IAgileObject {
  public ManualResetEvent Done = new ManualResetEvent(false); public int Hr; public object Client;
  public void ActivateCompleted(IActivateOp op) { try { op.GetActivateResult(out Hr, out Client); } catch (Exception e) { Hr = e.HResult; } Done.Set(); }
}

static class Room {
  // Filled in by publish.cmd
  internal const string AppVersion = "1.0.7";
  const string Repository = "henriemategui/p2p-screen-share";      // owner/name on GitHub; empty = never checks for updates
  const string PublicKey = "<RSAKeyValue><Modulus>xEfjmEVO7x/KMmOGCtujA+r9FiF2xG+1Q95I3JPs8ztWv8+st3f+1pRKYBm5pZoNL8mxYCeUXrAWW7lc3/DinYyCH3MiMjvX2vekp46JRsYIoXKGGw78+TzrgzQ6qjbyUmCBWg81ailzn4fQK5pcGHYq1vxdO5RTrk3KTDmjIhs4ZBCtzAwPTF4I07t00CuSts2OSXHicmIaHECfCpcIa7HOajY/DRP5Zg58QO8+my8iWQXBHxziIRWpc+zTYSlnncp9b2IvjF3sBOEtkFTbqxYdUxljXq44BtbS0IMMSe70PIK4L+kE28b/SiVjlQhenBm7RAPaffnXpOEP7rka1sQxqijiCYZ+vCr4T2zvBA4iPgBP3BnADqhdso1GzloyCuVO5josmnmjRMVD3bbjde31eKT4Ez6/jlwINfRMeBZNIK9Yrxf525lO7sP1wC+1iVmBkL0rLoCGQCIQLY7rWBDgxhT1GY2yhqXUIbKywKP7cMPLW5h8t3Syh5A+fdoJ</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";     // only accepts versions signed by the matching private key
  static readonly string UpdateUrl = Repository == "" ? "" : "https://raw.githubusercontent.com/" + Repository + "/main/dist/";

  [DllImport("Mmdevapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode, PreserveSig = false)]
  static extern void ActivateAudioInterfaceAsync(string path, ref Guid iid, IntPtr prm, IActivateHandler h, out IActivateOp op);
  [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref Entry e);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref Entry e);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  struct Entry { public int size, usage, pid; public IntPtr heap; public int module, threads, parent, pri, flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe; }

  static readonly HashSet<string> excludedApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Discord.exe", "DiscordPTB.exe", "DiscordCanary.exe", "Vesktop.exe" };
  static string origin, basePath, policy; static byte[] page;

  // Main Discord process: 0 = closed, -1 = more than one open (Windows can only exclude one).
  static int FindDiscord() {
    var parents = new Dictionary<int, int>();
    var e = new Entry(); e.size = Marshal.SizeOf(typeof(Entry));
    IntPtr h = CreateToolhelp32Snapshot(2, 0);
    if (h == new IntPtr(-1)) return -1;
    try { if (Process32FirstW(h, ref e)) do { if (excludedApps.Contains(e.exe)) parents[e.pid] = e.parent; } while (Process32NextW(h, ref e)); }
    finally { CloseHandle(h); }
    int root = 0;
    foreach (var p in parents) if (!parents.ContainsKey(p.Value)) { if (root != 0) return -1; root = p.Key; }
    return root;
  }

  static IAudioClient OpenCapture(int pid) {
    IntPtr blob = Marshal.AllocHGlobal(12), prop = Marshal.AllocHGlobal(24), fmt = Marshal.AllocHGlobal(18);
    try {
      Marshal.WriteInt32(blob, 0, 1); Marshal.WriteInt32(blob, 4, pid); Marshal.WriteInt32(blob, 8, 1); // 1 = everything EXCEPT this process and its children
      for (int i = 0; i < 24; i++) Marshal.WriteByte(prop, i, 0);
      Marshal.WriteInt16(prop, 0, 65); Marshal.WriteInt32(prop, 8, 12); Marshal.WriteIntPtr(prop, 8 + IntPtr.Size, blob);
      var iid = typeof(IAudioClient).GUID; var hd = new Handler(); IActivateOp op;
      ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, prop, hd, out op);
      if (!hd.Done.WaitOne(5000)) throw new Exception("Windows did not respond");
      GC.KeepAlive(op); Marshal.ThrowExceptionForHR(hd.Hr);
      short[] w = { 1, 2, unchecked((short)48000), 0, unchecked((short)192000), 192000 >> 16, 4, 16, 0 }; // stereo PCM, 48 kHz, 16 bit
      Marshal.Copy(w, 0, fmt, 9);
      var c = (IAudioClient)hd.Client;
      c.Initialize(0, 0x80060000, 2000000, 0, fmt, IntPtr.Zero);
      return c;
    } finally { Marshal.FreeHGlobal(blob); Marshal.FreeHGlobal(prop); Marshal.FreeHGlobal(fmt); }
  }

  static void Notify(WebSocket ws, string text) {
    ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, CancellationToken.None).Wait();
  }
  static void StreamSound(WebSocket ws, bool everything) {
    bool notified = false;
    var closed = ws.ReceiveAsync(new ArraySegment<byte>(new byte[16]), CancellationToken.None);
    while (ws.State == WebSocketState.Open && !closed.IsCompleted) {
      int target = everything ? 0 : FindDiscord();
      if (target < 0) { if (!notified) Notify(ws, "discords"); notified = true; closed.WaitQuietly(2000); continue; }
      if (notified) Notify(ws, ""); notified = false;
      int self = Process.GetCurrentProcess().Id;
      var c = OpenCapture(target > 0 ? target : self);
      var ev = new AutoResetEvent(false);
      try {
        c.SetEventHandle(ev.SafeWaitHandle.DangerousGetHandle());
        object o; var iid = typeof(ICapture).GUID; c.GetService(ref iid, out o); var cap = (ICapture)o;
        c.Start(); int lastCheck = Environment.TickCount;
        while (!closed.IsCompleted) {
          if (Environment.TickCount - lastCheck > 500) { lastCheck = Environment.TickCount; if (!everything && FindDiscord() != target) break; } // Discord opened or closed
          ev.WaitOne(100); uint n; cap.GetNextPacketSize(out n);
          while (n > 0) {
            IntPtr d; uint f; long a, b; cap.GetBuffer(out d, out n, out f, out a, out b);
            var buf = new byte[n * 4]; if ((f & 2) == 0) Marshal.Copy(d, buf, 0, buf.Length);
            cap.ReleaseBuffer(n);
            ws.SendAsync(new ArraySegment<byte>(buf), WebSocketMessageType.Binary, true, CancellationToken.None).Wait();
            cap.GetNextPacketSize(out n);
          }
        }
        c.Stop();
      } finally { Marshal.FinalReleaseComObject(c); ev.Dispose(); }
    }
  }
  static void WaitQuietly(this System.Threading.Tasks.Task t, int ms) { try { t.Wait(ms); } catch { } }

  static void Respond(HttpListenerContext x) {
    try {
      string route = x.Request.Url.AbsolutePath;
      if (route == basePath + "sound" && x.Request.IsWebSocketRequest && x.Request.Headers["Origin"] == origin) { // no other site can listen
        using (var ws = x.AcceptWebSocketAsync(null).Result.WebSocket) StreamSound(ws, x.Request.Url.Query == "?all");
        return;
      }
      if (route == basePath + "version" && x.Request.HttpMethod == "GET") { Reply(x, 200, AppVersion + "|" + newVersion); return; }
      if (route == basePath + "preferences" && x.Request.HttpMethod == "GET") { Reply(x, 200, LoadPreferences()); return; }
      if (route == basePath + "preferences" && x.Request.HttpMethod == "POST" && x.Request.Headers["Origin"] == origin) { SavePreferences(ReadBody(x, 1048576)); Reply(x, 200, "ok"); return; }
      if (route == basePath + "claim" && x.Request.HttpMethod == "POST" && x.Request.Headers["Origin"] == origin) { Reply(x, 200, Claim(ReadBody(x, 64)) ? "ok" : "busy"); return; }
      if (route == basePath + "window" && x.Request.HttpMethod == "POST" && x.Request.Headers["Origin"] == origin) { TitleBar.Look(ReadBody(x, 16)); Reply(x, 200, "ok"); return; }
      if (route == basePath + "check" && x.Request.HttpMethod == "POST" && x.Request.Headers["Origin"] == origin) {
        try { if (UpdateUrl == "") throw new Exception(); CheckForUpdate(); } catch { Reply(x, 500, "failed"); return; }
        Reply(x, 200, "ok"); return;
      }
      if (route == basePath + "update" && x.Request.HttpMethod == "POST" && x.Request.Headers["Origin"] == origin) {
        try { Update(); } catch (InvalidDataException) { Reply(x, 500, "mismatch"); return; } catch (Exception) { Reply(x, 500, "failed"); return; }
        Reply(x, 200, "ok"); Thread.Sleep(800);   // time to tell the room we will be right back
        TerminateJobObject(job, 0); return;       // closes the window; Main cleans up and opens the new version
      }
      if (route == basePath && x.Request.HttpMethod == "GET") {
        Claim("");   // back on the start screen: no room is open here
        x.Response.ContentType = "text/html; charset=utf-8"; x.Response.Headers["Cache-Control"] = "no-store";
        x.Response.Headers["Content-Security-Policy"] = policy;
        x.Response.Headers["X-Frame-Options"] = "DENY"; x.Response.Headers["X-Content-Type-Options"] = "nosniff";
        x.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin"; x.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
        x.Response.OutputStream.Write(page, 0, page.Length);
      } else x.Response.StatusCode = 404;
      x.Response.Close();
    } catch (Exception) { try { x.Response.Abort(); } catch { } }
  }

  // Allows only the exact script and style inside the .exe; any other code is blocked.
  static string Hash(string html, string tag) {
    int a = html.IndexOf("<" + tag + ">") + tag.Length + 2, b = html.IndexOf("</" + tag + ">", a);
    using (var sha = System.Security.Cryptography.SHA256.Create())
      return "'sha256-" + Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(html.Substring(a, b - a)))) + "'";
  }
  // ---------- saved preferences ----------
  // One small file, encrypted by Windows for this user. "Erase saved data" removes it.
  static readonly string preferences = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "P2PScreenShare", "preferences.dat");
  static readonly object preferencesLock = new object(); static Mutex claimed;

  static string ReadBody(HttpListenerContext x, int limit) {
    using (var body = new MemoryStream()) {
      var b = new byte[4096]; int n;
      while ((n = x.Request.InputStream.Read(b, 0, b.Length)) > 0) { body.Write(b, 0, n); if (body.Length > limit) throw new Exception("request too large"); }
      return Encoding.UTF8.GetString(body.ToArray());
    }
  }
  static string LoadPreferences() {
    lock (preferencesLock) try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(preferences), null, DataProtectionScope.CurrentUser)); } catch { return ""; }
  }
  static void SavePreferences(string text) {
    lock (preferencesLock) {
      var folder = Path.GetDirectoryName(preferences);
      if (text == "") { File.Delete(preferences); if (Directory.Exists(folder)) Directory.Delete(folder); return; }
      Directory.CreateDirectory(folder);
      File.WriteAllBytes(preferences, ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser));
    }
  }
  // Only one window at a time may use an identity saved for a room. Windows frees the claim if the program ends.
  static bool Claim(string room) {
    lock (preferencesLock) {
      if (claimed != null) { claimed.Dispose(); claimed = null; }
      if (!System.Text.RegularExpressions.Regex.IsMatch(room, @"^[\w-]{24}\z")) return false;
      bool isNew; var m = new Mutex(false, @"Local\P2PScreenShare-" + room, out isNew);
      if (isNew) claimed = m; else m.Dispose();
      return isNew;
    }
  }
  // ---------- update ----------
  static volatile string newVersion = ""; static string newHash, startNext; static bool restart; static IntPtr job;
  static readonly object updateLock = new object();

  static byte[] Download(string url, int limit, string accept = null) {
    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
    var q = (HttpWebRequest)WebRequest.Create(url); q.AllowAutoRedirect = false; q.Timeout = q.ReadWriteTimeout = 15000; q.UserAgent = "P2PScreenShare"; q.Accept = accept;
    using (var resp = (HttpWebResponse)q.GetResponse()) using (var input = resp.GetResponseStream()) using (var output = new MemoryStream()) {
      if (resp.StatusCode != HttpStatusCode.OK) throw new Exception("unexpected response from GitHub");
      var b = new byte[65536]; int n;
      while ((n = input.Read(b, 0, b.Length)) > 0) { output.Write(b, 0, n); if (output.Length > limit) throw new Exception("file too large"); }
      return output.ToArray();
    }
  }
  // GitHub keeps serving old copies of a branch for about 5 minutes. The address of the newest commit has no old copies.
  static volatile string files = UpdateUrl;
  static void FindFiles() {
    files = UpdateUrl;
    try {
      var commit = Encoding.ASCII.GetString(Download("https://api.github.com/repos/" + Repository + "/commits/main", 4096, "application/vnd.github.sha")).Trim();
      if (System.Text.RegularExpressions.Regex.IsMatch(commit, @"^[0-9a-f]{40}\z")) files = UpdateUrl.Replace("/main/", "/" + commit + "/");
    } catch { }   // too many questions from this network: use the branch
  }
  // update.txt: version, SHA-256 of the .exe and a signature over both, one per line.
  static void CheckForUpdate() {
    FindFiles();
    var l = Encoding.ASCII.GetString(Download(files + "update.txt", 4096)).Replace("\r", "").Split('\n');
    if (l.Length < 3 || !System.Text.RegularExpressions.Regex.IsMatch(l[0], @"^\d{1,5}\.\d{1,5}\.\d{1,5}\z") || !System.Text.RegularExpressions.Regex.IsMatch(l[1], @"^[0-9a-f]{64}\z")) return;
    using (var rsa = new System.Security.Cryptography.RSACng()) {
      rsa.FromXmlString(PublicKey);
      if (!rsa.VerifyData(Encoding.ASCII.GetBytes("P2PScreenShare|" + l[0] + "|" + l[1]), Convert.FromBase64String(l[2]),
        System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pss)) return;
    }
    if (new Version(l[0]) <= new Version(AppVersion)) return;    // never goes back to an older version
    lock (updateLock) { newHash = l[1]; newVersion = l[0]; }
  }
  static void Update() {
    lock (updateLock) {
      if (restart || newVersion == "") return;
      var bytes = Download(files + "P2PScreenShare.exe", 50000000);
      using (var sha = System.Security.Cryptography.SHA256.Create())
        if (BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLower() != newHash) throw new InvalidDataException();
      string exePath = Assembly.GetExecutingAssembly().Location;
      // .NET obeys a file with this name next to the program. We never create one.
      if (File.Exists(exePath + ".config") || File.Exists(Path.Combine(Path.GetDirectoryName(exePath), "P2PScreenShare-" + newVersion + ".exe.config"))) throw new Exception("unexpected .config file");
      string newFile = exePath + ".new", oldFile = exePath + ".old";
      File.Delete(oldFile); File.WriteAllBytes(newFile, bytes);
      try { File.Move(exePath, oldFile); } catch { File.Delete(newFile); throw; }   // Windows allows renaming a running program
      // A name with the version in it follows the version. Any other name stays as it is.
      string folder = Path.GetDirectoryName(exePath), renamed = Path.Combine(folder, "P2PScreenShare-" + newVersion + ".exe");
      startNext = System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(exePath), @"^P2PScreenShare-\d+\.\d+\.\d+\.exe\z") && !File.Exists(renamed) ? renamed : exePath;
      try { File.Move(newFile, startNext); } catch { File.Move(oldFile, exePath); File.Delete(newFile); throw; }
      restart = true;
    }
  }
  static IEnumerable<string> Previous(string exePath) {
    yield return exePath + ".old"; yield return exePath + ".velho";
    foreach (var f in Directory.GetFiles(Path.GetDirectoryName(exePath), "P2PScreenShare-*.exe.old"))
      if (System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), @"^P2PScreenShare-\d+\.\d+\.\d+\.exe\.old\z")) yield return f;
  }
  static void Reply(HttpListenerContext x, int code, string text) {
    var b = Encoding.UTF8.GetBytes(text);
    x.Response.StatusCode = code; x.Response.ContentType = "text/plain; charset=utf-8"; x.Response.Headers["Cache-Control"] = "no-store";
    x.Response.Headers["X-Content-Type-Options"] = "nosniff"; x.Response.Close(b, true);
  }

  static HttpListener Serve() {
    var html = Encoding.UTF8.GetString(page).Replace("\r\n", "\n");
    policy = "script-src " + Hash(html, "script") + "; style-src " + Hash(html, "style") + "; object-src 'none'; frame-src 'none'; worker-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'; require-trusted-types-for 'script'; trusted-types 'none'";
    // Secret address on every launch: other sites and other users of this PC cannot find the page or the sound.
    var secret = new byte[16]; using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(secret);
    basePath = "/" + BitConverter.ToString(secret).Replace("-", "").ToLower() + "/";
    var random = new Random();
    for (int i = 0; ; i++) {
      var l = new HttpListener(); origin = "http://localhost:" + random.Next(20000, 60000); l.Prefixes.Add(origin + "/"); // reachable from this PC only
      try { l.Start(); } catch (HttpListenerException) { if (i > 50) throw; continue; }
      var t = new Thread(delegate() { while (true) { var x = l.GetContext(); var a = new Thread(delegate() { Respond(x); }); a.IsBackground = true; a.Start(); } });
      t.IsBackground = true; t.Start(); return l;
    }
  }

  // ---------- window, processes and cleanup ----------
  [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr a, string n);
  [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, IntPtr info, int length);
  [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);
  [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job, uint code);

  // ---------- our own icon and taskbar button, instead of the browser's ----------
  delegate bool EachWindow(IntPtr window, IntPtr arg);
  [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow each, IntPtr arg);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
  [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr LoadImageW(IntPtr module, IntPtr id, int kind, int width, int height, uint flags);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr GetModuleHandleW(string name);
  [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
  [DllImport("shell32.dll", PreserveSig = false)] static extern void SHGetPropertyStoreForWindow(IntPtr window, ref Guid iid, out IPropertyStore store);

  static void Identify(IntPtr window, string exePath) {
    var iid = typeof(IPropertyStore).GUID; IPropertyStore store; SHGetPropertyStoreForWindow(window, ref iid, out store);
    var values = new[] { "\"" + exePath + "\"", exePath + ",0", "P2P Screen Share", "P2PScreenShare" };   // relaunch command, icon, name and taskbar id
    for (int i = 0; i < values.Length; i++) {
      var key = new PropertyKey { Group = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = i + 2 };
      IntPtr text = Marshal.StringToCoTaskMemUni(values[i]), value = Marshal.AllocHGlobal(24);
      try { for (int b = 0; b < 24; b++) Marshal.WriteByte(value, b, 0); Marshal.WriteInt16(value, 31); Marshal.WriteIntPtr(value, 8, text); store.SetValue(ref key, value); }
      finally { Marshal.FreeHGlobal(value); Marshal.FreeCoTaskMem(text); }
    }
    store.Commit(); Marshal.FinalReleaseComObject(store);
  }
  static void KeepIcon(Process browser, string exePath) {
    IntPtr module = GetModuleHandleW(null), id = new IntPtr(32512), old;
    var icons = new[] { LoadImageW(module, id, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0), LoadImageW(module, id, 1, GetSystemMetrics(11) * 2, GetSystemMetrics(12) * 2, 0) };   // small, big
    var known = new HashSet<IntPtr>();
    while (!browser.HasExited) {
      EnumWindows(delegate(IntPtr window, IntPtr arg) {
        int pid; GetWindowThreadProcessId(window, out pid);
        if (pid != browser.Id || !IsWindowVisible(window)) return true;
        try { if (known.Add(window)) Identify(window, exePath); } catch { }
        for (int kind = 0; kind < 2; kind++) {   // the browser puts its own icon back when the page loads
          SendMessageTimeoutW(window, 0x7F, new IntPtr(kind), IntPtr.Zero, 2, 500, out old);
          if (icons[kind] != IntPtr.Zero && old != icons[kind]) SendMessageTimeoutW(window, 0x80, new IntPtr(kind), icons[kind], 2, 500, out old);
        }
        return true;
      }, IntPtr.Zero);
      Thread.Sleep(known.Count == 0 ? 50 : 1000);
    }
  }

  static bool IsPortuguese { get { return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt"; } }
  static string FindBrowser() {
    foreach (var app in new[] { @"Microsoft\Edge\Application\msedge.exe", @"Google\Chrome\Application\chrome.exe" })
      foreach (var v in new[] { "ProgramFiles(x86)", "ProgramW6432", "LocalAppData" }) {
        var root = Environment.GetEnvironmentVariable(v);
        if (root != null && File.Exists(Path.Combine(root, app))) return Path.Combine(root, app);
      }
    throw new Exception(IsPortuguese ? "Não encontrei o Edge nem o Chrome neste PC." : "Could not find Edge or Chrome on this PC.");
  }
  // The lock file prevents deleting the folder of another open room ("trava" is the name used by 1.0.0).
  static bool DeleteProfile(string folder) {
    try {
      if (Directory.Exists(folder)) { File.Delete(Path.Combine(folder, "lock")); File.Delete(Path.Combine(folder, "trava")); Directory.Delete(folder, true); }
      foreach (var browser in new[] { @"Microsoft\Edge", @"Google\Chrome" }) // only the temporary profile, which is named after the folder
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + browser + @"\PreferenceMACs\" + Path.GetFileName(folder), false);
      // Edge also stores a value named after the MD5 of this profile's path.
      using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Edge\PrefsEnclave", true)) if (k != null)
        using (var md5 = System.Security.Cryptography.MD5.Create()) {
          var hash = md5.ComputeHash(Encoding.UTF8.GetBytes(Path.Combine(folder, Path.GetFileName(folder), "Secure Preferences")));
          k.DeleteValue("ev_" + BitConverter.ToString(hash).Replace("-", "").ToLower(), false);
        }
      return true;
    } catch { return false; }
  }

  [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint flags);
  [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int size, out int used);
  // True when started with "Run as administrator". The browser would get the same power, so a flaw in it would reach the whole PC.
  static bool IsElevated() {
    int kind, used; using (var me = System.Security.Principal.WindowsIdentity.GetCurrent()) return GetTokenInformation(me.Token, 18, out kind, 4, out used) && kind == 2;
  }

  [STAThread] static void Main() {
    SetDefaultDllDirectories(0x800);   // from here on, DLLs come only from Windows
    if (IsElevated()) {
      MessageBox.Show(IsPortuguese ? "Abra o programa normalmente, sem usar \"Executar como administrador\". Ele não precisa disso, e assim é mais seguro." : "Open the program normally, without \"Run as administrator\". It does not need it, and this is safer.", "P2P Screen Share", MessageBoxButtons.OK, MessageBoxIcon.Information);
      return;
    }
    string folder = null, exePath = Assembly.GetExecutingAssembly().Location; FileStream lockFile = null;
    try {
      foreach (var leftover in Directory.GetDirectories(Path.GetTempPath(), "P2PScreenShare-*"))
        if (System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(leftover), "^P2PScreenShare-[0-9a-f]{32}$")) DeleteProfile(leftover); // leftovers from a power cut
      using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html")) { page = new byte[r.Length]; r.Read(page, 0, page.Length); }
      var background = new Thread(delegate() {
        foreach (var previous in Previous(exePath)) // the previous version may still be closing; 1.0.0 used the second name
          for (int i = 0; i < 50 && File.Exists(previous); i++) { try { File.Delete(previous); } catch { Thread.Sleep(200); } }
        while (UpdateUrl != "") { try { CheckForUpdate(); } catch { } Thread.Sleep(30 * 60 * 1000); }
      });
      background.IsBackground = true; background.Start();
      var exe = FindBrowser();
      Serve();
      folder = Path.Combine(Path.GetTempPath(), "P2PScreenShare-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
      // No account, sync, password, autofill or welcome prompts in this temporary profile.
      var profile = Path.Combine(folder, Path.GetFileName(folder)); Directory.CreateDirectory(profile);
      File.WriteAllText(Path.Combine(profile, "Preferences"), "{\"signin\":{\"allowed\":false,\"allowed_on_next_startup\":false},\"credentials_enable_service\":false,\"autofill\":{\"enabled\":false,\"profile_enabled\":false,\"credit_card_enabled\":false},\"translate\":{\"enabled\":false},\"browser\":{\"has_seen_welcome_page\":true}}");
      lockFile = new FileStream(Path.Combine(folder, "lock"), FileMode.Create, FileAccess.Write, FileShare.None);
      // If this program ends in any way, Windows closes the window with it.
      job = CreateJobObject(IntPtr.Zero, null);
      var info = Marshal.AllocHGlobal(144); for (int i = 0; i < 144; i++) Marshal.WriteByte(info, i, 0);
      Marshal.WriteInt32(info, 16, 0x2000); SetInformationJobObject(job, 9, info, 144); Marshal.FreeHGlobal(info);
      var p = Process.Start(new ProcessStartInfo(exe, "--app=" + origin + basePath + " --user-data-dir=\"" + folder + "\" --profile-directory=" + Path.GetFileName(folder) + " --window-size=1100,750 --no-first-run --no-default-browser-check"
        + " --disable-sync --disable-extensions --disable-background-mode --disable-background-networking --disable-component-update --do-not-de-elevate"
        + " --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows" // keeps streaming while minimized
        + " --disable-features=Translate,msImplicitSignin,CalculateNativeWinOcclusion,UseEcoQoSForBackgroundProcess --hide-crash-restore-bubble --autoplay-policy=no-user-gesture-required") { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory });
      AssignProcessToJobObject(job, p.Handle);
      var icon = new Thread(delegate() { try { KeepIcon(p, exePath); } catch { } }); icon.IsBackground = true; icon.Start();
      var bar = new Thread(delegate() { try { TitleBar.Run(p); } catch { } }); bar.SetApartmentState(ApartmentState.STA); bar.IsBackground = true; bar.Start();
      p.WaitForExit();
    } catch (Exception e) { MessageBox.Show(e.GetBaseException().Message, "P2P Screen Share", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    finally {
      if (job != IntPtr.Zero) TerminateJobObject(job, 0);
      if (lockFile != null) lockFile.Dispose();
      for (int i = 0; folder != null && i < 50 && !DeleteProfile(folder); i++) Thread.Sleep(200);
    }
    if (claimed != null) claimed.Dispose();
    if (restart) Process.Start(new ProcessStartInfo(startNext) { UseShellExecute = false });
  }
}

// Our own title bar, painted over the browser's. Clicks go through it to the real one, so moving, resizing, snapping and the
// three Windows buttons keep working exactly as Windows does them. Only the notification-area button is ours.
class TitleBar : Form {
  struct Box { public int Left, Top, Right, Bottom; }
  delegate bool EachWindow(IntPtr window, IntPtr arg);
  delegate void WindowEvent(IntPtr hook, uint what, IntPtr window, int item, int child, uint thread, uint time);
  [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow each, IntPtr arg);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
  [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint which);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
  [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box box);
  [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int how);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessageW(IntPtr window, uint message, IntPtr w, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string kind, string title);
  [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int index);
  [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtrW(IntPtr window, int index, IntPtr value);
  [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WindowEvent call, uint pid, uint thread, uint flags);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int what, out Box box, int size);
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

  static volatile bool dark; static volatile bool portuguese; static volatile TitleBar bar;
  // Comes from the page: "light" or "dark", and the language.
  internal static void Look(string look) {
    dark = look.StartsWith("dark"); portuguese = look.EndsWith("pt");
    var b = bar; if (b != null) try { b.BeginInvoke(new MethodInvoker(b.Recolor)); } catch { }
  }
  internal static void Run(Process browser) {
    IntPtr found = IntPtr.Zero;
    while (found == IntPtr.Zero && !browser.HasExited) {
      EnumWindows(delegate(IntPtr w, IntPtr arg) {
        int pid; GetWindowThreadProcessId(w, out pid); Box b;
        if (pid == browser.Id && IsWindowVisible(w) && (GetWindowLongW(w, -16) & 0xC00000) == 0xC00000 && GetWindowRect(w, out b) && b.Right - b.Left > 200) { found = w; return false; }
        return true;
      }, IntPtr.Zero);
      if (found == IntPtr.Zero) Thread.Sleep(15);
    }
    if (found == IntPtr.Zero) return;
    var face = new TitleBar(found, browser.Id, null); face.button = new TitleBar(found, browser.Id, face);
    face.CreateControl(); var h = face.Handle; h = face.button.Handle; bar = face;
    face.Recolor(); face.Begin(); Application.Run();
  }

  readonly IntPtr window; readonly TitleBar face; TitleBar button; readonly int pid;
  readonly WindowEvent moved; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
  NotifyIcon tray; ToolTip tip; Font font; int dpi, hover = -1; bool active, zoomed, hidden, shown; Rectangle place, corner; Icon logo;

  TitleBar(IntPtr window, int pid, TitleBar face) {
    this.window = window; this.pid = pid; this.face = face; moved = delegate { Follow(); };
    FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true;
    if (face != null) { Cursor = Cursors.Default; Click += delegate { face.ToTray(); }; tip = new ToolTip(); AccessibleRole = AccessibleRole.PushButton; }
  }
  protected override bool ShowWithoutActivation { get { return true; } }
  protected override CreateParams CreateParams {
    get { var c = base.CreateParams; c.ExStyle |= 0x08000080 | (face == null ? 0x80020 : 0); return c; }   // no focus, no taskbar button; the bar also lets clicks through
  }
  [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
  protected override void OnHandleCreated(EventArgs e) {
    base.OnHandleCreated(e);
    if (face == null) SetLayeredWindowAttributes(Handle, 0, 255, 2);
    SetWindowLongPtrW(Handle, -8, window);   // always right above the browser's window, and minimized with it
  }
  void Begin() {
    SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, moved, (uint)pid, 0, 0);   // moved or resized
    SetWinEventHook(0x8002, 0x8003, IntPtr.Zero, moved, (uint)pid, 0, 0);   // shown or hidden
    SetWinEventHook(3, 3, IntPtr.Zero, moved, 0, 0, 0);                     // another window in front
    timer.Interval = 50; timer.Tick += delegate { Follow(); }; timer.Start(); Follow();
  }
  static Color Paper { get { return dark ? Color.FromArgb(0x24, 0x1c, 0x17) : Color.FromArgb(0xf3, 0xea, 0xdb); } }
  static Color Ink { get { return dark ? Color.FromArgb(0xf0, 0xe4, 0xd2) : Color.FromArgb(0x3b, 0x2f, 0x26); } }
  static Color Soft { get { return dark ? Color.FromArgb(0xa3, 0x92, 0x7f) : Color.FromArgb(0x8a, 0x79, 0x6a); } }
  static Color Raised { get { return dark ? Color.FromArgb(0x3d, 0x31, 0x28) : Color.FromArgb(0xe4, 0xd6, 0xc0); } }
  void Recolor() {
    BackColor = button.BackColor = Paper;
    int edge = ColorTranslator.ToWin32(Paper); DwmSetWindowAttribute(window, 35, ref edge, 4);
    button.Text = button.AccessibleName = portuguese ? "Minimizar para perto do relógio" : "Minimize to the notification area"; button.tip.SetToolTip(button, button.Text);
    Invalidate(); button.Invalidate();
  }
  void Follow() {
    if (!IsWindow(window)) { timer.Stop(); if (tray != null) tray.Dispose(); Application.ExitThread(); return; }
    Box w, page; IntPtr content = FindWindowExW(window, IntPtr.Zero, "Chrome_RenderWidgetHostHWND", null);
    bool visible = !hidden && IsWindowVisible(window) && !IsIconic(window);
    int d = (int)GetDpiForWindow(window), height = 30 * d / 96;
    if (!visible || DwmGetWindowAttribute(window, 9, out w, 16) != 0) { Display(false); return; }
    var screen = Screen.FromHandle(window).Bounds; var area = Rectangle.FromLTRB(w.Left, w.Top, w.Right, w.Bottom); if (IsZoomed(window)) area.Intersect(screen);
    if (content != IntPtr.Zero && GetWindowRect(content, out page)) {
      if (page.Top - area.Top < 8) { Display(false); return; }   // a video in full screen
      height = Math.Min(page.Top - area.Top, height + 4);
    }
    int slot = 46 * d / 96; var next = new Rectangle(area.Left, area.Top, area.Width, height);
    var at = Cursor.Position; int over = -1;
    if (at.Y >= next.Top && at.Y < next.Bottom && at.X < next.Right && at.X >= next.Right - 3 * slot) over = (next.Right - 1 - at.X) / slot;
    var front = GetForegroundWindow() == window; var big = IsZoomed(window);
    if (d != dpi) { dpi = d; font = new Font("Constantia", 15f * d / 96, FontStyle.Regular, GraphicsUnit.Pixel); logo = Icon.FromHandle(Room.LoadImageW(Room.GetModuleHandleW(null), new IntPtr(32512), 1, 16 * d / 96, 16 * d / 96, 0)); button.dpi = d; }
    if (next != place) {
      place = next; corner = new Rectangle(next.Right - 4 * slot, next.Top, slot, height);
      SetWindowPos(Handle, IntPtr.Zero, next.X, next.Y, next.Width, next.Height, 0x14);
      SetWindowPos(button.Handle, IntPtr.Zero, corner.X, corner.Y, slot, height, 0x14);
      Invalidate(); button.Invalidate();
    }
    bool overButton = corner.Contains(at); if (overButton != (button.hover == 3)) { button.hover = overButton ? 3 : -1; button.Invalidate(); }
    if (overButton) over = 3;
    if (over != hover || front != active || big != zoomed) { hover = over; active = button.active = front; zoomed = big; Invalidate(); button.Invalidate(); }
    Display(true); Raise();
  }
  // Windows can leave us behind the browser's window, for example after maximizing it.
  void Raise() {
    foreach (var f in new[] { this, button }) {
      var above = f.Handle; while (above != IntPtr.Zero && above != window) above = GetWindow(above, 2);
      if (above == window) continue;
      SetWindowPos(f.Handle, GetWindow(window, 3), 0, 0, 0, 0, 0x213);
    }
  }
  void Display(bool on) {
    if (on == shown) return; shown = on;
    foreach (var f in new[] { this, button }) ShowWindow(f.Handle, on ? 4 : 0);
    if (on) { SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x13); SetWindowPos(button.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x13); }
  }
  protected override void OnPaint(PaintEventArgs e) {
    if (dpi == 0) return; var g = e.Graphics; float u = dpi / 96f; int slot = 46 * dpi / 96, h = ClientSize.Height;
    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    if (face == null) {
      if (logo != null) g.DrawIcon(logo, new Rectangle((int)(12 * u), (h - logo.Height) / 2, logo.Width, logo.Height));
      TextRenderer.DrawText(g, "P2P Screen Share", font, new Rectangle((int)(34 * u), 0, ClientSize.Width - 4 * slot - (int)(34 * u), h), active ? Ink : Soft, Paper, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
      for (int i = 0; i < 4; i++) Mark(g, i, ClientSize.Width - (i + 1) * slot, slot, h, u);
    } else Mark(g, 3, 0, slot, h, u);
  }
  // 0 close, 1 maximize, 2 minimize, 3 to the notification area
  void Mark(Graphics g, int kind, int left, int slot, int h, float u) {
    bool on = hover == kind;
    if (on) using (var b = new SolidBrush(kind == 0 ? Color.FromArgb(0xa0, 0x4b, 0x2b) : Raised)) g.FillRectangle(b, left, 0, slot, h);
    float x = left + slot / 2f, y = h / 2f, s = 4.5f * u;
    using (var p = new Pen(on && kind == 0 ? Color.FromArgb(0xff, 0xfa, 0xf2) : active || on ? Ink : Soft, 1.3f * u)) {
      p.StartCap = p.EndCap = System.Drawing.Drawing2D.LineCap.Round; p.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
      if (kind == 0) { g.DrawLine(p, x - s, y - s, x + s, y + s); g.DrawLine(p, x - s, y + s, x + s, y - s); }
      if (kind == 1 && !zoomed) g.DrawRectangle(p, x - s, y - s, 2 * s, 2 * s);
      if (kind == 1 && zoomed) { g.DrawRectangle(p, x - s, y - s + 2 * u, 2 * s - 2 * u, 2 * s - 2 * u); g.DrawLines(p, new[] { new PointF(x - s + 2 * u, y - s), new PointF(x + s, y - s), new PointF(x + s, y + s - 2 * u) }); }
      if (kind == 2) g.DrawLine(p, x - s, y, x + s, y);
      if (kind == 3) {
        g.DrawLine(p, x, y - s - u, x, y + 1.5f * u); g.DrawLines(p, new[] { new PointF(x - 3 * u, y - 1.5f * u), new PointF(x, y + 1.5f * u), new PointF(x + 3 * u, y - 1.5f * u) });
        g.DrawLine(p, x - s, y + s, x + s, y + s);
      }
    }
  }
  void ToTray() {
    if (tray == null) { tray = new NotifyIcon { Icon = logo, Text = "P2P Screen Share" }; tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Back(); }; }
    tray.ContextMenu = new ContextMenu(new[] {
      new MenuItem(portuguese ? "Abrir" : "Open", delegate { Back(); }) { DefaultItem = true },
      new MenuItem(portuguese ? "Sair" : "Quit", delegate { Back(); PostMessageW(window, 0x10, IntPtr.Zero, IntPtr.Zero); }) });
    tray.Visible = true; hidden = true; Display(false); ShowWindow(window, 0);
  }
  void Back() { hidden = false; tray.Visible = false; ShowWindow(window, 5); SetForegroundWindow(window); Follow(); }
}
