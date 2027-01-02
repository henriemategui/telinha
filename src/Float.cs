// One screen in a small window above everything else. It never takes the keyboard from the game or program in use.
using System; using System.Collections.Generic; using System.Drawing; using System.Linq; using System.Runtime.InteropServices; using System.Windows.Forms;
sealed class Floating : Form {
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags); [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int what, ref int v, int n);
  static int S(float v) { return Soft.S(v); } static string T(string p, string e) { return Room.T(p, e); }
  public readonly Viewer Screen; readonly string who; public Action Return = delegate { }, Shut = delegate { }, Mute = delegate { }; public Action<int> Louder = delegate { };
  readonly Soft glass = new Soft(Kind.Glass, "", true) { Visible = false }; public readonly Soft Silence = Button(Icons.Sound), Open = Button(Icons.Dock), Exit = Button(Icons.Close); readonly SoftTip tips = new SoftTip { ShowAlways = true }; readonly Timer watch = new Timer { Interval = 120 };
  long until; Point last, from; Rectangle was; int grip = -1;   // grip: 0 moves, 1 left, 2 right, 4 top, 8 bottom
  static Soft Button(string icon) { return new Soft(Kind.GlassButton, "", true) { Visible = false, Calm = true, TabStop = false, Icon = icon }; }
  public Floating(Viewer v, string name, Rectangle at) {
    Screen = v; who = name; Text = (v.Cam ? T("Câmera de ", "Camera of ") : T("Tela de ", "Screen of ")) + name; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Bounds = at;
    v.Still = true; v.Dock = DockStyle.Fill; v.Visible = true; foreach (var c in new Control[] { Silence, Open, Exit, glass, v }) Controls.Add(c);
    Open.AccessibleName = T("Voltar para a sala", "Back to the room"); Exit.AccessibleName = T("Fechar janela flutuante", "Close floating window"); tips.SetToolTip(Open, Open.AccessibleName); tips.SetToolTip(Exit, Exit.AccessibleName);
    Open.Click += delegate { Return(); }; Exit.Click += delegate { Shut(); }; Silence.Click += delegate { Mute(); }; watch.Tick += delegate { Watch(); }; last = MousePosition; watch.Start(); Shape();
  }
  protected override bool ShowWithoutActivation { get { return true; } }
  protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 8; return p; } }   // no activation, no taskbar button, topmost
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int two = 2; DwmSetWindowAttribute(Handle, 33, ref two, 4); }
  protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } base.WndProc(ref m); }   // clicks do not activate it
  public void Raise() { if (IsHandleCreated) SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
  double Ratio { get { return Screen.PictureWidth > 0 && Screen.PictureHeight > 0 ? Math.Max(0.4, Math.Min(4, Screen.PictureWidth / (double)Screen.PictureHeight)) : 16 / 9.0; } }
  // Keeps the shape of the picture and stays inside some screen.
  public void Shape() { var s = System.Windows.Forms.Screen.FromRectangle(Bounds).WorkingArea; var z = Fit(Width, s); int x = Left + Width > s.Left + s.Width / 2 + Width / 2 ? Right - z.Width : Left, y = Bottom - z.Height; Bounds = new Rectangle(Math.Max(s.Left, Math.Min(x, s.Right - z.Width)), Math.Max(s.Top, Math.Min(y, s.Bottom - z.Height)), z.Width, z.Height); }
  Size Fit(double w, Rectangle s) { double r = Ratio; w = Math.Max(Math.Max(S(220), S(110) * r), Math.Min(w, Math.Min(s.Width, s.Height * r))); return new Size((int)Math.Round(w), (int)Math.Round(w / r)); }
  protected override void OnResize(EventArgs e) { base.OnResize(e); int m = S(8), h = S(40), w = ClientSize.Width - 2 * m, y = ClientSize.Height - m - h, b = S(36); if (glass == null || Screen == null || w < 1) return; var l = Buttons; glass.Align = w - l.Length * b - S(16); glass.SetBounds(m, y, w, h); int x = m + w - S(4) - l.Length * b; foreach (var c in l) { c.SetBounds(x, y + S(2), b, b); x += b; } }
  Soft[] Buttons { get { return Screen.Silent ? new[] { Open, Exit } : new[] { Silence, Open, Exit }; } }   // a camera has no sound
  public void ShowSound(int level) { bool off = level <= 0; Silence.Icon = Icons.Volume(level); var t = off ? T("Ligar o som", "Unmute") : T("Silenciar", "Mute"); if (Silence.AccessibleName != t) { Silence.AccessibleName = t; tips.SetToolTip(Silence, t); } }
  public void Bar(string text) { glass.Text = text ?? who; glass.Redo(); until = Clock.Now + 2000000000; foreach (var c in new[] { glass }.Concat(Buttons)) { c.BringToFront(); c.Show(true); } }
  void Watch() { var p = MousePosition; bool moved = p != last; last = p; bool inside = Bounds.Contains(p); if (moved && inside) Bar(null); else if (glass.Showing && MouseButtons == MouseButtons.None && (!inside || Clock.Now > until)) foreach (var c in new[] { glass, Silence, Open, Exit }) c.Show(false); }
  int Zone(Point p) { int c = S(18), e = S(6), w = ClientSize.Width, h = ClientSize.Height; bool l = p.X < c, r = p.X >= w - c, t = p.Y < c, b = p.Y >= h - c; if ((l || r) && (t || b)) return (l ? 1 : 2) | (t ? 4 : 8); return p.X < e ? 1 : p.X >= w - e ? 2 : p.Y < e ? 4 : p.Y >= h - e ? 8 : 0; }
  protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { grip = Zone(e.Location); from = MousePosition; was = Bounds; } }
  protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); grip = -1; } protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) grip = -1; }
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e); if (grip < 0) { int z = Zone(e.Location); Cursor = z == 0 ? Cursors.SizeAll : z < 3 ? Cursors.SizeWE : z == 4 || z == 8 ? Cursors.SizeNS : z == 5 || z == 10 ? Cursors.SizeNWSE : Cursors.SizeNESW; return; }
    Drag(MousePosition.X - from.X, MousePosition.Y - from.Y);
  }
  void Drag(int dx, int dy) { if (grip == 0) { Location = new Point(was.X + dx, was.Y + dy); return; } double w = (grip & 3) != 0 ? was.Width + ((grip & 1) != 0 ? -dx : dx) : was.Width + ((grip & 4) != 0 ? -dy : dy) * Ratio; var z = Fit(w, System.Windows.Forms.Screen.FromRectangle(was).WorkingArea); Bounds = new Rectangle((grip & 1) != 0 ? was.Right - z.Width : was.X, (grip & 4) != 0 ? was.Bottom - z.Height : was.Y, z.Width, z.Height); }
#if TEST
  public void Pin() { watch.Stop(); }
  public void Pull(int g, int dx, int dy) { grip = g; was = Bounds; Drag(dx, dy); grip = -1; }
#endif
  protected override void OnDoubleClick(EventArgs e) { base.OnDoubleClick(e); Return(); } protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Louder(Math.Sign(e.Delta) * 5); }
  protected override void Dispose(bool all) { if (all) { watch.Dispose(); tips.Dispose(); } base.Dispose(all); }
}

sealed unsafe partial class App {
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int how); Floating floater; Rectangle floatAt; string floatWho; bool floatCam; long floatGone; readonly Soft pop = new Soft(Kind.GlassButton, "", true) { Visible = false, Icon = Icons.Pop, AccessibleName = T("Janela flutuante", "Floating window") };
  bool Floats(Viewer v) { return floater != null && floater.Screen == v; } List<Viewer> Here { get { return viewers.Where(v => !Floats(v)).ToList(); } }
  void Float(Viewer v) {
    if (v == null || v.Mine || !viewers.Contains(v) || Floats(v)) return; Unfloat(false); if (full != null) FullScreen(null); if (big == v) big = null; if (hud == v) Hud(null); if (v.Focused) more.Focus(); Off(corners[v]);
    var at = floatAt; if (at.Width == 0 || !Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(at))) { var s = Screen.FromControl(this).WorkingArea; int w = S(420), h = w * 9 / 16; at = new Rectangle(s.Right - w - S(20), s.Bottom - h - S(20), w, h); }
    var f = floater = new Floating(v, NameOf(v.Peer), at); v.Idle = false; f.Return = delegate { Later(delegate { if (floater == f) Unfloat(true); }); }; f.Shut = delegate { Later(delegate { if (floater == f) Unfloat(false); }); }; f.Mute = delegate { Mute(v); f.Bar(null); }; f.Louder = d => { if (v.Silent) return; Louder(v, d); f.Bar("Volume " + Level(v.Peer) + "%"); }; f.Show(); Shield(); ShowSound(); ShowRoom(); Redecorate();
  }
  // Back to its place in the room.
  void Unfloat(bool open) {
    var f = floater; if (f == null) return; var v = f.Screen; floatAt = f.Bounds; floater = null; floatWho = null; v.Visible = false; v.Dock = DockStyle.None; v.Still = false; Controls.Add(v); v.SendToBack(); f.Dispose(); ShowRoom(); Redecorate();
    if (open) { if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9); Back(); }
  }
  // While I share a whole monitor, these windows stay out of the picture, and so out of my own screenshots. The person can turn that off.
  bool Whole { get { return share != null && current != null && current.Monitor; } }
  void Shield() { int how = Whole && prefs.Shield ? 0x11 : 0; if (IsHandleCreated) SetWindowDisplayAffinity(Handle, how); if (floater != null) SetWindowDisplayAffinity(floater.Handle, how); if (settings != null) SetWindowDisplayAffinity(settings.Handle, how); }
}
