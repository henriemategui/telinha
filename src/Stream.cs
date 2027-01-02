using System; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Timer = System.Threading.Timer;
// My screen: captured and encoded once, sent to each viewer.
sealed class Share : IDisposable {
  readonly Gpu g; readonly Encoder enc; readonly ISource cap; readonly List<Sending> to = new List<Sending>(); readonly Timer tune; int captured, made; readonly int max; int bits; public string Codec { get { return enc.Name; } } public event Action Ended; volatile bool stopped;
  public PcSound Sound { get; private set; } Share heir; public readonly bool Cam, Alone; volatile bool over; public bool Over { get { return over; } } public string Problem { get { return cap.Problem != "" ? cap.Problem : enc.Problem; } }   // the camera goes without sound; "Alone" is the sound without a screen
  delegate ISource Opener(Gpu g, Action<IntPtr, int, int, int, int> frame);
  public Share(IntPtr target, bool monitor, int maxHeight, int fps, bool everything, int only, Share old) : this((g, f) => new Capture(g, target, monitor, f), maxHeight, fps, everything, only, false, false, old) { }
  public static Share Camera(string id) { return new Share((g, f) => new Camera(g, id, f), 720, 30, false, 0, true, false, null); }
  public static Share PcAudio(System.Drawing.Bitmap card, bool everything, int only, Share old) { return new Share((g, f) => new Card(g, card, f), Card.H, Card.Rate, everything, only, false, true, old); }
  // "old" is what was being shared until now: whoever was watching it goes on to this one, over the same connection.
  Share(Opener open, int maxHeight, int fps, bool everything, int only, bool camera, bool alone, Share old) {
    Cam = camera; Alone = alone; g = new Gpu(); Encoder e = null; try { cap = open(g, delegate(IntPtr t, int tw, int th, int w, int h) { captured++; lock (look) { if (stopped) return; Marshal.AddRef(t); C.Free(ref last); last = t; lw = tw; lh = th; pw = w; ph = h; if (mirror != null) mirror(t, tw, th, w, h); } if (e == null || !Watched) return; if (!alone && bits < e.W * (double)e.H * fps * 0.03 && (captured & 1) == 0) return; e.Frame(t, tw, th, w, h, Clock.Now); }); } catch { g.Dispose(); throw; }   // on slow connections, fewer frames but sharper
    double k = maxHeight == 0 ? 1 : Math.Min(1, Math.Min(maxHeight / (double)cap.Height, maxHeight * 16 / 9.0 / cap.Width)); k = Math.Min(k, 4096.0 / Math.Max(cap.Width, cap.Height)); int ow = Math.Max(160, (int)(cap.Width * k)) + 1 & ~1, oh = Math.Max(128, (int)(cap.Height * k)) + 1 & ~1; max = (int)Math.Min(40e6, Math.Max(1.5e6, ow * (double)oh * fps * 0.13)); if (alone) max = 400000; bits = (int)Math.Min(max, 5e6);
    try { e = enc = new Encoder(g, ow, oh, fps, bits, delegate(byte[] d, bool full, long stamp) { made++; foreach (var s in All()) s.Frame(d, full, stamp, ow, oh); }); } catch { cap.Dispose(); g.Dispose(); throw; }
    enc.Changed = Nudge; cap.Ended += delegate { over = true; var x = Ended; if (x != null) x(); }; cap.Start(fps);
    if (!camera) { Func<bool> wanted = delegate { return Watched; }; PcSound.Packet send = delegate(byte[] now, byte[] before, uint number, bool last) { foreach (var s in All()) s.Sound(now, before, number, last); }; if (old == null) Sound = new PcSound(everything, only, wanted, send); else { old.Sound.Choose(everything, only); Take(old); Sound = old.Sound; old.Sound = null; Sound.Aim(wanted, send); } }
    tune = new Timer(delegate { Tune(); }, null, 200, 200);
  }
  // My own picture, straight from the capture: nothing is encoded or sent for it. A still window sends one frame only, so the last one is kept.
  readonly object look = new object(); Action<IntPtr, int, int, int, int> mirror; IntPtr last; int lw, lh, pw, ph; public Gpu Gpu { get { return g; } } public void Mirror(Action<IntPtr, int, int, int, int> to) { lock (look) { mirror = to; if (to != null && last != IntPtr.Zero) to(last, lw, lh, pw, ph); } }
  Sending[] All() { lock (to) return to.ToArray(); } bool Watched { get { lock (to) return to.Count > 0; } }
  // From here on nothing is sent to anyone, whatever happens to the rest.
  bool shut; public void Cut() { Sending[] l; lock (to) { shut = true; l = to.ToArray(); to.Clear(); } foreach (var s in l) s.Dispose(); }
  public void Add(Link l) { Share next; Sending s = null; lock (to) { if (shut) return; next = heir; if (next == null) { s = new Sending(l, max, Nudge) { Owner = this }; to.Add(s); } } if (next != null) { next.Add(l); return; } l.Closed += delegate { s.Owner.Drop(s); }; if (l.IsClosed) { s.Owner.Drop(s); s.Dispose(); } }
  void Drop(Sending s) { lock (to) to.Remove(s); }
  void Take(Share old) { Sending[] l; lock (old.to) { l = old.to.ToArray(); old.to.Clear(); old.heir = this; } foreach (var s in l) { s.Aim(this, max, Nudge); lock (to) to.Add(s); if (s.Link.IsClosed) Drop(s); } Nudge(); }
  // Asks for a full frame. A still window may have sent its only frame before anyone was watching, so that one is used.
  void Nudge() { if (stopped) return; enc.Key(); if (enc.Empty) lock (look) if (!stopped && last != IntPtr.Zero) enc.Frame(last, lw, lh, pw, ph, Clock.Now); }
  void Tune() { var l = All().Where(s => s.Link.Connected).ToArray(); if (l.Length == 0) return; int b = (int)l.Min(s => s.Rate); if (Math.Abs(b - bits) > bits * 0.04) { bits = b; enc.SetBits(b); } }   // one encoding for everyone: the slowest viewer sets the quality
#if TEST
  public string Count() { return "captados " + captured + " descartados " + enc.Dropped + " codificados " + made; }
#endif
  public string Describe(ref long last) { var l = All(); long n = l.Sum(s => s.Bytes), was = last; last = n; return ((n - was) * 8 / 1e6).ToString("0.0") + " Mbps, " + l.Count(s => s.Link.Connected) + Room.T(" assistindo", " watching") + ", " + enc.Name + (enc.Pieces > 0 ? " [" + enc.Pieces + "]" : ""); } public string Why { get { return enc.Why; } } public int Bits { get { return bits; } } public Sending First { get { return All().FirstOrDefault(); } }
  // Each part is closed even if another one fails.
  public void Dispose() { if (stopped) return; stopped = true; Cut(); Close(delegate { if (Sound != null) Sound.Dispose(); }); Close(tune.Dispose); Close(cap.Dispose); Close(enc.Dispose); Close(delegate { lock (look) { mirror = null; C.Free(ref last); } }); Close(g.Dispose); }
  static void Close(Action part) { try { part();
#if TEST
      if (Fail) throw new InvalidOperationException("teste");
#endif
    } catch (Exception e) { if (Room.Log != null) Room.Log(e); } }
#if TEST
  public static bool Fail;
#endif
}
// Someone's screen: receive, decode, draw.
sealed unsafe class Viewer : Control {
  Gpu g; Decoder dec; Converter conv; IntPtr chain, lastTex; int cw, ch, w, h, sizeW, sizeH, lastSlice, texW, texH; readonly object gate = new object(); public volatile int Shown; public string Error = ""; public readonly Receiving Net; public readonly Speaker Speaker; readonly Share mine; public volatile bool Idle; public readonly bool Cam; public bool Mine { get { return mine != null; } } public bool Silent { get { return Mine || Cam; } } public readonly string Peer; public int PictureWidth { get { return w; } } public int PictureHeight { get { return h; } }
  public Action<System.Drawing.Graphics> Blank; public Action Reshaped; public Viewer(string peer, Link l, bool camera) { Peer = peer; Cam = camera; SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true); Net = new Receiving(l); if (!camera) { Speaker = new Speaker(); Net.Sound = Speaker.Got; } }
  public Viewer(string me, Share s) { Peer = me; mine = s; Cam = s.Cam; SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true); }
  void Reflect(IntPtr t, int tw, int th, int w, int h) { lock (gate) { bool other = this.w != w || this.h != h; this.w = w; this.h = h; if (other && Reshaped != null) Reshaped(); try { Draw(t, 0, tw, th); } catch (COMException e) { Error = e.Message; } } }
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Measure(); lock (gate) { if (g == null) { if (mine != null) g = mine.Gpu; else { g = new Gpu(); dec = new Decoder(g, Draw); } } C.Free(ref chain); if (conv != null) conv.Dispose(); conv = null; chain = g.SwapChain(Handle, sizeW, sizeH); cw = sizeW; ch = sizeH; } if (mine != null) mine.Mirror(Reflect); else Net.Ready = Got; }
  public volatile bool Still; protected override void WndProc(ref System.Windows.Forms.Message m) { if (m.Msg == 0x84 && Still) { m.Result = C.N(-1); return; } base.WndProc(ref m); }   // the floating window handles the mouse
  void Measure() { sizeW = Math.Max(16, ClientSize.Width); sizeH = Math.Max(16, ClientSize.Height); }
  protected override void OnPaint(PaintEventArgs e) { if (Shown == 0) { if (Blank != null) Blank(e.Graphics); else e.Graphics.Clear(BackColor); } else Redraw(); } protected override void OnResize(EventArgs e) { base.OnResize(e); Measure(); Redraw(); }
  void Got(byte[] d, int n, int w, int h) { lock (gate) { if (dec == null) return; bool other = this.w != w || this.h != h; this.w = w; this.h = h; if (other && Reshaped != null) Reshaped(); try { dec.Decode(d, n); Error = ""; } catch (COMException e) { Error = e.Message; Net.Again(); } } }
  void Draw(IntPtr t, int slice, int tw, int th) { if (chain == IntPtr.Zero || w < 16 || h < 16 || w > tw || h > th) return; Marshal.AddRef(t); C.Free(ref lastTex); lastTex = t; lastSlice = slice; texW = tw; texH = th; if (Idle) return; Put(); if (Shown++ == 0) Hub.Note("primeiro quadro na tela"); }
  void Redraw() { if (!Monitor.TryEnter(gate, 40)) return; try { if (chain != IntPtr.Zero && lastTex != IntPtr.Zero) Put(); } catch (COMException e) { Error = e.Message; } finally { Monitor.Exit(gate); } }   // the window never waits long for a picture still being decoded
  void Put() {
    if (cw != sizeW || ch != sizeH) { cw = sizeW; ch = sizeH; C.Call(g.Context, 110); C.Ok(C.Call(chain, 13, IntPtr.Zero, C.N(cw), C.N(ch), IntPtr.Zero, IntPtr.Zero), "ResizeBuffers"); } if (conv == null || !conv.Fits(texW, texH, cw, ch)) { if (conv != null) conv.Dispose(); conv = new Converter(g, texW, texH, cw, ch, false, mine != null); }
    IntPtr b; C.Ok(C.Call(chain, 9, IntPtr.Zero, C.Id(Gpu.Tex2D), (IntPtr)(&b)), "GetBuffer"); try { conv.Run(lastTex, lastSlice, w, h, b); } finally { Marshal.Release(b); } C.Call(chain, 8, IntPtr.Zero, IntPtr.Zero);
  }
  protected override void Dispose(bool all) { if (mine != null) mine.Mirror(null); else { Net.Sound = null; if (Speaker != null) Speaker.Dispose(); Net.Dispose(); Net.Ready = null; } lock (gate) { C.Free(ref lastTex); if (conv != null) conv.Dispose(); conv = null; C.Free(ref chain); if (dec != null) dec.Dispose(); dec = null; if (g != null && mine == null) g.Dispose(); g = null; } base.Dispose(all); }
}
