// The PC's sound, without Discord's: captured by Windows, packed as AAC (Windows' own codec), sent next to the picture.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Threading;
[ComImport, Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IAgileObject { }
[ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IActivateOp { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IActivateHandler { void ActivateCompleted(IActivateOp op); }
public class Activated : IActivateHandler, IAgileObject { public readonly ManualResetEvent Done = new ManualResetEvent(false); public int Hr; public IntPtr Client; public void ActivateCompleted(IActivateOp op) { try { object o; op.GetActivateResult(out Hr, out o); if (Hr >= 0) { Client = Marshal.GetComInterfaceForObject(o, typeof(IAgileUnknown)); } } catch (Exception e) { Hr = e.HResult; } Done.Set(); } }
[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IAgileUnknown { }   // IAudioClient: called by position, like everything else here

// One open sound stream: 48 kHz, stereo, 16 bit.
sealed unsafe class Audio : IDisposable {
  [DllImport("Mmdevapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode)] static extern int ActivateAudioInterfaceAsync(string path, ref Guid iid, IntPtr prm, IActivateHandler h, out IActivateOp op);
  public const int Hz = 48000; IntPtr client, service; public readonly AutoResetEvent Ready = new AutoResetEvent(false); public readonly uint Size;
  // process 0: plays on whatever Windows is using now. Otherwise hears that process and its children, or everything except them.
  public Audio(int process, bool only) {
    var blob = stackalloc int[3]; blob[0] = 1; blob[1] = process; blob[2] = only ? 0 : 1; var prop = stackalloc byte[24]; for (int i = 0; i < 24; i++) prop[i] = 0; *(short*)prop = 65; *(int*)(prop + 8) = 12; *(int**)(prop + 16) = blob; bool play = process == 0;
    var iid = typeof(IAgileUnknown).GUID; var h = new Activated(); IActivateOp op; C.Ok(ActivateAudioInterfaceAsync(play ? "{E6327CAD-DCEC-4949-AE8A-991E976A79D2}" : "VAD\\Process_Loopback", ref iid, play ? IntPtr.Zero : (IntPtr)prop, h, out op), "sound"); if (!h.Done.WaitOne(5000)) throw new COMException("sound: no answer"); GC.KeepAlive(op); C.Ok(h.Hr, "sound"); client = h.Client;
    try {
      var f = stackalloc short[9]; f[0] = 1; f[1] = 2; f[2] = unchecked((short)Hz); f[3] = 0; f[4] = unchecked((short)192000); f[5] = 192000 >> 16; f[6] = 4; f[7] = 16; f[8] = 0;
      C.Ok(Init(client, 0, play ? 0x88040000 : 0x80060000, play ? 400000 : 2000000, 0, (IntPtr)f, IntPtr.Zero), "sound Initialize"); C.Ok(C.Call(client, 13, Ready.SafeWaitHandle.DangerousGetHandle()), "SetEventHandle"); if (play) { uint n; C.Ok(C.Call(client, 4, (IntPtr)(&n)), "GetBufferSize"); Size = n; }
      IntPtr s; C.Ok(C.Call(client, 14, C.Id(play ? "F294ACFC-3146-4483-A7BF-ADDCA7C260E2" : "C8ADBD64-E71E-48a0-A4DE-185C395CD317"), (IntPtr)(&s)), "GetService"); service = s;
    } catch { Dispose(); throw; }
  }
  delegate int InitF(IntPtr t, int mode, uint flags, long buffer, long period, IntPtr format, IntPtr session); static int Init(IntPtr o, int mode, uint flags, long buffer, long period, IntPtr f, IntPtr s) { return ((InitF)Marshal.GetDelegateForFunctionPointer((*(IntPtr**)o)[3], typeof(InitF)))(o, mode, flags, buffer, period, f, s); }
  public void Start() { C.Ok(C.Call(client, 10), "sound Start"); }
  // What was heard since the last call.
  public void Read(Action<short[], int> got, ref short[] b) {
    while (true) { uint n; C.Ok(C.Call(service, 5, (IntPtr)(&n)), "GetNextPacketSize"); if (n == 0) return; IntPtr d; uint flags; C.Ok(C.Call(service, 3, (IntPtr)(&d), (IntPtr)(&n), (IntPtr)(&flags), IntPtr.Zero, IntPtr.Zero), "sound GetBuffer"); if (n == 0) return; int k = (int)n * 2; if (b == null || b.Length < k) b = new short[k]; if ((flags & 2) != 0) Array.Clear(b, 0, k); else Marshal.Copy(d, b, 0, k); C.Call(service, 4, C.N(n)); got(b, k); }
  }
  public int Room { get { uint n; C.Ok(C.Call(client, 6, (IntPtr)(&n)), "GetCurrentPadding"); return (int)(Size - n); } }
  public void Write(short[] s, int frames) { IntPtr d; C.Ok(C.Call(service, 3, C.N(frames), (IntPtr)(&d)), "sound GetBuffer"); Marshal.Copy(s, 0, d, frames * 2); C.Ok(C.Call(service, 4, C.N(frames), IntPtr.Zero), "sound ReleaseBuffer"); }
  public void Dispose() { if (client != IntPtr.Zero) C.Call(client, 11); C.Free(ref service); C.Free(ref client); Ready.Dispose(); }
}
// AAC, 48 kHz stereo, 1024 samples (21 ms) at a time. The settings are fixed: nothing in them comes from the other side.
sealed unsafe class Aac : IDisposable {
  public const int Block = 1024, Bytes = 20000; const string Tail = "-0000-0010-8000-00aa00389b71"; IntPtr mft; readonly bool encode; readonly byte[] o = new byte[65536]; long time;
  public Aac(bool encode) {
    this.encode = encode; Mf.Start(); var u = Marshal.GetIUnknownForObject(Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(encode ? "93af0c51-2275-45d2-a35b-f2ba21caed00" : "32d186a7-218f-4c75-8876-dd77273a8999")))); mft = C.Query(u, Mf.Transform); Marshal.Release(u);
    try { Set(true); Set(false); C.Ok(C.Call(mft, 23, C.N(0x10000000), IntPtr.Zero), "aac Begin"); C.Call(mft, 23, C.N(0x10000003), IntPtr.Zero); } catch { Dispose(); throw; }
  }
  void Set(bool input) {
    IntPtr t; C.Ok(Mf.MFCreateMediaType(out t), "MediaType"); try { bool pcm = input == encode; Mf.Gu(t, Mf.Major, "73647561" + Tail); Mf.Gu(t, Mf.Sub, (pcm ? "00000001" : "00001610") + Tail); Mf.U32(t, "37e48bf5-645e-4c5b-89de-ada9e29b696a", 2); Mf.U32(t, "5faeeae7-0290-4c31-9e8a-c534f68d9dba", Audio.Hz); Mf.U32(t, "f2deb57f-40fa-4764-aa33-ed4f2d1ff669", 16); Mf.U32(t, "1aab75c8-cfef-451c-ab95-ac034b8e1731", pcm ? 192000u : Bytes); if (pcm) Mf.U32(t, "322de230-9eeb-43bd-ab7a-ff412251541d", 4);
      if (!pcm) { Mf.U32(t, "bfbabe79-7434-4d1c-94f0-72a3b9e17188", 0); Mf.U32(t, "7632f0e6-9538-4d61-acda-ea29c8c14456", 0x29); if (!encode) { var x = stackalloc byte[14]; for (int i = 0; i < 14; i++) x[i] = 0; x[2] = 0x29; x[12] = 0x11; x[13] = 0x90; C.Call(t, 26, C.Id("b6bc765f-4c3b-40a4-bd51-2535b66fe09d"), (IntPtr)x, C.N(14)); } }
      C.Ok(C.Call(mft, input ? 15 : 16, IntPtr.Zero, t, IntPtr.Zero), encode ? "aac encoder type" : "aac decoder type"); } finally { Marshal.Release(t); }
  }
  // Gives back zero or more pieces; the array is reused.
  public void Run(byte[] d, int n, Action<byte[], int> got) {
    IntPtr b, p, s; C.Ok(Mf.MFCreateMemoryBuffer((uint)n, out b), "MemoryBuffer"); C.Ok(C.Call(b, 3, (IntPtr)(&p), IntPtr.Zero, IntPtr.Zero), "Lock"); Marshal.Copy(d, 0, p, n); C.Call(b, 4); C.Call(b, 6, C.N(n)); C.Ok(Mf.MFCreateSample(out s), "Sample"); C.Call(s, 42, b); Marshal.Release(b); C.Call(s, 36, C.N(time)); C.Call(s, 38, C.N(213333)); time += 213333; int hr = C.Call(mft, 24, IntPtr.Zero, s, IntPtr.Zero); Marshal.Release(s); C.Ok(hr, "aac ProcessInput");
    for (int guard = 0; guard < 8; guard++) {
      C.Ok(Mf.MFCreateMemoryBuffer((uint)o.Length, out b), "MemoryBuffer"); C.Ok(Mf.MFCreateSample(out s), "Sample"); C.Call(s, 42, b); try {
        var r = stackalloc long[4]; r[0] = r[2] = r[3] = 0; r[1] = (long)s; uint status; hr = C.Call(mft, 25, IntPtr.Zero, C.N(1), (IntPtr)r, (IntPtr)(&status)); if (r[3] != 0) Marshal.Release((IntPtr)r[3]); if (hr == unchecked((int)0xC00D6D72)) return; if (hr == unchecked((int)0xC00D6D61)) { Set(false); continue; } C.Ok(hr, "aac ProcessOutput");
        int k; C.Ok(C.Call(b, 3, (IntPtr)(&p), IntPtr.Zero, (IntPtr)(&k)), "Lock"); k = Math.Min(k, o.Length); Marshal.Copy(p, o, 0, k); C.Call(b, 4); if (k > 0) got(o, k);
      } finally { Marshal.Release(s); Marshal.Release(b); }
    }
  }
  public void Dispose() { C.Free(ref mft); }
}
// What this PC plays, for whoever is watching. Each program is heard on its own and mixed here, without Discord and without this app,
// so nobody has to be muted and Windows' effects do not change the volumes.
sealed unsafe class PcSound : IDisposable {
  [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref Entry e); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref Entry e); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms); [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Entry { public int size, usage, pid; public IntPtr heap; public int module, threads, parent, pri, flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe; }
#if TEST
  static readonly string[] excluded = { "FakeDisc.exe" };
#else
  static readonly string[] excluded = { "Discord.exe", "DiscordPTB.exe", "DiscordCanary.exe", "Vesktop.exe" };
#endif
  static readonly int self = Process.GetCurrentProcess().Id; static readonly string selfName = System.IO.Path.GetFileName(System.Windows.Forms.Application.ExecutablePath);
  static Dictionary<int, Entry> Programs() { var l = new Dictionary<int, Entry>(); var e = new Entry(); e.size = Marshal.SizeOf(typeof(Entry)); IntPtr h = CreateToolhelp32Snapshot(2, 0); if (h == new IntPtr(-1)) return null; try { if (Process32FirstW(h, ref e)) do l[e.pid] = e; while (Process32NextW(h, ref e)); } finally { CloseHandle(h); } return l; }
  static bool IsDiscord(Entry e) { return excluded.Contains(e.exe, StringComparer.OrdinalIgnoreCase); } static bool IsUs(Entry e) { return e.pid == self || string.Equals(e.exe, selfName, StringComparison.OrdinalIgnoreCase); }
  // Is b inside a's family? Guards against loops, which reused process numbers can create.
  static bool Inside(Dictionary<int, Entry> all, int a, int b) { Entry e; for (int i = 0; i < 64 && all.TryGetValue(b, out e); i++) { if (e.parent == a) return true; if (e.parent == b || e.parent == 0) return false; b = e.parent; } return false; }
  // Every program that has sound open, on any device.
  static HashSet<int> WithSound() {
    var l = new HashSet<int>(); var u = Marshal.GetIUnknownForObject(Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")))); IntPtr en = C.Query(u, "A95664D2-9614-4F35-A746-DE8DB63617E6"), list = IntPtr.Zero; Marshal.Release(u);
    try { C.Ok(C.Call(en, 3, IntPtr.Zero, C.N(1), (IntPtr)(&list)), "EnumAudioEndpoints"); int n; C.Call(list, 3, (IntPtr)(&n)); for (int i = 0; i < n; i++) { IntPtr dev = IntPtr.Zero, man = IntPtr.Zero, ses = IntPtr.Zero; try { if (C.Call(list, 4, C.N(i), (IntPtr)(&dev)) < 0 || C.Call(dev, 3, C.Id("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), C.N(23), IntPtr.Zero, (IntPtr)(&man)) < 0 || C.Call(man, 5, (IntPtr)(&ses)) < 0) continue; int k; C.Call(ses, 3, (IntPtr)(&k)); for (int j = 0; j < k; j++) { IntPtr s = IntPtr.Zero, s2 = IntPtr.Zero; try { if (C.Call(ses, 4, C.N(j), (IntPtr)(&s)) < 0) continue; s2 = C.Query(s, "bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"); int state = 2, pid = 0; C.Call(s2, 3, (IntPtr)(&state)); if (state != 2 && C.Call(s2, 14, (IntPtr)(&pid)) >= 0 && pid != 0) l.Add(pid); } finally { C.Free(ref s2); C.Free(ref s); } } } finally { C.Free(ref ses); C.Free(ref man); C.Free(ref dev); } } }
    finally { C.Free(ref list); C.Free(ref en); } return l;
  }
  sealed class Source { public Audio Audio; public string Name; public short[] Data = new short[19200]; public int Have; public bool On; public double Level; public long Quiet; }   // up to 200 ms waiting

  // packet: piece, the one before it (covers a lost packet), number, last before a pause
  public delegate void Packet(byte[] now, byte[] before, uint number, bool last); volatile Packet send; volatile Func<bool> wanted; volatile bool stop, apart, everything; volatile int only; bool loose;   // only: the one program to hear, 0 for the whole PC, -1 when it is gone
  public volatile string Problem = ""; readonly Thread loop, finder;
  readonly byte[] block = new byte[Aac.Block * 4]; int have, quiet; bool sending; byte[] before; uint number; Aac aac; public int Sent, Glitches; readonly Dictionary<int, long> failed = new Dictionary<int, long>(); readonly Dictionary<int, Source> sources = new Dictionary<int, Source>(); readonly AutoResetEvent turn = new AutoResetEvent(false); public string Mixing { get { lock (sources) return !apart ? "tudo" : string.Join(",", sources.Values.Select(s => s.Name).ToArray()); } }
  public void Choose(bool everything, int only) { this.everything = everything; this.only = only; turn.Set(); } public void Aim(Func<bool> wanted, Packet send) { this.wanted = wanted; this.send = send; }
  public PcSound(bool everything, int only, Func<bool> wanted, Packet send) { this.everything = everything; this.only = only; this.wanted = wanted; this.send = send; Look(); loop = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "sound" }; loop.Start(); finder = new Thread(delegate() { while (!stop) { turn.WaitOne(250); if (!stop) try { Look(); } catch (COMException e) { if (Room.Log != null) Room.Log(e); } } }) { IsBackground = true, Name = "sound programs" }; finder.Start(); }
  void Look() {
    var all = Programs(); if (all == null) return; var wantedOnes = new HashSet<int>(); string left = ""; var with = WithSound(); int one = only; Entry chosen = new Entry(); bool there = one != 0 && all.TryGetValue(one, out chosen); loose = one == 0 ? everything : there && IsDiscord(chosen);
    // Explorer starts almost everything, so its family says nothing about one window.
    if (one != 0) with.RemoveWhere(x => !there || string.Equals(chosen.exe, "explorer.exe", StringComparison.OrdinalIgnoreCase) || x != one && !Inside(all, one, x));
    foreach (var pid in with) { Entry e; if (!all.TryGetValue(pid, out e) || Out(e) || IsUs(e)) continue; if (with.Any(o => o != pid && Ok(all, o) && Inside(all, o, pid))) continue;   // already heard with its parent
      if (Ok(all, pid)) wantedOnes.Add(pid); else left = e.exe; }
    // A program that started this app cannot be heard alone. If Discord is not a concern, hear everything except this app.
    bool whole = one == 0 && left != "" && (everything || !all.Values.Any(IsDiscord)); apart = !whole; if (whole) { Clear(); return; }
    List<Source> old; lock (sources) { var gone = sources.Where(s => !wantedOnes.Contains(s.Key) || all[s.Key].exe != s.Value.Name).Select(s => s.Key).ToList(); old = gone.Select(k => sources[k]).ToList(); foreach (var k in gone) sources.Remove(k); } foreach (var s in old) Close(s);
    foreach (var pid in wantedOnes) { lock (sources) if (sources.ContainsKey(pid)) continue; if (stop) return; long until; if (failed.TryGetValue(pid, out until) && Clock.Now < until) { left = all[pid].exe; continue; } Audio a; try { a = new Audio(pid, true); } catch (COMException e) { if (Room.Log != null) Room.Log(e); left = all[pid].exe; failed[pid] = Clock.Now + 10000000000; continue; } failed.Remove(pid); var s = new Source { Audio = a, Name = all[pid].exe }; a.Start(); lock (sources) sources[pid] = s; }
    Problem = left != "" && Environment.OSVersion.Version.Build < 19041 ? Room.T("O som precisa do Windows 10 versão 2004 ou mais novo. A imagem funciona.", "Sound needs Windows 10 version 2004 or newer. The picture works.") : one != 0 && !there ? Room.T("O programa do som foi fechado.", "The program you chose for the sound was closed.") : left == "" ? "" : Room.T("O som deste programa ficou de fora: ", "This program's sound was left out: ") + left;
  }
  // Hearing a program also brings what it started. If that includes Discord or this app, it stays out.
  bool Out(Entry e) { return !loose && IsDiscord(e); }
  bool Ok(Dictionary<int, Entry> all, int pid) { Entry e; return all.TryGetValue(pid, out e) && !Out(e) && !IsUs(e) && !all.Values.Any(x => (Out(x) || IsUs(x)) && Inside(all, pid, x.pid)); }
  static void Close(Source s) { lock (s) { s.Audio.Dispose(); s.Audio = null; } } void Clear() { List<Source> l; lock (sources) { l = sources.Values.ToList(); sources.Clear(); } foreach (var s in l) Close(s); }
  void Loop() {
    short[] b = null; timeBeginPeriod(1); try { while (!stop) try { if (apart) Mix(ref b); else using (var a = new Audio(self, false)) { Problem = ""; a.Start(); while (!stop && !apart) { a.Ready.WaitOne(50); a.Read(Heard, ref b); } } }
      catch (COMException e) { if (Room.Log != null) Room.Log(e); Problem = Room.T("Não consegui capturar o som do PC (precisa do Windows 11 ou 10 atualizado).", "Could not capture this PC's sound (needs Windows 11 or an updated 10)."); if (aac != null) aac.Dispose(); aac = null; for (int i = 0; i < 60 && !stop; i++) Thread.Sleep(50); }
    } finally { timeEndPeriod(1); if (aac != null) aac.Dispose(); }
  }
  // Each program arrives on its own; each waits 20 ms in line, so they come out together.
  void Mix(ref short[] b) {
    const int Line = 960; float gain = 1; var sum = new int[4800 * 2]; var o = new short[sum.Length]; long last = Clock.Now; double due = 0, rate = 1; while (!stop && apart) {
      Thread.Sleep(5); long now = Clock.Now; due = Math.Min(4800, due + (now - last) * 48e-6 * rate); last = now; int n = (int)due; if (n < 240) continue; due -= n; Array.Clear(sum, 0, n * 2); Source[] l; lock (sources) l = sources.Values.ToArray(); double off = 0; int on = 0;
      foreach (var s in l) lock (s) {
        if (s.Audio == null) continue; var me = s; try { s.Audio.Read(delegate(short[] d, int k) { if (me.Have + k > me.Data.Length) { int drop = Math.Min(me.Have, me.Have + k - Line * 2); Glitches++; Array.Copy(me.Data, drop, me.Data, 0, me.Have - drop); me.Have -= drop; } k = Math.Min(k, me.Data.Length - me.Have); Array.Copy(d, 0, me.Data, me.Have, k); me.Have += k; }, ref b); } catch (COMException) { continue; }
        if (!s.On) { if (s.Have < (Line + n) * 2) continue; s.On = true; s.Level = s.Have / 2; } s.Level += (s.Have / 2 - s.Level) * 0.01; int take = Math.Min(n, s.Have / 2); for (int i = 0; i < take * 2; i++) sum[i] += s.Data[i]; s.Have -= take * 2; Array.Copy(s.Data, take * 2, s.Data, 0, s.Have); if (take < n) { s.On = false; Glitches++; } else { off += s.Level - Line - 240; on++; }
      }
      rate = on == 0 ? 1 : 1 + Math.Max(-0.002, Math.Min(0.002, off / on * 1e-5)); int peak = 0; for (int i = 0; i < n * 2; i++) peak = Math.Max(peak, Math.Abs(sum[i])); float to = Math.Min(Math.Min(1, gain + n * 1e-5f), 32000f / Math.Max(1, peak)), was = gain; gain = to;   // turns down instead of distorting
      for (int i = 0; i < n * 2; i++) o[i] = (short)Math.Max(-32768, Math.Min(32767, sum[i] * (was + (to - was) * Math.Min(1, i / 96f)))); Heard(o, n * 2);
    }
  }
  void Heard(short[] s, int n) { int at = 0; while (at < n) { int k = Math.Min((block.Length - have) / 2, n - at); Buffer.BlockCopy(s, at * 2, block, have, k * 2); at += k; have += k * 2; if (have == block.Length) { have = 0; Full(); } } }
  void Full() {
    if (!wanted()) { sending = false; before = null; return; } bool silent = true; for (int i = 0; i < block.Length && silent; i += 2) { int v = (short)(block[i] | block[i + 1] << 8); silent = v >= -1 && v <= 1; } quiet = silent ? quiet + 1 : 0; if (quiet > 15 && !sending) return;   // silence is not sent
    if (aac == null) aac = new Aac(true); bool last = quiet > 15; sending = !last; aac.Run(block, block.Length, delegate(byte[] d, int n) { if (n > 1140) { number++; return; } var p = new byte[n]; Buffer.BlockCopy(d, 0, p, 0, n); send(p, before, ++number, last); before = p; Sent++; });
  }
  public void Dispose() { stop = true; turn.Set(); loop.Join(1000); if (finder.Join(1500)) Clear(); turn.Dispose(); }
}
// Plays one person's sound: a short queue absorbs the network's ups and downs.
sealed class Speaker : IDisposable {
  public volatile float Volume = 1;
  readonly SortedDictionary<uint, byte[]> queue = new SortedDictionary<uint, byte[]>(); readonly HashSet<uint> ends = new HashSet<uint>(); readonly object gate = new object(); uint next; bool playing; volatile bool stop; Thread loop; long heard; readonly AutoResetEvent wake = new AutoResetEvent(false);
  short[] pcm = new short[32768]; int have; double pos; double target = 3, level; long calm; float gain; Aac aac; public int Lost, Breaks, Played; public string Problem = ""; public double Delay { get { return level * 1000 / Audio.Hz; } }
#if TEST
  public Action<short[], int> Tap;
#endif
  public void Got(byte[] r, int at, int n) {   // number (4) + last (1) + size (2) + piece + the one before
    if (n < 8) return; uint k = BitConverter.ToUInt32(r, at); bool last = r[at + 4] != 0; int size = BitConverter.ToUInt16(r, at + 5); if (size < 1 || size > n - 7 || k == 0) return;
    lock (gate) { if (stop) return; heard = Clock.Now; Put(k, r, at + 7, size); if (last) ends.Add(k); if (n - 7 - size > 0 && k > 1) Put(k - 1, r, at + 7 + size, n - 7 - size); if (loop == null) { loop = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "speaker" }; loop.Start(); } } wake.Set();
  }
  void Put(uint k, byte[] r, int at, int n) {
    if (next != 0 && k < next) { if (next - k < 200) return; queue.Clear(); next = 0; } if (next != 0 && k - next > 60 || queue.Count > 60) { queue.Clear(); ends.Clear(); next = 0; playing = false; } if (queue.ContainsKey(k)) return; var d = new byte[n]; Buffer.BlockCopy(r, at, d, 0, n); queue[k] = d;
  }
  void Loop() {
    short[] o = null; while (!stop) {
      if (Clock.Now - heard > 3000000000L) { wake.WaitOne(500); if (Clock.Now - heard > 3000000000L) continue; }   // nobody is sending: the sound device stays closed
      try { using (var a = new Audio(0, false)) { Problem = ""; o = new short[a.Size * 2]; a.Write(o, a.Room); a.Start(); while (!stop && Clock.Now - heard < 5000000000L) { a.Ready.WaitOne(200); int n = a.Room; if (n > 0) { Fill(o, n); a.Write(o, n); } } } }
      catch (COMException e) { if (Room.Log != null) Room.Log(e); Problem = Room.T("som: ", "sound: ") + e.Message; for (int i = 0; i < 20 && !stop; i++) Thread.Sleep(50); }   // no device, or it changed
    } if (aac != null) aac.Dispose(); aac = null;
  }
  void Fill(short[] o, int n) {
    lock (gate) { double l = queue.Count * (double)Aac.Block + have - pos; if (!playing && queue.Count >= target && queue.Count > 0) { playing = true; next = queue.Keys.First(); level = l; calm = Clock.Now; } if (!playing && ends.Count > 0 && queue.Count > 0) { playing = true; next = queue.Keys.First(); level = l; } }
    int i = 0; if (playing) {
      int c; lock (gate) c = queue.Count; level += (c * (double)Aac.Block + have - pos - level) * 0.02; double off = level - target * Aac.Block, step = off > Aac.Block ? 1.004 : off < -Aac.Block ? 0.996 : 1;   // the two PCs' clocks are never quite equal
      if (Clock.Now - calm > 10000000000L) { calm = Clock.Now; if (target > 3) target -= 1; }
      float to = Volume, ramp = (to - gain) / n;
      for (; i < n; i++) { if ((int)pos + 1 >= have && !More()) break; int p = (int)pos; double f = pos - p; gain += ramp; for (int c2 = 0; c2 < 2; c2++) { double v = pcm[p * 2 + c2] * (1 - f) + pcm[p * 2 + 2 + c2] * f; o[i * 2 + c2] = (short)(v * gain); } pos += step; } gain = to; Played += i;
    }
    Array.Clear(o, i * 2, (n - i) * 2);
  }
  bool More() {
    int p = (int)pos; if (p > 0) { Array.Copy(pcm, p * 2, pcm, 0, (have - p) * 2); have -= p; pos -= p; } int was = have;
    for (int tries = 0; tries < 6 && have - was == 0; tries++) {
      byte[] d; bool last, later; lock (gate) { if (queue.TryGetValue(next, out d)) queue.Remove(next); later = queue.Count > 0; last = ends.Remove(next); }
      if (d == null && !later) { playing = false; lock (gate) next = 0; Breaks++; target = Math.Min(10, target + 1); calm = Clock.Now; return false; }
      next++; if (d == null) { Lost++; for (int i = 0; i < Aac.Block * 2; i++) pcm[have * 2 + i] = 0; have += Aac.Block; return true; }
      try { if (aac == null) aac = new Aac(false); aac.Run(d, d.Length, Decoded); } catch (COMException e) { if (Room.Log != null) Room.Log(e); if (aac != null) aac.Dispose(); aac = null; }
      if (last && have == was) { playing = false; lock (gate) { next = 0; } return false; }
    } return have > was;
  }
  void Decoded(byte[] d, int n) { n &= ~3; if (have * 4 + n > pcm.Length * 2) return; Buffer.BlockCopy(d, 0, pcm, have * 4, n);
#if TEST
    if (Tap != null) { var s = new short[n / 2]; Buffer.BlockCopy(d, 0, s, 0, n); Tap(s, n / 4); }
#endif
    have += n / 4; }
  public void Dispose() { lock (gate) stop = true; wake.Set(); }
}
