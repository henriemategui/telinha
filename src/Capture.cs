using System; using System.Runtime.InteropServices; using System.Runtime.InteropServices.WindowsRuntime; using Windows.Graphics.Capture; using Windows.Graphics.DirectX; using Windows.Graphics.DirectX.Direct3D11;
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
    try { session.IsBorderRequired = false; } catch (Exception e) { Note += "border " + e.Message; }
    pool.FrameArrived += Arrived; item.Closed += delegate { var e = Ended; if (e != null) e(); };
  }
  public void Start(int fps) { try { session.MinUpdateInterval = TimeSpan.FromMilliseconds(Math.Max(1, 1000.0 / fps - 3)); } catch (Exception e) { Note += "interval " + e.Message; } session.StartCapture(); }
  void Arrived(Direct3D11CaptureFramePool p, object o) {
    lock (gate) {
      if (closed) return; var f = p.TryGetNextFrame(); if (f == null) return;
      try {
        var s = f.ContentSize; if (s.Width > 0 && s.Height > 0) {
          var iid = new Guid(Gpu.Tex2D); var t = ((IDxgiAccess)f.Surface).GetInterface(ref iid);
          try { frame(t, size.Width, size.Height, Math.Min(s.Width, size.Width), Math.Min(s.Height, size.Height)); } finally { Marshal.Release(t); }
          if (s.Width != size.Width || s.Height != size.Height) { size = s; p.Recreate(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size); }
        }
      } finally { f.Dispose(); }
    }
  }
  public void Dispose() { lock (gate) { if (closed) return; closed = true; } session.Dispose(); pool.Dispose(); device.Dispose(); Marshal.ReleaseComObject(item); }
}
