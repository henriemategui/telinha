using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Threading;
static unsafe class Mf {
  [DllImport("mfplat.dll")] static extern int MFStartup(uint version, uint flags);
  [DllImport("mfplat.dll")] public static extern int MFCreateMediaType(out IntPtr t);
  [DllImport("mfplat.dll")] public static extern int MFCreateSample(out IntPtr s);
  [DllImport("mfplat.dll")] public static extern int MFCreateMemoryBuffer(uint n, out IntPtr b);
  [DllImport("mfplat.dll")] static extern int MFCreateDXGIDeviceManager(out uint token, out IntPtr m);
  [DllImport("mfplat.dll")] public static extern int MFCreateDXGISurfaceBuffer(ref Guid iid, IntPtr texture, uint slice, bool bottomUp, out IntPtr b);
  [DllImport("mfplat.dll")] public static extern int MFTEnumEx(Guid category, uint flags, IntPtr input, IntPtr output, out IntPtr list, out uint count);
  public const string Major = "48eba18e-f8c9-4687-bf11-0a74c9f96a8f", Sub = "f7e34c9a-42e8-4714-b74b-cb29d72c35e5", Size = "1652c33d-d6b2-4012-b834-72030849a37d", Rate = "c459a2e8-3d2c-4e44-b132-fee5156c7bb0", Bits = "20332624-fb0d-4d9e-bd0d-cbf6786c102e", Interlace = "e2724bb8-e676-4806-b4b2-a8d6efb44ccd", Profile = "ad76a80b-2d5c-4e0b-b375-64e520137036", Aspect = "c6376a1e-8d0a-4027-be45-6d9a0ad39bb6", Header = "3c036de7-3ad0-4c9e-9216-ee6d6ac21cb3";
  public const string Video = "73646976-0000-0010-8000-00aa00389b71", H264 = "34363248-0000-0010-8000-00aa00389b71", Nv12 = "3231564e-0000-0010-8000-00aa00389b71", LowLatency = "9c27891a-ed7a-40e1-88e8-b22727a024ee", Transform = "bf94c121-5b05-4e6f-8000-ba598961414d";
  static bool started; public static void Start() { lock (typeof(Mf)) if (!started) { C.Ok(MFStartup(0x20070, 1), "MFStartup"); started = true; } }
  public static void U32(IntPtr a, string k, uint v) { C.Call(a, 21, C.Id(k), C.N(v)); }
  public static void U64(IntPtr a, string k, int hi, int lo) { C.Call(a, 22, C.Id(k), C.N((long)hi << 32 | (uint)lo)); }
  public static void Gu(IntPtr a, string k, string v) { C.Call(a, 24, C.Id(k), C.Id(v)); }
  public static IntPtr Manager(Gpu g) { uint token; IntPtr m; C.Ok(MFCreateDXGIDeviceManager(out token, out m), "DeviceManager"); C.Ok(C.Call(m, 7, g.Device, C.N(token)), "ResetDevice"); return m; }
  public static IntPtr Type(string sub, int w, int h, int fps) { IntPtr t; C.Ok(MFCreateMediaType(out t), "MediaType"); Gu(t, Major, Video); Gu(t, Sub, sub); U64(t, Size, w, h); U64(t, Rate, fps, 1); U64(t, Aspect, 1, 1); U32(t, Interlace, 2); return t; }
  public static byte[] Bytes(IntPtr sample) {
    IntPtr b, p; int n; C.Ok(C.Call(sample, 41, (IntPtr)(&b)), "ConvertToContiguousBuffer");
    try { C.Ok(C.Call(b, 3, (IntPtr)(&p), IntPtr.Zero, (IntPtr)(&n)), "Lock"); var r = new byte[n]; Marshal.Copy(p, r, 0, n); C.Call(b, 4); return r; } finally { Marshal.Release(b); }
  }
}
// What turns pictures into H.264. Cards differ, so a few ways are tried, and each has to deliver a real picture before it is used:
// the card with our settings, the card with only the basic ones and, last, Windows' own encoder on the processor.
abstract class Coder : IDisposable {
  public string Name = ""; public int Dropped, Pieces; public volatile bool Ready; public Action<Coder, string> Failed;
  public abstract bool Stuck { get; } public abstract bool Empty { get; } public abstract void Frame(IntPtr texture, int texW, int texH, int w, int h, long stamp); public abstract void SetBits(int bits); public abstract void Key(); public abstract void Dispose();
}
sealed class Encoder : IDisposable {
  readonly Gpu g; readonly int fps; readonly Action<byte[], bool, long> output; readonly object gate = new object(), build = new object(); volatile Coder now; int bits, step, dropped; volatile bool stop; string why = "", problem = "";
  static readonly HashSet<int> mute = new HashSet<int>();   // ways that gave no answer on this PC: not worth waiting for again
  public readonly int W, H; public Action Changed; public string Problem { get { return problem; } } public string Why { get { return why; } }
  public string Name { get { var c = now; return c == null ? "..." : c.Name; } } public int Pieces { get { var c = now; return c == null ? 0 : c.Pieces; } } public int Dropped { get { var c = now; return dropped + (c == null ? 0 : c.Dropped); } } public bool Empty { get { var c = now; return c != null && c.Empty; } }
#if TEST
  public static string Fake = Environment.GetEnvironmentVariable("TELINHA_ENC") ?? "";
#endif
  public Encoder(Gpu g, int w, int h, int fps, int bits, Action<byte[], bool, long> output) { this.g = g; W = w; H = h; this.fps = fps; this.bits = bits; this.output = output; Mf.Start(); Next(); }
  void Next() {
    for (int cards = Hardware.Count; step <= cards * 2; ) {
      int s = step++; if (s < cards * 2) lock (mute) if (mute.Contains(s)) continue;
      try { Coder c = s < cards * 2 ? (Coder)new Hardware(g, W, H, fps, bits, s % cards, s >= cards, output) : new Software(g, W, H, fps, bits, output); c.Failed = Fall; now = c; return; }
      catch (Exception e) { if (e is TimeoutException) lock (mute) mute.Add(s); Blame(e.Message); }
    }
    throw new Exception("encoder: " + (why == "" ? "none" : why));
  }
  void Blame(string e) { why = why == "" ? e : why + "; " + e; }
  // It stopped working halfway: the next way takes over and whoever is watching goes on.
  void Fall(Coder c, string e) {
    lock (gate) { if (stop || c == null || c != now) return; now = null; Blame(e); dropped += c.Dropped; }
    ThreadPool.QueueUserWorkItem(delegate { lock (build) { c.Dispose(); if (stop) return; try { Next(); } catch (Exception x) { problem = x.Message; return; } } var f = Changed; if (f != null && !stop) f(); });
  }
  public void Frame(IntPtr texture, int texW, int texH, int w, int h, long stamp) { var c = now; if (c == null || stop) return; try { c.Frame(texture, texW, texH, w, h, stamp); if (c.Stuck) Fall(c, c.Name + ": stopped answering"); } catch (Exception e) { Fall(c, c.Name + ": " + e.Message); } }
  public void Key() { var c = now; if (c != null) try { c.Key(); } catch (Exception e) { Fall(c, c.Name + ": " + e.Message); } }
  public void SetBits(int b) { bits = b; var c = now; if (c != null) c.SetBits(b); }
  public void Dispose() { lock (gate) { if (stop) return; stop = true; } lock (build) { var c = now; now = null; if (c != null) c.Dispose(); } }
}
// H.264 made by the graphics card.
sealed unsafe class Hardware : Coder {
  readonly IntPtr manager; IntPtr mft, events, codec; readonly IntPtr[] pool = new IntPtr[6]; int next, last = -1; readonly Gpu g; Converter conv; readonly int fps; int need; readonly Queue<long> stamps = new Queue<long>(); readonly Thread pump; volatile bool stop; readonly object gate = new object(); volatile bool wantKey = true; byte[] header; long clock, moved = Clock.Now; volatile int waiting; readonly int W, H; readonly bool plain; readonly Action<byte[], bool, long> Output;
  // No room for a new picture for 2 seconds, or many taken in and nothing handed back.
  public override bool Stuck { get { return !stop && (need <= 0 && Clock.Now - Interlocked.Read(ref moved) > 2000000000L || waiting > 90); } }
  static IntPtr[] List() {
    var o = stackalloc byte[32]; Marshal.Copy(new Guid(Mf.Video).ToByteArray(), 0, (IntPtr)o, 16); Marshal.Copy(new Guid(Mf.H264).ToByteArray(), 0, (IntPtr)(o + 16), 16);
    IntPtr list; uint count; if (Mf.MFTEnumEx(new Guid("f79eac7d-e545-4387-bdee-d647d7bde42a"), 0x44, IntPtr.Zero, (IntPtr)o, out list, out count) < 0) return new IntPtr[0]; var r = new IntPtr[count]; for (int i = 0; i < count; i++) r[i] = Marshal.ReadIntPtr(list, i * 8); Marshal.FreeCoTaskMem(list); return r;
  }
  public static int Count { get { var l = List(); foreach (var a in l) Marshal.Release(a); return l.Length; } }
  public Hardware(Gpu g, int w, int h, int fps, int bits, int which, bool plain, Action<byte[], bool, long> output) {
    this.g = g; W = w; H = h; this.fps = fps; this.plain = plain; Output = output; manager = Mf.Manager(g); pump = new Thread(Pump); pump.IsBackground = true; pump.Priority = ThreadPriority.AboveNormal;
    try {
      var l = List(); try { if (which >= l.Length) throw new Exception("no hardware encoder"); Open(l[which], bits); } finally { foreach (var a in l) Marshal.Release(a); }
#if TEST
      if (Encoder.Fake == "soft" || Encoder.Fake == "erro" && !plain) throw new Exception("SetOutputType 0xc00d36b4 (teste)");
#endif
      for (int i = 0; i < pool.Length; i++) pool[i] = g.Texture(w, h, 103, 0x20);
      pump.Start(); Try(); if (plain) Name += " (basic)";
    } catch (Exception e) { string m = (Name == "" ? "card" : Name) + (plain ? " (basic)" : "") + ": " + e.Message; Dispose(); if (e is TimeoutException) throw new TimeoutException(m); throw new Exception(m); }
  }
  // Before anyone sees it: a few test pictures (stamp 0) go through the card, are decoded here and have to look like the originals.
  // Some cards accept everything and deliver nothing, or deliver a picture that is broken from some point down.
  void Try() {
    long end = Clock.Now + 1200000000L; int sent = 0, fine = 0, seen = 0; using (var t = new Trial(g, W, H))
      while (fine < 3) {
        if (broken != null) throw new Exception(broken); if (Clock.Now > end || seen >= 24) throw new TimeoutException(seen == 0 ? "no picture came back" : "the picture came back broken");
        lock (gate) if (need > 0 && sent < 200 && sent - seen < 8) { last = sent & 1; t.Draw(last, pool[last]); Submit(0); sent++; }
        byte[] d = null; lock (trial) if (trial.Count > 0) d = trial.Dequeue(); if (d == null) { Thread.Sleep(1); continue; } seen++; fine = t.Same(d) ? fine + 1 : 0;
      }
    lock (gate) { last = -1; wantKey = true; } Ready = true; lock (trial) trial.Clear();
  }
  readonly Queue<byte[]> trial = new Queue<byte[]>(); void Emit(byte[] d, bool key, long stamp) { if (stamp != 0) Output(d, key, stamp); else if (!Ready) lock (trial) trial.Enqueue(d); }
  volatile string broken; void Break(string e) { broken = e; var f = Failed; if (Ready && !stop && f != null) f(this, Name + ": " + e); }
  void Open(IntPtr activate, int bits) {
    IntPtr p, at; C.Ok(C.Call(activate, 33, C.Id(Mf.Transform), (IntPtr)(&p)), "ActivateObject"); mft = p;
    char* n; int len; if (C.Call(activate, 13, C.Id("314ffbae-5b41-4c95-9c19-4e7d586face3"), (IntPtr)(&n), (IntPtr)(&len)) >= 0) { Name = new string(n); Marshal.FreeCoTaskMem((IntPtr)n); }
    C.Ok(C.Call(mft, 8, (IntPtr)(&at)), "GetAttributes"); Mf.U32(at, "e5666d6b-3422-4eb6-a421-da7db1f8e207", 1); Mf.U32(at, Mf.LowLatency, 1); Marshal.Release(at);
    C.Ok(C.Call(mft, 23, C.N(2), manager), "SetD3DManager"); codec = C.Query(mft, "901db4c7-31ce-41a2-85dc-8fa0bf41b8da");
    Set("1c0608e9-370c-4710-8a58-cb6181c42423", 0); Set("f7222374-2144-4815-b550-a37f8e12ee52", (uint)bits); if (!plain) Set("95f31b26-95a4-41aa-9303-246a7fc6eef1", 0xffffff); SetBool(Mf.LowLatency, true); if (!plain) { Set("e9e782ef-5f18-44c9-a90b-e9c3c2c17b0b", 2); Set("92f51df3-07a5-4172-aefe-c69ca3b60e35", (uint)(H + 15) / 16); }   // one slice for the whole picture, where the card lets us choose
    var t = Mf.Type(Mf.H264, W, H, fps); Mf.U32(t, Mf.Bits, (uint)bits); Mf.U32(t, Mf.Profile, plain ? 77u : 100u); int hr = C.Call(mft, 16, IntPtr.Zero, t, IntPtr.Zero); Marshal.Release(t); C.Ok(hr, "SetOutputType");
    t = Mf.Type(Mf.Nv12, W, H, fps); hr = C.Call(mft, 15, IntPtr.Zero, t, IntPtr.Zero); Marshal.Release(t); C.Ok(hr, "SetInputType");
    events = C.Query(mft, "2cd0bd52-bcd5-4b89-b62c-eadc0c031e7d"); C.Ok(C.Call(mft, 23, C.N(0x10000000), IntPtr.Zero), "Begin"); C.Ok(C.Call(mft, 23, C.N(0x10000003), IntPtr.Zero), "Start");
  }
  void Variant(string id, ushort kind, uint v) { var b = stackalloc byte[24]; for (int i = 0; i < 24; i++) b[i] = 0; *(ushort*)b = kind; if (kind == 11) *(short*)(b + 8) = (short)(v != 0 ? -1 : 0); else *(uint*)(b + 8) = v; C.Call(codec, 9, C.Id(id), (IntPtr)b); }
  void Set(string id, uint v) { Variant(id, 19, v); } void SetBool(string id, bool v) { Variant(id, 11, v ? 1u : 0); }
  // Called for each captured frame. If the card is busy the frame is dropped, so delay never builds up.
  public override void Frame(IntPtr texture, int texW, int texH, int w, int h, long stamp) {
    lock (gate) {
      if (stop) return; if (need <= 0) { Dropped++; return; }
      if (conv == null || !conv.Fits(texW, texH, W, H)) { if (conv != null) conv.Dispose(); conv = new Converter(g, texW, texH, W, H, true); }
      last = next; next = (next + 1) % pool.Length; conv.Run(texture, 0, w, h, pool[last]); Submit(stamp);
    }
  }
  public override void SetBits(int bits) { lock (gate) if (!stop) { Set("f7222374-2144-4815-b550-a37f8e12ee52", (uint)bits); } }
  public override bool Empty { get { lock (gate) return last < 0; } }
  public override void Key() { wantKey = true; lock (gate) if (!stop && Ready && need > 0 && last >= 0) Submit(Clock.Now); }
  void Submit(long stamp) {
#if TEST
    if (Encoder.Fake == "cai" && Ready && ++faked > 60) throw new Exception("ProcessInput 0x887a0005 (teste)");
#endif
    if (wantKey) { wantKey = false; Set("398c1b98-8353-475a-9ef2-8f265d260345", 1); }
    var iid = new Guid(Gpu.Tex2D); IntPtr b, s; int max; C.Ok(Mf.MFCreateDXGISurfaceBuffer(ref iid, pool[last], 0, false, out b), "SurfaceBuffer"); C.Call(b, 7, (IntPtr)(&max)); C.Call(b, 6, C.N(max));
    C.Ok(Mf.MFCreateSample(out s), "Sample"); C.Call(s, 42, b); clock = Math.Max(clock + 1, stamp / 100); C.Call(s, 36, C.N(clock)); C.Call(s, 38, C.N(10000000 / fps));
    lock (stamps) stamps.Enqueue(stamp); need--; waiting++; Interlocked.Exchange(ref moved, Clock.Now); int hr = C.Call(mft, 24, IntPtr.Zero, s, IntPtr.Zero); Marshal.Release(s); Marshal.Release(b); C.Ok(hr, "encoder ProcessInput");
  }
#if TEST
  int faked;
#endif
  void Pump() {
    var o = stackalloc long[4];   // once, outside the loop: this memory only comes back when the method ends
    try { while (!stop) {
      IntPtr ev; int type; if (C.Call(events, 3, IntPtr.Zero, (IntPtr)(&ev)) < 0) { if (!stop) Break("the card stopped"); return; } C.Call(ev, 33, (IntPtr)(&type)); int state = 0; C.Call(ev, 35, (IntPtr)(&state)); Marshal.Release(ev); Interlocked.Exchange(ref moved, Clock.Now);
      if (type == 1) { Break("error 0x" + state.ToString("x8")); return; }
      if (type == 601) lock (gate) need++;
      if (type == 602) {
        o[0] = o[1] = o[2] = o[3] = 0; uint status; int hr = C.Call(mft, 25, IntPtr.Zero, C.N(1), (IntPtr)o, (IntPtr)(&status)); if (o[3] != 0) Marshal.Release((IntPtr)o[3]);
        if (hr < 0) { if (hr == unchecked((int)0xC00D6D61)) { IntPtr t; if (C.Call(mft, 14, IntPtr.Zero, IntPtr.Zero, (IntPtr)(&t)) >= 0) { C.Call(mft, 16, IntPtr.Zero, t, IntPtr.Zero); Marshal.Release(t); } } continue; }
        var data = Mf.Bytes((IntPtr)o[1]); Marshal.Release((IntPtr)o[1]);
#if TEST
        if (Encoder.Fake == "mudo" || Encoder.Fake == "para" && Ready && ++faked > 60) continue;
#endif
        waiting = 0;
#if TEST
        if (Encoder.Fake == "pedaco" && data.Length > 300) { int c = data.Length / 4; for (int i = 0; i < 4; i++) { var q = new byte[i < 3 ? c : data.Length - 3 * c]; Buffer.BlockCopy(data, i * c, q, 0, q.Length); Take(q); } continue; }
        if (Encoder.Fake == "corta" && data.Length > 300) { Array.Resize(ref data, data.Length / 4); }
#endif
        Take(data);
      }
    } } catch (Exception e) { Break(e.Message); }
  }
  // Some cards hand out one picture in several pieces. Sent apart, each would pass for a whole picture and most of the screen would go black,
  // so they are joined here. A piece belongs to the picture before it unless it starts at the top. Some cards even cut in the middle of the data:
  // such a piece has no start of its own.
  readonly object join = new object(); byte[] whole, ahead; bool wholeKey, apart; long wholeAt; Timer flush;
  void Take(byte[] d) {
    bool key, sps, any, top, again = false; Scan(d, out key, out sps, out any, out top);
    lock (join) {
      bool cut = !Starts(d); if (cut) top = false; if (!any && !cut) { ahead = Join(ahead, d); return; }   // settings that came on their own go with the next picture
      if (!top) { Pieces++; if (whole != null) { whole = Join(whole, d); flush.Change(30, Timeout.Infinite); } else again = true; apart = true; }
      else {
        Flush(); long stamp; lock (stamps) stamp = stamps.Count > 0 ? stamps.Dequeue() : Clock.Now; if (ahead != null) { d = Join(ahead, d); ahead = null; Scan(d, out key, out sps, out any, out top); }
        if (key && !sps) { if (header == null) header = ReadHeader(); d = Join(header, d); }
        if (!apart) Emit(d, key, stamp); else { whole = d; wholeKey = key; wholeAt = stamp; if (flush == null) flush = new Timer(delegate { lock (join) Flush(); }); flush.Change(30, Timeout.Infinite); }
      }
    }
    if (again) Key();   // the start of that picture is already gone: make a new one
  }
  void Flush() { if (whole == null) return; var d = whole; whole = null; if (!stop) Emit(d, wholeKey, wholeAt); }
  static bool Starts(byte[] d) { int i = 0; while (i < d.Length && i < 8 && d[i] == 0) i++; return i >= 2 && i < d.Length && d[i] == 1; }
  static byte[] Join(byte[] a, byte[] b) { if (a == null) return b; var j = new byte[a.Length + b.Length]; a.CopyTo(j, 0); b.CopyTo(j, a.Length); return j; }
  byte[] ReadHeader() { IntPtr t; int n; C.Ok(C.Call(mft, 18, IntPtr.Zero, (IntPtr)(&t)), "GetOutputCurrentType"); try { if (C.Call(t, 14, C.Id(Mf.Header), (IntPtr)(&n)) < 0) return new byte[0]; var r = new byte[n]; fixed (byte* p = r) C.Call(t, 15, C.Id(Mf.Header), (IntPtr)p, C.N(n), IntPtr.Zero); return r; } finally { Marshal.Release(t); } }
  static void Scan(byte[] d, out bool key, out bool sps, out bool any, out bool top) { key = sps = any = top = false; for (int i = 0; i + 4 < d.Length; i++) if (d[i] == 0 && d[i + 1] == 0 && d[i + 2] == 1) { int k = d[i + 3] & 31; if (k == 5) key = true; if (k == 7) sps = true; if (k == 1 || k == 5) { any = true; top = (d[i + 4] & 0x80) != 0; return; } } }
  public override void Dispose() {
    lock (gate) { if (stop) return; stop = true; } var sd = IntPtr.Zero; Guid g1 = new Guid("97ec2ea4-0e42-4937-97ac-9d6d328824e1"); if (mft != IntPtr.Zero && Marshal.QueryInterface(mft, ref g1, out sd) >= 0) { C.Call(sd, 3); Marshal.Release(sd); }   // IMFShutdown ends the event queue
    if (pump.IsAlive) pump.Join(1500); lock (join) { whole = null; if (flush != null) flush.Dispose(); } C.Free(ref codec); C.Free(ref events); C.Free(ref mft); if (conv != null) conv.Dispose(); for (int i = 0; i < pool.Length; i++) C.Free(ref pool[i]); var m = manager; C.Free(ref m);
  }
}
// Two test pictures full of detail, and the check that what was encoded still looks like them.
sealed unsafe class Trial : IDisposable {
  const int w = 256, h = 144; readonly Gpu g; readonly int W, H; readonly IntPtr[] art = new IntPtr[2]; readonly int[][] want = new int[2][]; IntPtr small, copy; Converter make, shrink, back; Decoder dec; int[] got;
  public Trial(Gpu g, int W, int H) {
    this.g = g; this.W = W; this.H = H; try {
      small = g.Texture(w, h, 87, 0x20); copy = g.Readable(w, h, 87); make = new Converter(g, W, H, W, H, true); shrink = new Converter(g, W, H, w, h, false, true); var r = new Random(7);
      for (int n = 0; n < 2; n++) {
        var tile = new int[144]; for (int i = 0; i < 144; i++) tile[i] = r.Next(60, 190); var p = new uint[W * H]; uint x = 12345; for (int y = 0, k = 0; y < H; y++) for (int c = 0; c < W; c++, k++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; uint v = (uint)(tile[y * 9 / H * 16 + c * 16 / W] + (int)(x & 63) - 32); p[k] = 0xff000000 | v << 16 | v << 8 | v; }
        fixed (uint* q = p) art[n] = g.Picture(W, H, (IntPtr)q); shrink.Run(art[n], 0, W, H, small); want[n] = Look();
      }
      dec = new Decoder(g, delegate(IntPtr t, int slice, int tw, int th) { if (tw < W || th < H) return; if (back == null || !back.Fits(tw, th, w, h)) { if (back != null) back.Dispose(); back = new Converter(g, tw, th, w, h, false); } back.Run(t, slice, W, H, small); got = Look(); });
    } catch { Dispose(); throw; }
  }
  public void Draw(int n, IntPtr to) { make.Run(art[n], 0, W, H, to); }
  // The average of each of the 16 x 9 squares.
  int[] Look() {
    C.Call(g.Context, 47, copy, small); var m = stackalloc long[2]; C.Ok(C.Call(g.Context, 14, copy, IntPtr.Zero, C.N(1), IntPtr.Zero, (IntPtr)m), "Map"); var a = new int[144]; byte* p = (byte*)m[0]; int row = (int)m[1];
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) a[y / 16 * 16 + x / 16] += p[y * row + x * 4 + 1]; C.Call(g.Context, 15, copy, IntPtr.Zero); for (int i = 0; i < 144; i++) a[i] /= 256; return a;
  }
  public bool Same(byte[] d) { got = null; try { dec.Decode(d, d.Length); } catch (COMException) { return false; } if (got == null) return false; for (int n = 0; n < 2; n++) { int bad = 0; for (int i = 0; i < 144; i++) if (Math.Abs(got[i] - want[n][i]) > 24) bad++; if (bad == 0) return true; } return false; }
  public void Dispose() { if (dec != null) dec.Dispose(); foreach (var c in new[] { make, shrink, back }) if (c != null) c.Dispose(); for (int i = 0; i < 2; i++) C.Free(ref art[i]); C.Free(ref small); C.Free(ref copy); }
}
// H.264 made by Windows on the processor, for when the card can't. Heavier, so only one picture at a time: the ones that come meanwhile are dropped.
sealed unsafe class Software : Coder {
  readonly Gpu g; readonly int W, H, fps; readonly Action<byte[], bool, long> output; readonly object gate = new object(); readonly Thread work; readonly AutoResetEvent go = new AutoResetEvent(false); IntPtr mft, codec, nv12, copy; Converter conv; volatile bool stop, busy, wantKey = true; bool any; long stamp, clock; volatile int newBits; readonly Queue<long> stamps = new Queue<long>(); int room;
  public override bool Stuck { get { return false; } } public override bool Empty { get { lock (gate) return !any; } }
  public Software(Gpu g, int w, int h, int fps, int bits, Action<byte[], bool, long> output) {
    this.g = g; W = w; H = h; this.fps = fps; this.output = output; Name = "Windows (CPU)"; work = new Thread(Work); work.IsBackground = true;
    try {
      var obj = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("6ca50344-051a-4ded-9779-a43305165e35"))); var u = Marshal.GetIUnknownForObject(obj); mft = C.Query(u, Mf.Transform); Marshal.Release(u); Marshal.FinalReleaseComObject(obj); codec = C.Query(mft, "901db4c7-31ce-41a2-85dc-8fa0bf41b8da");
      Set("1c0608e9-370c-4710-8a58-cb6181c42423", 19, 0); Set("f7222374-2144-4815-b550-a37f8e12ee52", 19, (uint)bits); Set(Mf.LowLatency, 11, 1); Set("98332df8-03cd-476b-89fa-3f9e442dec9f", 19, 0);   // the last: speed before quality
      var t = Mf.Type(Mf.H264, W, H, fps); Mf.U32(t, Mf.Bits, (uint)bits); Mf.U32(t, Mf.Profile, 77); int hr = C.Call(mft, 16, IntPtr.Zero, t, IntPtr.Zero); Marshal.Release(t); C.Ok(hr, "SetOutputType");
      t = Mf.Type(Mf.Nv12, W, H, fps); hr = C.Call(mft, 15, IntPtr.Zero, t, IntPtr.Zero); Marshal.Release(t); C.Ok(hr, "SetInputType");
      var i = stackalloc int[3]; C.Ok(C.Call(mft, 7, IntPtr.Zero, (IntPtr)i), "GetOutputStreamInfo"); room = Math.Max(i[1], W * H * 3 / 2); C.Ok(C.Call(mft, 23, C.N(0x10000000), IntPtr.Zero), "Begin"); C.Ok(C.Call(mft, 23, C.N(0x10000003), IntPtr.Zero), "Start");
      nv12 = g.Texture(W, H, 103, 0x20); copy = g.Readable(W, H, 103); Ready = true; work.Start();
    } catch (Exception e) { Dispose(); throw new Exception(Name + ": " + e.Message); }
  }
  void Set(string id, ushort kind, uint v) { var b = stackalloc byte[24]; for (int i = 0; i < 24; i++) b[i] = 0; *(ushort*)b = kind; if (kind == 11) *(short*)(b + 8) = (short)(v != 0 ? -1 : 0); else *(uint*)(b + 8) = v; C.Call(codec, 9, C.Id(id), (IntPtr)b); }
  public override void Frame(IntPtr texture, int texW, int texH, int w, int h, long at) {
    lock (gate) {
      if (stop) return; if (busy) { Dropped++; return; }
      if (conv == null || !conv.Fits(texW, texH, W, H)) { if (conv != null) conv.Dispose(); conv = new Converter(g, texW, texH, W, H, true); }
      conv.Run(texture, 0, w, h, nv12); any = true; stamp = at; busy = true; go.Set();
    }
  }
  public override void SetBits(int bits) { newBits = bits; } public override void Key() { wantKey = true; lock (gate) if (!stop && any && !busy) { stamp = Clock.Now; busy = true; go.Set(); } }
  void Work() { try { while (true) { go.WaitOne(); if (stop) return; Encode(); busy = false; if (wantKey) Key(); } } catch (Exception e) { var f = Failed; if (!stop && f != null) f(this, Name + ": " + e.Message); } }
  void Encode() {
    if (newBits != 0) { Set("f7222374-2144-4815-b550-a37f8e12ee52", 19, (uint)newBits); newBits = 0; } if (wantKey) { wantKey = false; Set("398c1b98-8353-475a-9ef2-8f265d260345", 19, 1); }
    int size = W * H * 3 / 2; IntPtr b, s, p; C.Ok(Mf.MFCreateMemoryBuffer((uint)size, out b), "MemoryBuffer");
    try {
      C.Call(g.Context, 47, copy, nv12); C.Ok(C.Call(b, 3, (IntPtr)(&p), IntPtr.Zero, IntPtr.Zero), "Lock"); var m = stackalloc long[2]; int hr = C.Call(g.Context, 14, copy, IntPtr.Zero, C.N(1), IntPtr.Zero, (IntPtr)m);
      if (hr >= 0) { int row = (int)m[1]; byte* from = (byte*)m[0]; for (int y = 0; y < H * 3 / 2; y++) Buffer.MemoryCopy(from + (long)y * row, (byte*)p + (long)y * W, W, W); C.Call(g.Context, 15, copy, IntPtr.Zero); } C.Call(b, 4); C.Ok(hr, "Map"); C.Call(b, 6, C.N(size));
      C.Ok(Mf.MFCreateSample(out s), "Sample"); C.Call(s, 42, b); clock = Math.Max(clock + 1, stamp / 100); C.Call(s, 36, C.N(clock)); C.Call(s, 38, C.N(10000000 / fps)); stamps.Enqueue(stamp); hr = C.Call(mft, 24, IntPtr.Zero, s, IntPtr.Zero); Marshal.Release(s); C.Ok(hr, "ProcessInput");
    } finally { Marshal.Release(b); }
    while (!stop && Out()) { }
  }
  bool Out() {
    IntPtr b, s; C.Ok(Mf.MFCreateMemoryBuffer((uint)room, out b), "MemoryBuffer"); int hr = Mf.MFCreateSample(out s); if (hr >= 0) C.Call(s, 42, b); Marshal.Release(b); C.Ok(hr, "Sample"); byte[] d;
    try { var o = stackalloc long[4]; o[0] = o[2] = o[3] = 0; o[1] = (long)s; uint status; hr = C.Call(mft, 25, IntPtr.Zero, C.N(1), (IntPtr)o, (IntPtr)(&status)); if (o[3] != 0) Marshal.Release((IntPtr)o[3]); if (hr == unchecked((int)0xC00D6D72)) return false; C.Ok(hr, "ProcessOutput"); d = Mf.Bytes(s); } finally { Marshal.Release(s); }
    bool key = false; for (int i = 0; i + 3 < d.Length; i++) if (d[i] == 0 && d[i + 1] == 0 && d[i + 2] == 1) { int k = d[i + 3] & 31; if (k == 5) key = true; if (k == 1 || k == 5) break; }
    if (!stop) output(d, key, stamps.Count > 0 ? stamps.Dequeue() : Clock.Now); return true;
  }
  public override void Dispose() { lock (gate) { if (stop) return; stop = true; } go.Set(); if (work.IsAlive && Thread.CurrentThread != work) work.Join(1500); C.Free(ref codec); C.Free(ref mft); if (conv != null) conv.Dispose(); C.Free(ref nv12); C.Free(ref copy); }
}
// Windows' own H.264 decoder, on the graphics card.
sealed unsafe class Decoder : IDisposable {
  IntPtr mft, manager; readonly Action<IntPtr, int, int, int> picture; long clock; int texW, texH;
  public Decoder(Gpu g, Action<IntPtr, int, int, int> picture) {
    this.picture = picture; Mf.Start(); manager = Mf.Manager(g); var k = Type.GetTypeFromCLSID(new Guid("62ce7e72-4c71-4d20-b15d-452831a87d9d")); var obj = Activator.CreateInstance(k); var u = Marshal.GetIUnknownForObject(obj); mft = C.Query(u, Mf.Transform); Marshal.Release(u); Marshal.FinalReleaseComObject(obj);
    IntPtr at; C.Ok(C.Call(mft, 8, (IntPtr)(&at)), "GetAttributes"); Mf.U32(at, Mf.LowLatency, 1); Marshal.Release(at); C.Ok(C.Call(mft, 23, C.N(2), manager), "decoder SetD3DManager");
    var t = Mf.Type(Mf.H264, 1920, 1080, 60); int hr = C.Call(mft, 15, IntPtr.Zero, t, IntPtr.Zero); Marshal.Release(t); C.Ok(hr, "decoder SetInputType"); PickOutput(); C.Call(mft, 23, C.N(0x10000000), IntPtr.Zero); C.Call(mft, 23, C.N(0x10000003), IntPtr.Zero);
  }
  void PickOutput() {
    for (int i = 0; i < 20; i++) { IntPtr t; if (C.Call(mft, 14, IntPtr.Zero, C.N(i), (IntPtr)(&t)) < 0) break; Guid s; C.Call(t, 10, C.Id(Mf.Sub), (IntPtr)(&s)); bool ok = s == new Guid(Mf.Nv12); if (ok) { long z; C.Call(t, 8, C.Id(Mf.Size), (IntPtr)(&z)); texW = (int)(z >> 32); texH = (int)z; C.Ok(C.Call(mft, 16, IntPtr.Zero, t, IntPtr.Zero), "decoder SetOutputType"); } Marshal.Release(t); if (ok) return; }
    throw new Exception("decoder: no NV12");
  }
  public void Decode(byte[] d, int n) {
    IntPtr b, p, s; C.Ok(Mf.MFCreateMemoryBuffer((uint)n, out b), "MemoryBuffer"); C.Call(b, 3, (IntPtr)(&p), IntPtr.Zero, IntPtr.Zero); Marshal.Copy(d, 0, p, n); C.Call(b, 4); C.Call(b, 6, C.N(n)); Mf.MFCreateSample(out s); C.Call(s, 42, b); C.Call(s, 36, C.N(clock += 166666)); Marshal.Release(b);
    int hr = C.Call(mft, 24, IntPtr.Zero, s, IntPtr.Zero); if (hr == unchecked((int)0xC00D36B5)) { Drain(); hr = C.Call(mft, 24, IntPtr.Zero, s, IntPtr.Zero); } Marshal.Release(s); C.Ok(hr, "decoder ProcessInput"); Drain();
  }
  void Drain() {
    for (int guard = 0; guard < 40; guard++) {
      var o = stackalloc long[4]; o[0] = o[1] = o[2] = o[3] = 0; uint status; int hr = C.Call(mft, 25, IntPtr.Zero, C.N(1), (IntPtr)o, (IntPtr)(&status)); if (o[3] != 0) Marshal.Release((IntPtr)o[3]);
      if (hr == unchecked((int)0xC00D6D61)) { PickOutput(); continue; } if (hr == unchecked((int)0xC00D6D72)) return; C.Ok(hr, "decoder ProcessOutput"); if (o[1] == 0) return;
      IntPtr b, x, t; int slice; try { C.Ok(C.Call((IntPtr)o[1], 40, IntPtr.Zero, (IntPtr)(&b)), "GetBufferByIndex"); x = C.Query(b, "e7174cfa-1c9e-48b1-8866-626226bfc258"); C.Ok(C.Call(x, 3, C.Id(Gpu.Tex2D), (IntPtr)(&t)), "GetResource"); C.Call(x, 4, (IntPtr)(&slice)); picture(t, slice, texW, texH); Marshal.Release(t); Marshal.Release(x); Marshal.Release(b); } finally { Marshal.Release((IntPtr)o[1]); }
    }
  }
  public void Dispose() { C.Free(ref mft); C.Free(ref manager); }
}
static class Clock { static readonly double k = 1e9 / System.Diagnostics.Stopwatch.Frequency; public static long Now { get { return (long)(System.Diagnostics.Stopwatch.GetTimestamp() * k); } } }   // nanoseconds
