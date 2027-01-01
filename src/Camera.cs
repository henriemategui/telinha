// The camera, read by Windows itself. It opens only when the person turns it on here, and the microphone is never touched.
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Threading;
sealed unsafe class Camera : ISource {
  public sealed class Device { public string Id, Name; }
  [DllImport("mf.dll")] static extern int MFEnumDeviceSources(IntPtr attributes, out IntPtr list, out uint count);
  [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IntPtr a, uint size);
  [DllImport("mfreadwrite.dll")] static extern int MFCreateSourceReaderFromMediaSource(IntPtr source, IntPtr attributes, out IntPtr reader);
  const string Rgb = "00000016-0000-0010-8000-00aa00389b71"; static readonly IntPtr First = C.N(0xFFFFFFFC), All = C.N(0xFFFFFFFE);
  readonly Gpu g; readonly Action<IntPtr, int, int, int, int> frame; IntPtr source, reader, texture; int stride; byte[] flat; readonly object gate = new object(); volatile bool stop; Thread loop;
  public int Width { get; private set; } public int Height { get; private set; } public event Action Ended; public string Problem { get; private set; }

  // Looks at each camera without turning any on, until "see" says it found the right one.
  static void Each(Func<IntPtr, bool> see) {
    Mf.Start(); IntPtr a, list; uint count; C.Ok(MFCreateAttributes(out a, 1), "Attributes"); Mf.Gu(a, "c60ac5fe-252a-478f-a0ef-bc8fa5f7cad3", "8ac3587a-4ae7-42d8-99e0-0a6013eef90f"); int hr = MFEnumDeviceSources(a, out list, out count); Marshal.Release(a); C.Ok(hr, "EnumDeviceSources"); bool found = false;
    try { for (int i = 0; i < count; i++) { var d = Marshal.ReadIntPtr(list, i * 8); try { if (!found) found = see(d); } finally { Marshal.Release(d); } } } finally { Marshal.FreeCoTaskMem(list); }
  }
  static string Text(IntPtr a, string key) { char* s; int n; if (C.Call(a, 13, C.Id(key), (IntPtr)(&s), (IntPtr)(&n)) < 0) return ""; var r = new string(s); Marshal.FreeCoTaskMem((IntPtr)s); return r; }
  static string IdOf(IntPtr a) { return Text(a, "58f0aad8-22bf-4f8a-bb3d-d2c4978c6e2f"); }
  public static List<Device> List() {
    var l = new List<Device>();
#if TEST
    if (Fake != null) { l.Add(new Device { Id = "a", Name = "Camera falsa" }); l.Add(new Device { Id = "b", Name = "Outra camera" }); return l; }
#endif
    Each(delegate(IntPtr a) { l.Add(new Device { Id = IdOf(a), Name = Text(a, "60d0e559-52f8-4fa2-bbce-acdb34a8ec01") }); return false; }); return l;
  }
  static string Why(int hr) { return hr == unchecked((int)0x80070005) ? Room.T("O Windows está bloqueando a câmera. Libere em Configurações, Privacidade e segurança, Câmera.", "Windows is blocking the camera. Allow it in Settings, Privacy & security, Camera.") : Room.T("A câmera não respondeu. Veja se outro programa está usando.", "The camera did not respond. Check whether another program is using it."); }

  public Camera(Gpu g, string id, Action<IntPtr, int, int, int, int> frame) {
    this.g = g; this.frame = frame; Problem = "";
#if TEST
    if (Fake == "1") { Width = 1280; Height = 720; return; }
#endif
    try { Open(id); } catch (COMException e) { Close(); throw new Exception(Why(e.ErrorCode), e); } catch { Close(); throw; }
  }
  void Open(string id) {
    IntPtr at, t, best = IntPtr.Zero; Mf.Start(); C.Ok(MFCreateAttributes(out at, 2), "Attributes"); Mf.U32(at, "0f81da2c-b537-4672-a8b2-a681b17307a3", 1); Mf.U32(at, Mf.LowLatency, 1); int hr = 0;   // lets Windows convert whatever the camera delivers
#if TEST
    if (Fake != null) hr = MFCreateSourceReaderFromURL(Fake, at, out reader); else
#endif
    { bool known = false; if (!string.IsNullOrEmpty(id)) Each(delegate(IntPtr a) { return known = IdOf(a) == id; }); bool any = false; Each(delegate(IntPtr a) { if (known && IdOf(a) != id) return false; any = true; IntPtr s; hr = C.Call(a, 33, C.Id("279a808d-aec7-40c8-9c6b-a6b492c78a66"), (IntPtr)(&s)); if (hr >= 0) source = s; return true; });
      if (!any) { Marshal.Release(at); throw new Exception(Room.T("Nenhuma câmera encontrada neste PC.", "No camera found on this PC.")); } if (hr >= 0) hr = MFCreateSourceReaderFromMediaSource(source, at, out reader); }
    Marshal.Release(at); C.Ok(hr, "SourceReader"); C.Call(reader, 4, All, IntPtr.Zero); C.Ok(C.Call(reader, 4, First, C.N(1)), "SetStreamSelection");
    // About 720p at 30 frames: enough for a face, and light for the connection.
    double top = double.MinValue; for (int i = 0; i < 500; i++) { if (C.Call(reader, 5, First, C.N(i), (IntPtr)(&t)) < 0) break; long z = 0, r = 0; C.Call(t, 8, C.Id(Mf.Size), (IntPtr)(&z)); C.Call(t, 8, C.Id(Mf.Rate), (IntPtr)(&r)); int w = (int)(z >> 32), h = (int)z; double fps = (uint)r == 0 ? 0 : (r >> 32) / (double)(uint)r, score = Math.Min(24, fps) * 1e5 + Math.Min(h, 720) * 100 - Math.Max(0, h - 720) * 200 + Math.Min(w, 1280) / 10.0 - Math.Abs(fps - 30); if (w >= 160 && h >= 120 && w <= 4096 && h <= 4096 && score > top) { top = score; C.Free(ref best); best = t; } else Marshal.Release(t); }
    if (best == IntPtr.Zero) throw new COMException("no format", -1); long size; C.Call(best, 8, C.Id(Mf.Size), (IntPtr)(&size)); hr = C.Call(reader, 7, First, IntPtr.Zero, best); Marshal.Release(best); C.Ok(hr, "camera format");
    C.Ok(Mf.MFCreateMediaType(out t), "MediaType"); Mf.Gu(t, Mf.Major, Mf.Video); Mf.Gu(t, Mf.Sub, Rgb); Mf.U64(t, Mf.Size, (int)(size >> 32), (int)size); hr = C.Call(reader, 7, First, IntPtr.Zero, t); Marshal.Release(t); C.Ok(hr, "camera output"); Measure();
  }
  void Measure() { IntPtr t; long z; int s; C.Ok(C.Call(reader, 6, First, (IntPtr)(&t)), "GetCurrentMediaType"); C.Call(t, 8, C.Id(Mf.Size), (IntPtr)(&z)); if (C.Call(t, 7, C.Id("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"), (IntPtr)(&s)) < 0) s = (int)(z >> 32) * 4; Marshal.Release(t); int w = (int)(z >> 32), h = (int)z; if (w < 16 || h < 16 || w > 8192 || h > 8192) throw new COMException("size", -1); stride = s; if (w != Width || h != Height) { Width = w; Height = h; lock (gate) C.Free(ref texture); } }
  public void Start(int fps) { loop = new Thread(Run) { IsBackground = true, Name = "camera" }; loop.Start(); }
  // This thread owns the camera: whatever happens, it is the one that turns it off.
  void Run() {
    try {
#if TEST
      if (Fake == "1") { Pretend(); return; }
#endif
      while (!stop) { int index, flags; long at; IntPtr s = IntPtr.Zero; int hr = C.Call(reader, 9, First, IntPtr.Zero, (IntPtr)(&index), (IntPtr)(&flags), (IntPtr)(&at), (IntPtr)(&s)); if (hr < 0 || (flags & 3) != 0) { if (s != IntPtr.Zero) Marshal.Release(s); Problem = Why(hr); break; } try { if ((flags & 0x20) != 0) Measure(); if (s != IntPtr.Zero) Take(s); } finally { if (s != IntPtr.Zero) Marshal.Release(s); } }
    } catch (Exception e) { Problem = Why(0); if (Room.Log != null) Room.Log(e); } finally { Close(); lock (gate) C.Free(ref texture); }
    var x = Ended; if (!stop && x != null) x();
  }
  void Take(IntPtr sample) {
    IntPtr b, two, p; int pitch, n = Width * 4; C.Ok(C.Call(sample, 41, (IntPtr)(&b)), "ConvertToContiguousBuffer"); var iid = new Guid("7dc9d5f9-9ed9-44ec-9bbf-0600bb589fbb"); bool flat2 = Marshal.QueryInterface(b, ref iid, out two) < 0;
    try {
      if (!flat2) { C.Ok(C.Call(two, 3, (IntPtr)(&p), (IntPtr)(&pitch)), "Lock2D"); try { if (Math.Abs(pitch) >= n) Show(p, pitch); } finally { C.Call(two, 4); } return; }
      int size; C.Ok(C.Call(b, 3, (IntPtr)(&p), IntPtr.Zero, (IntPtr)(&size)), "Lock"); try { pitch = stride; if (Math.Abs(pitch) < n || size < (long)Math.Abs(pitch) * (Height - 1) + n) return; Show(pitch < 0 ? p + -pitch * (Height - 1) : p, pitch); } finally { C.Call(b, 4); }
    } finally { if (!flat2) Marshal.Release(two); Marshal.Release(b); }
  }
  // From here on it is a picture on the graphics card, like a captured screen. Some cameras deliver it upside down.
  void Show(IntPtr p, int pitch) {
    lock (gate) { if (stop) return; if (texture == IntPtr.Zero) texture = g.Texture(Width, Height, 87, 0x28);
      if (pitch > 0) C.Call(g.Context, 48, texture, IntPtr.Zero, IntPtr.Zero, p, C.N(pitch), IntPtr.Zero); else { int n = Width * 4; if (flat == null || flat.Length != n * Height) flat = new byte[n * Height]; for (int y = 0; y < Height; y++) Marshal.Copy(p + y * pitch, flat, y * n, n); fixed (byte* q = flat) C.Call(g.Context, 48, texture, IntPtr.Zero, IntPtr.Zero, (IntPtr)q, C.N(n), IntPtr.Zero); }
      frame(texture, Width, Height, Width, Height); }
  }
  void Close() { C.Free(ref reader); if (source != IntPtr.Zero) C.Call(source, 12); C.Free(ref source); }
  public void Dispose() { lock (gate) { if (stop) return; stop = true; } if (loop == null) Close(); else if (Thread.CurrentThread != loop) loop.Join(3000); }
#if TEST
  // "1" draws a moving picture; anything else is a video file read through the same steps as a camera.
  public static readonly string Fake = Environment.GetEnvironmentVariable("P2P_CAM"); [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, IntPtr a, out IntPtr r);
  void Pretend() {
    using (var b = new System.Drawing.Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) using (var d = System.Drawing.Graphics.FromImage(b)) { d.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; for (int n = 0; !stop; n++) {
      Func<string, System.Drawing.Brush> c = s => new System.Drawing.SolidBrush(System.Drawing.ColorTranslator.FromHtml(s)); int sway = (int)(Math.Sin(n / 20.0) * 30); d.Clear(System.Drawing.ColorTranslator.FromHtml("#cfd8e6")); d.FillRectangle(c("#9db0c9"), 0, 560, 1280, 160); d.FillRectangle(c("#e2574c"), 60, 60, 130, 90); d.FillEllipse(c("#4c6b8a"), 340 + sway, 520, 600, 520); d.FillEllipse(c("#3a2a22"), 455 + sway, 130, 370, 400); d.FillEllipse(c("#e9b893"), 490 + sway, 190, 300, 370); d.FillEllipse(c("#2b2320"), 560 + sway, 340, 30, 36); d.FillEllipse(c("#2b2320"), 690 + sway, 340, 30, 36); d.DrawArc(new System.Drawing.Pen(System.Drawing.ColorTranslator.FromHtml("#8a4b3a"), 9), 580 + sway, 400, 120, 80, 20, 140);
      var l = b.LockBits(new System.Drawing.Rectangle(0, 0, Width, Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat); try { Show(l.Scan0, l.Stride); } finally { b.UnlockBits(l); } Thread.Sleep(20); } }
  }
#endif
}
