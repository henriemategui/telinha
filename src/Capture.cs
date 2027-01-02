using System; using System.Runtime.CompilerServices; using System.Runtime.InteropServices; using System.Runtime.InteropServices.WindowsRuntime; using System.Threading; using Windows.Graphics.Capture; using Windows.Graphics.DirectX; using Windows.Graphics.DirectX.Direct3D11;
[ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICaptureItemInterop { IntPtr CreateForWindow(IntPtr window, ref Guid iid); IntPtr CreateForMonitor(IntPtr monitor, ref Guid iid); }
[ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDxgiAccess { IntPtr GetInterface(ref Guid iid); }
// Anything that delivers pictures to share: a window, a screen or the camera.
interface ISource : IDisposable { int Width { get; } int Height { get; } string Problem { get; } event Action Ended; void Start(int fps); }
// Windows' own capture: one window or one whole screen. Windows delivers a frame only when something changes.
sealed class Capture : ISource {
  [DllImport("d3d11.dll", PreserveSig = false)] static extern void CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);
  readonly IDirect3DDevice device; readonly GraphicsCaptureItem item; readonly Direct3D11CaptureFramePool pool; readonly GraphicsCaptureSession session; Windows.Graphics.SizeInt32 size; readonly Action<IntPtr, int, int, int, int> frame; readonly object gate = new object(); bool closed;
  public int Width { get { return size.Width; } } public int Height { get { return size.Height; } } public event Action Ended; public string Note = ""; public string Problem { get { return ""; } }
  public Capture(Gpu g, IntPtr target, bool monitor, Action<IntPtr, int, int, int, int> frame) {
    this.frame = frame; var d = C.Query(g.Device, "54ec77fa-1377-44e6-8c32-88fd5f44c84c"); IntPtr p; CreateDirect3D11DeviceFromDXGIDevice(d, out p); Marshal.Release(d); device = (IDirect3DDevice)Marshal.GetObjectForIUnknown(p); Marshal.Release(p);
    var f = (ICaptureItemInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem)); var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    p = monitor ? f.CreateForMonitor(target, ref iid) : f.CreateForWindow(target, ref iid); item = (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(p); Marshal.Release(p);
    size = item.Size; pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size); session = pool.CreateCaptureSession(item);
    try { NoBorder(session); } catch (Exception e) { Note += "border " + e.Message; }
    pool.FrameArrived += Arrived; item.Closed += delegate { var e = Ended; if (e != null) e(); };
  }
  // Windows 10 has no way to hide the yellow border, and only recent versions of 11 limit the frames. .NET refuses a whole method
  // that mentions something missing, so each of these stays in a method of its own, where the error can be caught.
  [MethodImpl(MethodImplOptions.NoInlining)] static void NoBorder(GraphicsCaptureSession s) { s.IsBorderRequired = false; }
  [MethodImpl(MethodImplOptions.NoInlining)] static void Limit(GraphicsCaptureSession s, int fps) { s.MinUpdateInterval = TimeSpan.FromMilliseconds(Math.Max(1, 1000.0 / fps - 3)); }
  public void Start(int fps) { try { Limit(session, fps); } catch (Exception e) { Note += "interval " + e.Message; gap = 960000000L / fps; late = new Timer(delegate { lock (gate) if (!closed && held != null) { var f = held; held = null; try { Give(f); } catch (Exception x) { Note += "late " + x.Message; } } }); } session.StartCapture(); }
  // Without Windows' own limit: a frame that comes too early waits, and a newer one takes its place. The last one is never lost.
  long gap, due; Timer late; Direct3D11CaptureFrame held;
  void Arrived(Direct3D11CaptureFramePool p, object o) {
    lock (gate) {
      if (closed) return; var f = p.TryGetNextFrame(); if (f == null) return;
      if (held != null) { held.Dispose(); held = null; } if (gap > 0) { long now = Clock.Now, early = due - now; if (early > gap / 2) { held = f; late.Change(early / 1000000 + 1, Timeout.Infinite); return; } } Give(f);
    }
  }
  void Give(Direct3D11CaptureFrame f) {
      if (gap > 0) { long now = Clock.Now; due = now - due > gap ? now + gap : due + gap; }
      try {
        var s = f.ContentSize; if (s.Width > 0 && s.Height > 0) {
          var iid = new Guid(Gpu.Tex2D); var t = ((IDxgiAccess)f.Surface).GetInterface(ref iid);
          try { frame(t, size.Width, size.Height, Math.Min(s.Width, size.Width), Math.Min(s.Height, size.Height)); } finally { Marshal.Release(t); }
          if (s.Width != size.Width || s.Height != size.Height) { size = s; pool.Recreate(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size); }
        }
      } finally { f.Dispose(); }
  }
  public void Dispose() { lock (gate) { if (closed) return; closed = true; if (late != null) late.Dispose(); if (held != null) { held.Dispose(); held = null; } } session.Dispose(); pool.Dispose(); device.Dispose(); Marshal.ReleaseComObject(item); }
}
