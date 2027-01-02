using System; using System.Runtime.InteropServices; using System.Drawing;
// One graphics device. Frames stay on the graphics card from capture to screen.
sealed unsafe class Gpu : IDisposable {
  [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int kind, IntPtr sw, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
  [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
  public IntPtr Device, Context, Video, VideoContext; public const string Tex2D = "6f15aaf2-d208-4e89-9ab4-489535d34f9c";
  public Gpu() {
    int level; C.Ok(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x820, IntPtr.Zero, 0, 7, out Device, out level, out Context), "D3D11CreateDevice");
    var m = C.Query(Device, "9b7e4e00-342c-4106-a19f-4f2704f689f0"); C.Call(m, 5, C.N(1)); Marshal.Release(m);
    Video = C.Query(Device, "10ec4d5b-975a-4689-b9e4-d0aac30fe333"); VideoContext = C.Query(Context, "61f21c45-3c0e-4a74-9cea-67100d9ad5e4");
  }
  public IntPtr Texture(int w, int h, uint format, uint bind) {
    var d = stackalloc uint[11]; d[0] = (uint)w; d[1] = (uint)h; d[2] = 1; d[3] = 1; d[4] = format; d[5] = 1; d[6] = 0; d[7] = 0; d[8] = bind; d[9] = 0; d[10] = 0;
    IntPtr t; C.Ok(C.Call(Device, 5, (IntPtr)d, IntPtr.Zero, (IntPtr)(&t)), "CreateTexture2D"); return t;
  }
  public IntPtr Picture(int w, int h, IntPtr bgra) { var d = stackalloc uint[11]; d[0] = (uint)w; d[1] = (uint)h; d[2] = 1; d[3] = 1; d[4] = 87; d[5] = 1; d[6] = 0; d[7] = 0; d[8] = 0x28; d[9] = 0; d[10] = 0; var s = stackalloc long[2]; s[0] = (long)bgra; s[1] = w * 4; IntPtr t; C.Ok(C.Call(Device, 5, (IntPtr)d, (IntPtr)s, (IntPtr)(&t)), "CreateTexture2D"); return t; }
  // A copy the processor can read.
  public IntPtr Readable(int w, int h, uint format) { var d = stackalloc uint[11]; d[0] = (uint)w; d[1] = (uint)h; d[2] = 1; d[3] = 1; d[4] = format; d[5] = 1; d[6] = 0; d[7] = 3; d[8] = 0; d[9] = 0x20000; d[10] = 0; IntPtr t; C.Ok(C.Call(Device, 5, (IntPtr)d, IntPtr.Zero, (IntPtr)(&t)), "CreateTexture2D"); return t; }
  public IntPtr SwapChain(IntPtr window, int w, int h) {
    var iid = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"); IntPtr f, s; C.Ok(CreateDXGIFactory1(ref iid, out f), "CreateDXGIFactory1");
    var d = stackalloc uint[12]; d[0] = (uint)w; d[1] = (uint)h; d[2] = 87; d[3] = 0; d[4] = 1; d[5] = 0; d[6] = 0x20; d[7] = 2; d[8] = 0; d[9] = 4; d[10] = 0; d[11] = 0;
    C.Ok(C.Call(f, 15, Device, window, (IntPtr)d, IntPtr.Zero, IntPtr.Zero, (IntPtr)(&s)), "CreateSwapChainForHwnd"); C.Call(f, 8, window, C.N(3)); Marshal.Release(f); return s;
  }
  public void Dispose() { if (Context != IntPtr.Zero) { C.Call(Context, 110); C.Call(Context, 111); } C.Free(ref VideoContext); C.Free(ref Video); C.Free(ref Context); C.Free(ref Device); }
}
// Resizes and converts colors on the graphics card's video unit.
sealed unsafe class Converter : IDisposable {
  readonly Gpu g; readonly int inW, inH; public readonly int OutW, OutH; IntPtr list, proc; readonly bool toYuv;
  public Converter(Gpu g, int inW, int inH, int outW, int outH, bool toYuv, bool fromRgb = false) {
    this.g = g; this.inW = inW; this.inH = inH; OutW = outW; OutH = outH; this.toYuv = toYuv;
    var d = stackalloc uint[10]; d[0] = 0; d[1] = 60; d[2] = 1; d[3] = (uint)inW; d[4] = (uint)inH; d[5] = 60; d[6] = 1; d[7] = (uint)outW; d[8] = (uint)outH; d[9] = 1;
    IntPtr l, p; C.Ok(C.Call(g.Video, 10, (IntPtr)d, (IntPtr)(&l)), "VideoProcessorEnumerator"); list = l; C.Ok(C.Call(g.Video, 4, list, IntPtr.Zero, (IntPtr)(&p)), "VideoProcessor"); proc = p;
    uint yuv = 0x14, rgb = 0; var c = g.VideoContext;
    C.Call(c, 15, proc, (IntPtr)(toYuv ? &yuv : &rgb)); C.Call(c, 27, proc, IntPtr.Zero, IntPtr.Zero); C.Call(c, 28, proc, IntPtr.Zero, (IntPtr)(toYuv || fromRgb ? &rgb : &yuv)); C.Call(c, 37, proc, IntPtr.Zero, IntPtr.Zero);
  }
  public bool Fits(int w, int h, int ow, int oh) { return w == inW && h == inH && ow == OutW && oh == OutH; }
  // srcW x srcH is the part of the source that holds the picture.
  public void Run(IntPtr from, int slice, int srcW, int srcH, IntPtr to) {
    var i = stackalloc uint[4]; i[0] = 0; i[1] = 1; i[2] = 0; i[3] = (uint)slice; var o = stackalloc uint[4]; o[0] = 1; o[1] = 0; o[2] = 0; o[3] = 0;
    IntPtr iv, ov; C.Ok(C.Call(g.Video, 8, from, list, (IntPtr)i, (IntPtr)(&iv)), "InputView"); 
    int hr = C.Call(g.Video, 9, to, list, (IntPtr)o, (IntPtr)(&ov)); if (hr < 0) { Marshal.Release(iv); C.Ok(hr, "OutputView"); }
    double k = Math.Min((double)OutW / srcW, (double)OutH / srcH); int w = Math.Min(OutW, (int)Math.Round(srcW * k)) & ~1, h = Math.Min(OutH, (int)Math.Round(srcH * k)) & ~1; if (!toYuv) { if (OutW - w < 4) w = OutW; if (OutH - h < 4) h = OutH; } int x = (OutW - w) / 2 & ~1, y = (OutH - h) / 2 & ~1;
    var s = stackalloc int[4]; s[0] = 0; s[1] = 0; s[2] = srcW; s[3] = srcH; var t = stackalloc int[4]; t[0] = x; t[1] = y; t[2] = x + w; t[3] = y + h;
    C.Call(g.VideoContext, 30, proc, IntPtr.Zero, C.N(1), (IntPtr)s); C.Call(g.VideoContext, 31, proc, IntPtr.Zero, C.N(1), (IntPtr)t);
    var b = stackalloc byte[72]; for (int n = 0; n < 72; n++) b[n] = 0; *(int*)b = 1; *(IntPtr*)(b + 32) = iv;
    hr = C.Call(g.VideoContext, 53, proc, ov, IntPtr.Zero, C.N(1), (IntPtr)b); Marshal.Release(iv); Marshal.Release(ov); C.Ok(hr, "VideoProcessorBlt");
  }
  public void Dispose() { C.Free(ref proc); C.Free(ref list); }
}
