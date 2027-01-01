// Sharing only the sound: in place of the screen goes one still picture, so nothing on this PC is shown.
// Every version understands it, because to the others it is a small screen that never changes.
using System; using System.Drawing; using System.Drawing.Imaging; using System.Threading;
sealed class Card : ISource {
  public const int W = 640, H = 360, Rate = 5; readonly Action<IntPtr, int, int, int, int> frame; readonly Gpu g; IntPtr texture; volatile bool stop; Thread loop; readonly AutoResetEvent wake = new AutoResetEvent(false);
  public int Width { get { return W; } } public int Height { get { return H; } } public string Problem { get; private set; } public event Action Ended;
  public Card(Gpu g, Bitmap b, Action<IntPtr, int, int, int, int> frame) {
    this.g = g; this.frame = frame; Problem = ""; texture = g.Texture(W, H, 87, 0x28); var l = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); try { C.Call(g.Context, 48, texture, IntPtr.Zero, IntPtr.Zero, l.Scan0, C.N(l.Stride), IntPtr.Zero); } finally { b.UnlockBits(l); }
  }
  public void Start(int fps) { loop = new Thread(Run) { IsBackground = true, Name = "sound only" }; loop.Start(); }
  void Run() {
    try { while (!stop) { frame(texture, W, H, W, H); wake.WaitOne(1000 / Rate); } } catch (Exception e) { Problem = e.Message; if (Room.Log != null) Room.Log(e); } finally { C.Free(ref texture); }   // the graphics card may go away
    var x = Ended; if (!stop && x != null) x();
  }
  public void Dispose() { if (stop) return; stop = true; wake.Set(); if (loop == null) C.Free(ref texture); else if (Thread.CurrentThread != loop) loop.Join(1000); }
}
