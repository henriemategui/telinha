// How the app looks: colors, drawing (Direct2D and DirectWrite, both part of Windows) and its own controls.
// Each control is a real Windows control, so the keyboard and screen readers work as usual.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Globalization; using System.IO; using System.IO.Compression; using System.Linq; using System.Runtime.InteropServices; using System.Windows.Forms; using Microsoft.Win32;

enum Charm { None, Petals, Sparkles, Leaves, Clouds, Hearts, Stars, Neon, Own }
// The numbers of the drawings go in theme files: add new ones before Own only together with a new kind of file.
// One theme: the hue and strength of its grays, and the button color with its text, for light and for dark.
sealed class Skin {
  readonly string name; public string Name { get { return Room.Again(name); } } public readonly Charm Charm; public readonly float Hue, Sat; public readonly int A, OnA, DarkA, OnDarkA; Skin(string n, Charm c, float h, float s, int a, int on, int da, int don) { name = n; Charm = c; Hue = h; Sat = s; A = a; OnA = on; DarkA = da; OnDarkA = don; }
  // Themes that came in a file: they have their own place, drawing and, sometimes, a second color.
  public int Slot = -1, Extra = -1, Sway = 2; public float[] Outline; public static readonly List<Skin> Mine = new List<Skin>(); public const int First = 100, Most = 60;
  public static Skin Of(int slot) { return slot >= 0 && slot < All.Length ? All[slot] : Mine.FirstOrDefault(s => s.Slot == slot); }
  public const float Strong = 0.6f; public Skin With(string n, float h, float s, int a, int on, int da, int don) { var k = Made(n, Charm, h, s, a, on, da, don); k.Extra = Extra; k.Sway = Sway; k.Outline = Outline; return k; }
  // Colors from a file always end up readable: words on the button go black or white when the chosen color is too close.
  public static Skin Made(string n, Charm c, float h, float s, int a, int on, int da, int don) { return new Skin(n, c, h, s, a, Legible(on, a), da, Legible(don, da)); }
  static int Legible(int ink, int under) { return Ratio(ink, under) >= 4.5 ? ink : Ratio(0xffffff, under) >= Ratio(0, under) ? 0xffffff : 0; } static double Ratio(int a, int b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); } static double Light(int c) { Func<int, double> f = v => { double k = (v & 255) / 255.0; return k <= 0.03928 ? k / 12.92 : Math.Pow((k + 0.055) / 1.055, 2.4); }; return 0.2126 * f(c >> 16) + 0.7152 * f(c >> 8) + 0.0722 * f(c); }
  // The order is saved in the preferences: add new ones at the end.
  public static readonly Skin[] All = {
    new Skin(Room.T("Mel", "Honey"), Charm.None, 30, 0.3f, 0xf2bd66, 0x3a2508, 0xf2bd66, 0x3a2508), new Skin("Sakura", Charm.Petals, 345, 0.5f, 0xf29ab5, 0x45101f, 0xf29ab5, 0x45101f), new Skin(Room.T("Lavanda", "Lavender"), Charm.Sparkles, 265, 0.42f, 0xb9a2f0, 0x21104a, 0xb9a2f0, 0x21104a), new Skin(Room.T("Menta", "Mint"), Charm.Leaves, 155, 0.28f, 0x86d3b0, 0x0b3324, 0x86d3b0, 0x0b3324), new Skin(Room.T("Céu", "Sky"), Charm.Clouds, 210, 0.42f, 0x8fc4f2, 0x0a2c4a, 0x8fc4f2, 0x0a2c4a),
    new Skin(Room.T("Pêssego", "Peach"), Charm.None, 18, 0.5f, 0xf7a986, 0x451a08, 0xf7a986, 0x451a08), new Skin(Room.T("Morango", "Strawberry"), Charm.Hearts, 355, 0.5f, 0xcf3653, 0xffffff, 0xff8fa0, 0x470a17), new Skin(Room.T("Neon", "Neon"), Charm.Neon, 275, 0.55f, 0xc0158a, 0xffffff, 0xff6ac8, 0x3a0628), new Skin(Room.T("Meia-noite", "Midnight"), Charm.Stars, 228, 0.45f, 0x4a63c9, 0xffffff, 0x9db2ff, 0x101c4d), new Skin(Room.T("Grafite", "Graphite"), Charm.None, 0, 0, 0x2b2b2b, 0xffffff, 0xe8e8e8, 0x1a1a1a) };
}
static class Look {
  public static Color Page, Sheet, Soft, Press, Ink, Mute, Accent, AccentHot, OnAccent, Tint, OnTint, Alert; public static bool Dark, Contrast; public static int Theme, Chosen; public static bool Charms = true; public static Skin Skin { get { return Skin.Of(Chosen) ?? Skin.All[0]; } }   // 0 follows Windows, 1 light, 2 dark
  public static Color Plain(int c) { return H(c); } public static Color Red { get { return Contrast ? Ink : H(Dark ? 0xff8078 : 0xc42b1c); } } public static Color OnRed { get { return Contrast ? Page : H(Dark ? 0x3a0806 : 0xffffff); } } static Color H(int c) { return Color.FromArgb(255, c >> 16 & 255, c >> 8 & 255, c & 255); }
  public static Color Hsl(float h, float s, float l) { float a = s * Math.Min(l, 1 - l); Func<int, int> f = n => { float k = (n + h / 30) % 12; return (int)Math.Round(255 * (l - a * Math.Max(-1, Math.Min(1, Math.Min(k - 3, 9 - k))))); }; return Color.FromArgb(255, f(0), f(8), f(4)); }
  public static void Load() {
    Contrast = SystemInformation.HighContrast; Dark = Theme == 2; if (Theme == 0) try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) Dark = k != null && 0.Equals(k.GetValue("AppsUseLightTheme")); } catch (System.Security.SecurityException) { }
    if (Contrast) { Page = Sheet = Soft = SystemColors.Window; Press = Accent = AccentHot = Tint = SystemColors.Highlight; Ink = Mute = Alert = SystemColors.WindowText; OnAccent = OnTint = SystemColors.HighlightText; Dark = Page.GetBrightness() < 0.5; return; }
    if (Dark) { Page = H(0x1e1a18); Sheet = H(0x2a2522); Soft = H(0x38312d); Press = H(0x463d38); Ink = H(0xf3ece6); Mute = H(0xb3a69d); Accent = H(0xf2bd66); AccentHot = H(0xf8cd85); OnAccent = H(0x3a2508); Tint = H(0x473720); OnTint = H(0xf7d698); Alert = H(0xf3a48f); }
    else { Page = H(0xfaf6f2); Sheet = H(0xffffff); Soft = H(0xf0e9e3); Press = H(0xe4dad2); Ink = H(0x2e2723); Mute = H(0x6f635c); Accent = H(0xf2bd66); AccentHot = H(0xecae49); OnAccent = H(0x3a2508); Tint = H(0xfcecd0); OnTint = H(0x6b4410); Alert = H(0x9c3a1e); }
    if (Chosen == 0) return; var k2 = Skin; float h = k2.Hue, s = k2.Sat; Accent = H(Dark ? k2.DarkA : k2.A); OnAccent = H(Dark ? k2.OnDarkA : k2.OnA); AccentHot = OnAccent.GetBrightness() < 0.5 ? Mix(Accent, Color.White, 0.22f) : Mix(Accent, Color.Black, 0.14f); float ah = Accent.GetHue(), sat = Accent.GetSaturation();
    if (Dark) { Page = Hsl(h, s * 0.5f, 0.1f); Sheet = Hsl(h, s * 0.45f, 0.15f); Soft = Hsl(h, s * 0.4f, 0.21f); Press = Hsl(h, s * 0.38f, 0.27f); Ink = Hsl(h, s * 0.6f, 0.94f); Mute = Hsl(h, s * 0.35f, 0.71f); Tint = Hsl(ah, sat * 0.45f, 0.23f); OnTint = Hsl(ah, sat, 0.87f); }
    else { Page = Hsl(h, s, 0.973f); Sheet = Color.White; Soft = Hsl(h, s * 0.8f, 0.93f); Press = Hsl(h, s * 0.7f, 0.875f); Ink = Hsl(h, s * 0.5f, 0.16f); Mute = Hsl(h, s * 0.35f, 0.36f); Tint = Hsl(ah, sat * 0.9f, 0.91f); OnTint = Hsl(ah, sat * 0.7f, 0.25f); }
  }
  public static Color Mix(Color a, Color b, float k) { return Color.FromArgb((int)(a.A + (b.A - a.A) * k), (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k)); }
}
static class Icons { public const string Copy = "\uE8C8", Sound = "\uE767", Silent = "\uE74F", Full = "\uE740", Small = "\uE73F", Invite = "\uE8FA", Share = "\uE7F4", Stop = "\uE71A", Close = "\uE8BB", Min = "\uE921", Max = "\uE922", Restore = "\uE923", Down = "\uE70D", Check = "\uE73E", More = "\uE712", Edit = "\uE70F", World = "\uE774", Pop = "\uE8A7", Dock = "\uE944", Camera = "\uE714";   /* all of these also exist on Windows 10 */
  public static string Volume(int level) { return level <= 0 ? Silent : level <= 33 ? "\uE993" : level <= 66 ? "\uE994" : "\uE995"; } }

// A picture each person may put behind a theme. It is redrawn into our own file when chosen, stays on this PC and is never sent to anyone.
static class Art {
  static string folder; static Bitmap source; static int wide, high; public static int[] Pixels; public static int W, H, Turn; public static RectangleF At; public static bool Cut;   // Cut: the background is transparent, so the figure stands in the corner
  public static bool On { get { return source != null && !Look.Contrast; } } static string FileOf(int skin) { return Path.Combine(folder, skin + ".png"); }
  public static void Start(string home) { folder = Path.Combine(home, "art"); Skin.Mine.Clear(); if (Directory.Exists(folder)) for (int i = Skin.First; i < Skin.First + Skin.Most; i++) if (File.Exists(SkinOf(i))) { var t = Open(SkinOf(i)); if (t != null && t.Skin != null) { t.Skin.Slot = i; Skin.Mine.Add(t.Skin); } } if (Skin.Of(Look.Chosen) == null) Look.Chosen = 0; Load(); } static string SkinOf(int skin) { return Path.Combine(folder, skin + ".skin"); }
  public static void Load() {
    if (source != null) source.Dispose(); source = null; Pixels = null; Turn++; wide = high = 0; if (folder == null || !File.Exists(FileOf(Look.Chosen))) return;
    try { source = Read(FileOf(Look.Chosen)); Cut = Clear(source); Recall(); } catch (Exception e) { if (!Bad(e)) throw; source = null; }
  }
  static bool Bad(Exception e) { return e is ArgumentException || e is IOException || e is UnauthorizedAccessException || e is OutOfMemoryException || e is ExternalException; }
  // Never larger than it needs to be, always the same kind of pixels.
  static Bitmap Read(string path) {
    if (new FileInfo(path).Length > 40000000) throw new ArgumentException(); using (var m = new MemoryStream(File.ReadAllBytes(path))) using (var i = Image.FromStream(m, false, false)) {
      if ((long)i.Width * i.Height > 80000000) throw new ArgumentException(); if (i.PropertyIdList.Contains(0x112)) { int o = i.GetPropertyItem(0x112).Value[0]; if (o == 3) i.RotateFlip(RotateFlipType.Rotate180FlipNone); else if (o == 6) i.RotateFlip(RotateFlipType.Rotate90FlipNone); else if (o == 8) i.RotateFlip(RotateFlipType.Rotate270FlipNone); }
      float k = Math.Min(1, 1920f / Math.Max(i.Width, i.Height)); return Scale(i, Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)));
    }
  }
  static Bitmap Scale(Image i, int w, int h) { var same = i as Bitmap; if (same != null && w == i.Width && h == i.Height) return Make(Copy(same), w, h); var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) using (var a = new ImageAttributes()) { a.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(i, new Rectangle(0, 0, w, h), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, a); } return b; }
  static int[] Copy(Bitmap b) { var p = new int[b.Width * b.Height]; var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); try { for (int y = 0; y < b.Height; y++) Marshal.Copy(d.Scan0 + y * d.Stride, p, y * b.Width, b.Width); } finally { b.UnlockBits(d); } return p; }
  static bool Clear(Bitmap b) { var p = Copy(b); int n = 0; foreach (int v in p) if ((uint)v >> 24 < 128) n++; return n > p.Length / 20; }
  public static bool Put(string path) { try { using (var b = Read(path)) { Directory.CreateDirectory(folder); b.Save(FileOf(Look.Chosen), ImageFormat.Png); File.Delete(SetOf(Look.Chosen)); } Load(); return source != null; } catch (Exception e) { if (!Bad(e)) throw; return false; } }
  public static void Drop() { try { File.Delete(FileOf(Look.Chosen)); File.Delete(SetOf(Look.Chosen)); } catch (IOException) { } catch (UnauthorizedAccessException) { } Load(); }
  public static void Erase() { Skin.Mine.Clear(); try { if (Directory.Exists(folder)) foreach (var f in new[] { "*.png", "*.dat", "*.skin" }.SelectMany(p => Directory.GetFiles(folder, p))) File.Delete(f); Directory.Delete(folder); } catch (IOException) { } catch (UnauthorizedAccessException) { } Load(); }
  // A theme in one file, to send to a friend: its name, colors, drawing, settings and the picture as plain points, squeezed.
  // It comes from someone else, so nothing in it reaches the picture readers of Windows: only numbers, each checked against a limit.
  public sealed class Gift { public Skin Skin; public bool Newer; public int[] Set; public int W, H; public int[] Points; }
  static readonly byte[] sign = System.Text.Encoding.ASCII.GetBytes("TelinhaTheme2");
  static void Write(Stream m, string name, Skin s, int[] set, int w, int h) {
    Action<int> b = v => m.WriteByte((byte)v); Action<int> color = c => { b(c >> 16); b(c >> 8); b(c); }; var n = System.Text.Encoding.UTF8.GetBytes(name); m.Write(sign, 0, sign.Length); b(n.Length); m.Write(n, 0, n.Length); b((int)s.Hue >> 8); b((int)s.Hue); b((int)Math.Round(s.Sat * 100)); color(s.A); color(s.OnA); color(s.DarkA); color(s.OnDarkA); b(s.Extra >= 0 ? 1 : 0); color(Math.Max(0, s.Extra));
    int k = s.Outline == null ? 0 : s.Outline.Length / 2; b((int)s.Charm); b(s.Sway); b(k >> 8); b(k); for (int i = 0; i < 2 * k; i++) b((int)Math.Round(s.Outline[i] * 100)); foreach (int v in set) b(v); b(w >> 8); b(w); b(h >> 8); b(h);
  }
  public static bool Export(string path) {
    try { using (var m = new MemoryStream()) { int w = source == null ? 0 : source.Width, h = source == null ? 0 : source.Height; var name = Room.Clean(Path.GetFileNameWithoutExtension(path)); Write(m, name, Look.Skin, Set, w, h);
      if (w > 0) { var p = Copy(source); var line = new byte[w * 4]; using (var z = new DeflateStream(m, CompressionLevel.Optimal, true)) for (int y = 0; y < h; y++) { for (int x = 0; x < w; x++) for (int c = 0; c < 4; c++) line[x * 4 + c] = (byte)((p[y * w + x] >> c * 8 & 255) - Guess(p, w, x, y, c)); z.Write(line, 0, line.Length); } } File.WriteAllBytes(path, m.ToArray()); return true; } } catch (Exception e) { if (!Bad(e)) throw; return false; }
  }
  // Points look like their neighbors, so only the difference is kept.
  static int Guess(int[] p, int w, int x, int y, int c) { int i = y * w + x, s = c * 8, l = x > 0 ? p[i - 1] >> s & 255 : 0, u = y > 0 ? p[i - w] >> s & 255 : 0, o = x > 0 && y > 0 ? p[i - w - 1] >> s & 255 : 0, g = l + u - o, a = Math.Abs(g - l), b = Math.Abs(g - u), d = Math.Abs(g - o); return a <= b && a <= d ? l : b <= d ? u : o; }
  // Nothing when it is not a theme of ours or any number is out of place.
  public static Gift Open(string path) {
    try { if (new FileInfo(path).Length > 40000000) return null; var f = File.ReadAllBytes(path); int at = sign.Length; if (f.Length < at + 40 || !f.Take(at - 1).SequenceEqual(sign.Take(at - 1))) return null; if (f[at - 1] != sign[at - 1]) return f[at - 1] > sign[at - 1] && f[at - 1] <= '9' ? new Gift { Newer = true } : null;
      Func<int> b = () => { if (at >= f.Length) throw new InvalidDataException(); return f[at++]; }; Func<int> two = () => b() << 8 | b(); Func<int> color = () => b() << 16 | b() << 8 | b(); Func<int, int> upTo = m => { int v = b(); if (v > m) throw new InvalidDataException(); return v; };
      int n = upTo(96); if (at + n > f.Length) return null; var name = Room.Clean(System.Text.Encoding.UTF8.GetString(f, at, n)); at += n; int hue = two(); if (hue > 360) return null; float sat = upTo(60) / 100f; int a1 = color(), a2 = color(), a3 = color(), a4 = color(); bool two2 = upTo(1) == 1; int extra = color(); var charm = (Charm)upTo((int)Charm.Own); int sway = upTo(2), k = two(); if (charm == Charm.Own ? k < 4 || k > 300 || k % 3 != 1 : k != 0) return null;
      var skin = Skin.Made(name, charm, hue, sat, a1, a2, a3, a4); skin.Sway = sway; if (two2) skin.Extra = extra; if (k > 0) { skin.Outline = new float[2 * k]; for (int i = 0; i < 2 * k; i++) skin.Outline[i] = Math.Max(-1.2f, Math.Min(1.2f, (sbyte)b() / 100f)); }
      var t = new Gift { Skin = skin, Set = new int[4] }; for (int i = 0; i < 4; i++) t.Set[i] = upTo(100); int w = t.W = two(), h = t.H = two(); if (w == 0 && h == 0) return f.Length == at ? t : null; if (w < 1 || h < 1 || w > 1920 || h > 1920) return null; var p = t.Points = new int[w * h]; var line = new byte[w * 4];
      using (var z = new DeflateStream(new MemoryStream(f, at, f.Length - at), CompressionMode.Decompress)) for (int y = 0; y < h; y++) { for (int l = 0; l < line.Length; ) { int got = z.Read(line, l, line.Length - l); if (got <= 0) return null; l += got; }
        for (int x = 0; x < w; x++) { int a = line[x * 4 + 3] + Guess(p, w, x, y, 3) & 255, v = a << 24; for (int c = 0; c < 3; c++) { int q = line[x * 4 + c] + Guess(p, w, x, y, c) & 255; if (q > a) return null; v |= q << c * 8; } p[y * w + x] = v; } } return t; } catch (InvalidDataException) { return null; } catch (IndexOutOfRangeException) { return null; /* how .NET itself refuses some damaged files */ } catch (Exception e) { if (!Bad(e)) throw; return null; }
  }
  // Joins the person's own themes, in the place of one with the same name. The picture becomes a file of our own. Returns its number, or -1.
  public static int Keep(Gift t) {
    var same = Skin.Mine.FirstOrDefault(s => s.Name == t.Skin.Name); int slot = same != null ? same.Slot : Enumerable.Range(Skin.First, Skin.Most).Where(i => Skin.Of(i) == null).DefaultIfEmpty(-1).First(); if (slot < 0) return -1;
    try { Directory.CreateDirectory(folder); if (t.Points == null) File.Delete(FileOf(slot)); else using (var b = Make(t.Points, t.W, t.H)) b.Save(FileOf(slot), ImageFormat.Png); File.WriteAllBytes(SetOf(slot), t.Set.Select(v => (byte)v).ToArray()); using (var m = new MemoryStream()) { Write(m, t.Skin.Name, t.Skin, t.Set, 0, 0); File.WriteAllBytes(SkinOf(slot), m.ToArray()); } Skin.Mine.Remove(same); t.Skin.Slot = slot; Skin.Mine.Add(t.Skin); return slot; } catch (Exception e) { if (!Bad(e)) throw; return -1; }
  }
  // The theme in use, with its picture, as a new one of the person's own. Returns its number, or -1.
  public static int Copy(string name) { var s = Look.Skin; string n = Room.Clean(name), full = n; for (int i = 2; Skin.Mine.Any(x => x.Name == n); i++) { var end = " " + i; n = Room.Clean(full.Length + end.Length > 24 ? full.Substring(0, 24 - end.Length) : full) + end; } return Keep(new Gift { Skin = s.With(n, s.Hue, s.Sat, s.A, s.OnA, s.DarkA, s.OnDarkA), Set = (int[])Set.Clone(), Points = source == null ? null : Copy(source), W = source == null ? 0 : source.Width, H = source == null ? 0 : source.Height }); }
  public static bool SaveSkin(Skin s) { try { using (var m = new MemoryStream()) { Write(m, s.Name, s, Set, 0, 0); File.WriteAllBytes(SkinOf(s.Slot), m.ToArray()); } return true; } catch (Exception e) { if (!Bad(e)) throw; return false; } }
  public static void Forget(Skin s) { Skin.Mine.Remove(s); foreach (var f in new[] { SkinOf(s.Slot), FileOf(s.Slot), SetOf(s.Slot) }) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
  static Bitmap Make(int[] p, int w, int h) { var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); try { for (int y = 0; y < h; y++) Marshal.Copy(p, y * w, d.Scan0 + y * d.Stride, w); } finally { b.UnlockBits(d); } return b; }
  // How each picture was left, from 0 to 100: across, down, size, blur.
  public static readonly int[] Set = new int[4]; static string SetOf(int skin) { return Path.Combine(folder, skin + ".dat"); } public static void Usual() { Set[0] = Cut ? 100 : 50; Set[1] = Cut ? 100 : 25; Set[2] = Cut ? 50 : 0; Set[3] = 0; Moved(); }
  static void Recall() { Usual(); try { if (!File.Exists(SetOf(Look.Chosen))) return; var b = File.ReadAllBytes(SetOf(Look.Chosen)); if (b.Length == 4) for (int i = 0; i < 4; i++) Set[i] = Math.Min((int)b[i], 100); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
  public static void Save() { if (source != null) try { File.WriteAllBytes(SetOf(Look.Chosen), Set.Select(v => (byte)v).ToArray()); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
  public static void Moved() { wide = high = 0; }
  // Where it goes in a window of this size. A figure starts in the right corner; any other picture always fills the window.
  static long made; public static void Fit(int w, int h, int bar) {
    if (source == null || w < 1 || h < 1 || w == wide && h == high) return; wide = w; high = h; float k = Cut ? Math.Min(h * 0.72f / source.Height, w * 0.34f / source.Width) * (0.4f + Set[2] * 0.012f) : Math.Max((float)w / source.Width, (float)h / source.Height) * (1 + Set[2] * 0.02f), iw = source.Width * k, ih = source.Height * k, x = Set[0] / 100f, y = Set[1] / 100f;
    At = Cut ? new RectangleF(bar / 2 + (w - bar / 2 * 2 - iw) * x, bar + (h - bar * 2.6f - ih) * y, iw, ih) : new RectangleF((w - iw) * x, (h - ih) * y, iw, ih);
    // Blurred pictures are made small: nobody sees the difference and it is much faster.
    float q = Math.Min(1, k), r = Set[3] * h * 0.0005f * q / k; if (r > 6) { q *= 6 / r; r = 6; } int box = Set[3] == 0 ? 0 : Math.Max(1, (int)Math.Round(r * 0.8f)), pad = Cut ? box * 3 : 0, bw = Math.Max(1, (int)(source.Width * q)), bh = Math.Max(1, (int)(source.Height * q)); float one = iw / bw * pad; var at = At; at.Inflate(one, ih / bh * pad); At = at;
    long key = (long)bw << 32 | (uint)(bh << 8) | (uint)box; if (Pixels != null && key == made) return; made = key; using (var b = Scale(source, bw, bh)) { var p = Copy(b); W = bw + 2 * pad; H = bh + 2 * pad; if (pad > 0) { var n = new int[W * H]; for (int l = 0; l < bh; l++) Array.Copy(p, l * bw, n, (l + pad) * W + pad, bw); p = n; } if (box > 0) for (int pass = 0; pass < 3; pass++) { p = Smear(p, W, H, box); p = Smear(p, H, W, box); } Pixels = p; } Turn++;
  }
  // Averages each pixel with its neighbors in the line and turns the picture on its side, so doing it twice covers both directions.
  static int[] Smear(int[] p, int w, int h, int r) {
    var o = new int[p.Length]; int n = 2 * r + 1, last = w - 1; for (int y = 0; y < h; y++) { int s = y * w, a = 0, d = 0, g = 0, b = 0; for (int i = -r; i <= r; i++) { int v = p[s + Math.Max(0, Math.Min(last, i))]; a += v >> 24 & 255; d += v >> 16 & 255; g += v >> 8 & 255; b += v & 255; }
      for (int x = 0; x < w; x++) { o[x * h + y] = a / n << 24 | d / n << 16 | g / n << 8 | b / n; int i = p[s + Math.Min(last, x + r + 1)], t = p[s + Math.Max(0, x - r)]; a += (i >> 24 & 255) - (t >> 24 & 255); d += (i >> 16 & 255) - (t >> 16 & 255); g += (i >> 8 & 255) - (t >> 8 & 255); b += (i & 255) - (t & 255); } } return o;
  }
}
static unsafe class Draw {
  delegate void Picture(IntPtr t, IntPtr bitmap, float* at, float seen, int smooth, IntPtr from); static IntPtr art; static int artTurn = -1;
  // The chosen picture, seen from a control at x, y in the window.
  public static void Behind(float x, float y) {
    if (!Art.On || Art.Pixels == null) return; if (art == IntPtr.Zero || artTurn != Art.Turn) { C.Free(ref art); var p = stackalloc int[4]; p[0] = 87; p[1] = 1; p[2] = p[3] = 0; IntPtr b; fixed (int* q = Art.Pixels) C.Ok(C.Call(target, 4, (IntPtr)((long)Art.H << 32 | (uint)Art.W), (IntPtr)q, C.N(Art.W * 4), (IntPtr)p, (IntPtr)(&b)), "Picture"); art = b; artTurn = Art.Turn; }
    var r = stackalloc float[4]; r[0] = Art.At.X - x; r[1] = Art.At.Y - y; r[2] = r[0] + Art.At.Width; r[3] = r[1] + Art.At.Height; Slot<Picture>(target, 26)(target, art, r, Art.Cut ? 1 : 0.75f, 1, IntPtr.Zero);
  }
  // Keeps words readable over the picture.
  public static void Veil(Control c) { if (!Art.On || !(c.Parent is Form)) return; Behind(c.Left, c.Top); Round(0, 0, c.Width, c.Height, Soft.S(13), Color.FromArgb(228, Look.Page)); }
  [DllImport("d2d1.dll")] static extern int D2D1CreateFactory(int type, ref Guid iid, IntPtr options, out IntPtr f); [DllImport("dwrite.dll")] static extern int DWriteCreateFactory(int type, ref Guid iid, out IntPtr f);
  delegate int MakeFormat(IntPtr t, [MarshalAs(UnmanagedType.LPWStr)] string family, IntPtr fonts, int weight, int style, int stretch, float size, [MarshalAs(UnmanagedType.LPWStr)] string locale, out IntPtr r);
  delegate int MakeLayout(IntPtr t, [MarshalAs(UnmanagedType.LPWStr)] string s, int n, IntPtr format, float w, float h, out IntPtr r); delegate void Outline(IntPtr t, float* rect, IntPtr brush, float width, IntPtr style);
  struct Props { public int Type, Format, Alpha; public float X, Y; public int Usage, Level; }
  static IntPtr factory, write, target, brush; static MakeFormat makeFormat; static MakeLayout makeLayout; static Outline outline; static string text, icons; static readonly Dictionary<long, IntPtr> formats = new Dictionary<long, IntPtr>();
  static T Slot<T>(IntPtr o, int n) where T : class { return (T)(object)Marshal.GetDelegateForFunctionPointer((*(IntPtr**)o)[n], typeof(T)); }
  static bool Has(IntPtr fonts, string name) { int i, yes = 0; fixed (char* p = name) C.Call(fonts, 5, (IntPtr)p, (IntPtr)(&i), (IntPtr)(&yes)); return yes != 0; }
  static void Ready() {
    if (factory == IntPtr.Zero) { var a = new Guid("06152247-6f50-465a-9245-118bfd3b6007"); C.Ok(D2D1CreateFactory(0, ref a, IntPtr.Zero, out factory), "Direct2D"); var b = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48"); C.Ok(DWriteCreateFactory(0, ref b, out write), "DirectWrite"); makeFormat = Slot<MakeFormat>(write, 15); makeLayout = Slot<MakeLayout>(write, 18); IntPtr fonts; C.Ok(C.Call(write, 3, (IntPtr)(&fonts), IntPtr.Zero), "Fonts"); text = Has(fonts, "Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI"; icons = Has(fonts, "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets"; Marshal.Release(fonts); }
    if (target == IntPtr.Zero) { var p = new Props { Type = 1, Format = 87, Alpha = 1 }; IntPtr t, b; C.Ok(C.Call(factory, 16, (IntPtr)(&p), (IntPtr)(&t)), "Target"); target = t; var c = stackalloc float[4]; C.Ok(C.Call(target, 8, (IntPtr)c, IntPtr.Zero, (IntPtr)(&b)), "Brush"); brush = b; C.Call(target, 34, C.N(2)); outline = Slot<Outline>(target, 18); }
  }
  // Draws into a Windows surface. Transparent surfaces start empty.
  public static void Into(IntPtr dc, int w, int h, Color under, Action paint) { Ready(); var r = stackalloc int[4]; r[0] = r[1] = 0; r[2] = w; r[3] = h; C.Ok(C.Call(target, 57, dc, (IntPtr)r), "BindDC"); C.Call(target, 48); var c = stackalloc float[4]; Put(c, under); C.Call(target, 47, (IntPtr)c); try { paint(); } finally { if (C.Call(target, 49, IntPtr.Zero, IntPtr.Zero) < 0) { C.Free(ref brush); C.Free(ref art); C.Free(ref target); } } }
  static void Put(float* c, Color x) { float a = x.A / 255f; c[0] = x.R / 255f; c[1] = x.G / 255f; c[2] = x.B / 255f; c[3] = a; } static void Use(Color x) { var c = stackalloc float[4]; Put(c, x); C.Call(brush, 8, (IntPtr)c); }
  public static void Round(float x, float y, float w, float h, float r, Color c) { if (c.A == 0) return; Use(c); var b = stackalloc float[6]; b[0] = x; b[1] = y; b[2] = x + w; b[3] = y + h; b[4] = b[5] = Math.Min(r, Math.Min(w, h) / 2); C.Call(target, 19, (IntPtr)b, brush); }
  public static void Ring(float x, float y, float w, float h, float r, float line, Color c) { Use(c); float k = line / 2; var b = stackalloc float[6]; b[0] = x + k; b[1] = y + k; b[2] = x + w - k; b[3] = y + h - k; b[4] = b[5] = Math.Max(0, Math.Min(r, Math.Min(w, h) / 2) - k); outline(target, b, brush, line, IntPtr.Zero); }
  static IntPtr Format(bool icon, float size, int weight, int align, bool wrap) {
    long k = (icon ? 1 : 0) | (wrap ? 2 : 0) | align << 2 | weight << 4 | (long)(size * 8) << 16; IntPtr f; if (formats.TryGetValue(k, out f)) return f; Ready(); C.Ok(makeFormat(write, icon ? icons : text, IntPtr.Zero, weight, 0, 5, size, "pt-br", out f), "Font"); C.Call(f, 3, C.N(align)); C.Call(f, 4, C.N(2)); C.Call(f, 5, C.N(wrap ? 0 : 1));
    if (!wrap && !icon) { IntPtr sign; C.Ok(C.Call(write, 20, f, (IntPtr)(&sign)), "Ellipsis"); var t = stackalloc int[3]; t[0] = 1; t[1] = t[2] = 0; C.Call(f, 9, (IntPtr)t, sign); Marshal.Release(sign); } return formats[k] = f;
  }
  // align: 0 left, 1 right, 2 center. Always centered from top to bottom.
  public static void Text(string s, float x, float y, float w, float h, float size, Color c, int align = 0, int weight = 400, bool wrap = false, bool icon = false) { if (string.IsNullOrEmpty(s) || w <= 0) return; var f = Format(icon, size, weight, align, wrap); IntPtr l; C.Ok(makeLayout(write, s, s.Length, f, w, h, out l), "Text"); Use(c); long at; ((float*)&at)[0] = x; ((float*)&at)[1] = y; C.Call(target, 28, (IntPtr)at, l, brush, C.N(6)); Marshal.Release(l); }
  // Small drawings for the themes, made once: each is a closed curve in a square from -1 to 1.
  delegate void Begin(IntPtr t, long at, int kind); static readonly Dictionary<object, IntPtr> shapes = new Dictionary<object, IntPtr>(); static long At(float x, float y) { long p; ((float*)&p)[0] = x; ((float*)&p)[1] = y; return p; }
  static float[] Curve(Charm c) {
    switch (c) {
      case Charm.Petals: return new[] { 0, 1f, -.75f, .55f, -.8f, -.45f, -.28f, -1f, -.16f, -.88f, -.06f, -.78f, 0, -.66f, .06f, -.78f, .16f, -.88f, .28f, -1f, .8f, -.45f, .75f, .55f, 0, 1f };
      case Charm.Leaves: return new[] { 0, 1f, -.9f, .35f, -.7f, -.6f, 0, -1f, .7f, -.6f, .9f, .35f, 0, 1f };
      case Charm.Hearts: return new[] { 0, .9f, -.5f, .5f, -1f, .1f, -1f, -.35f, -1f, -.95f, -.25f, -1f, 0, -.45f, .25f, -1f, 1f, -.95f, 1f, -.35f, 1f, .1f, .5f, .5f, 0, .9f };
      case Charm.Clouds: return new[] { -.7f, .5f, -1.1f, .5f, -1.15f, -.05f, -.72f, -.08f, -.75f, -.6f, -.1f, -.75f, .08f, -.32f, .4f, -.6f, .85f, -.3f, .72f, .0f, 1.1f, .02f, 1.1f, .5f, .7f, .5f, .3f, .5f, -.3f, .5f, -.7f, .5f };
      default: return new[] { 0, -1f, .1f, -.3f, .3f, -.1f, 1f, 0, .3f, .1f, .1f, .3f, 0, 1f, -.1f, .3f, -.3f, .1f, -1f, 0, -.3f, -.1f, -.1f, -.3f, 0, -1f };
    }
  }
  public static void Shape(Skin skin, float x, float y, float size, float turn, Color color) { object c = skin.Outline ?? (object)(skin.Charm == Charm.Neon || skin.Charm == Charm.Stars ? Charm.Sparkles : skin.Charm);
    IntPtr g; if (!shapes.TryGetValue(c, out g)) { IntPtr s; C.Ok(C.Call(factory, 10, (IntPtr)(&g)), "Shape"); C.Ok(C.Call(g, 17, (IntPtr)(&s)), "Shape"); var p = skin.Outline ?? Curve((Charm)c); Slot<Begin>(s, 5)(s, At(p[0], p[1]), 0); fixed (float* q = p) C.Call(s, 7, (IntPtr)(q + 2), C.N((p.Length - 2) / 6)); C.Call(s, 8, C.N(1)); C.Ok(C.Call(s, 9), "Shape"); Marshal.Release(s); shapes[c] = g; }
    float a = (float)Math.Cos(turn) * size, b = (float)Math.Sin(turn) * size; var m = stackalloc float[6]; m[0] = a; m[1] = b; m[2] = -b; m[3] = a; m[4] = x; m[5] = y; C.Call(target, 30, (IntPtr)m); Use(color); C.Call(target, 23, g, brush, IntPtr.Zero); m[0] = m[3] = 1; m[1] = m[2] = m[4] = m[5] = 0; C.Call(target, 30, (IntPtr)m);
  }
  public static void Icon(string s, float x, float y, float w, float h, float size, Color c) { Text(s, x, y, w, h, size, c, 2, 400, false, true); }
  public static SizeF Measure(string s, float size, int weight = 400, float max = 4000) { if (string.IsNullOrEmpty(s)) return SizeF.Empty; IntPtr l; C.Ok(makeLayoutReady(write, s, s.Length, Format(false, size, weight, 0, max < 4000), max, 4000, out l), "Text"); var m = stackalloc float[9]; C.Call(l, 60, (IntPtr)m); Marshal.Release(l); return new SizeF((float)Math.Ceiling(m[2]) + 1, (float)Math.Ceiling(m[4])); }
  static MakeLayout makeLayoutReady { get { Ready(); return makeLayout; } }
}

// Short, soft movement. The clock only runs while something moves.
static class Motion {
  [DllImport("user32.dll")] static extern bool SystemParametersInfoW(int a, int b, out int v, int c); static readonly List<Soft> moving = new List<Soft>(); static Timer timer; static long last;
  public static bool Off { get { int on; return SystemParametersInfoW(0x1042, 0, out on, 0) && on == 0; } }
  public static void Add(Soft s) { if (timer == null) { timer = new Timer { Interval = 15 }; timer.Tick += delegate { long now = Clock.Now; float k = Math.Min(0.1f, (now - last) / 1e9f); last = now; foreach (var x in moving.ToArray()) if (x.IsDisposed || !x.Step(k)) moving.Remove(x); if (moving.Count == 0) timer.Stop(); }; } if (!moving.Contains(s)) moving.Add(s); if (!timer.Enabled) { last = Clock.Now; timer.Start(); } }
}

enum Kind { Main, Second, Quiet, Label, Person, Row, Tile, Check, Pill, Corner, Glass, GlassButton }
unsafe class Soft : Control, IButtonControl {
  [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr w, IntPtr to, IntPtr at, int* size, IntPtr from, int* start, int key, int* blend, int flags); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, int* info, int use, out IntPtr bits, IntPtr s, int o);
  public readonly Kind Kind; public readonly bool Float; string icon = "", note = ""; bool on, live; float hot, seen = 1; protected float Lit { get { return down ? 1 : hot; } } bool over, down, showing = true; protected bool cues; public string Letter = ""; public Color? Under; public float Size = 14; public int Weight = 400, Align = -1, Turn; public bool Wrap, Strong, Calm, Red; public Func<Color> Color2;
  public string Icon { get { return icon; } set { if (icon != value) { icon = value; Redo(); } } } public string Note { get { return note; } set { if (note != value) { note = value; Redo(); } } }
  public bool On { get { return on; } set { if (on != value) { on = value; Redo(); if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1); } } } public bool Live { get { return live; } set { if (live != value) { live = value; Redo(); } } }
  public static float Zoom = 1; public static int S(float v) { return (int)Math.Round(v * Zoom); } bool Plain { get { return Kind == Kind.Label || Kind == Kind.Pill || Kind == Kind.Corner || Kind == Kind.Glass; } }
  public Soft(Kind kind, string text, bool floating = false) { Kind = kind; Float = floating; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, !Plain); SetStyle(ControlStyles.StandardDoubleClick, kind == Kind.Tile); TabStop = !Plain; Text = text; if (!Plain) Cursor = Cursors.Hand;
    AccessibleRole = Plain ? AccessibleRole.StaticText : kind == Kind.Tile ? AccessibleRole.RadioButton : kind == Kind.Check ? AccessibleRole.CheckButton : kind == Kind.Person ? AccessibleRole.ButtonDropDown : AccessibleRole.PushButton; }
  protected override CreateParams CreateParams { get { var p = base.CreateParams; if (Float) p.ExStyle |= 0x80000; return p; } }

  // ---------- behavior ----------
  public DialogResult DialogResult { get; set; } public void NotifyDefault(bool v) { } public void PerformClick() { if (CanSelect) OnClick(EventArgs.Empty); }
  protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Move2(); } protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Move2(); }
  protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && !Plain) { if (!Calm && CanFocus) Focus(); down = true; Redo(); } base.OnMouseDown(e); } protected override void OnMouseUp(MouseEventArgs e) { down = false; Redo(); base.OnMouseUp(e); }
  protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space && !e.Handled && !Plain) { down = true; Redo(); } } protected override void OnKeyUp(KeyEventArgs e) { base.OnKeyUp(e); if (e.KeyCode == Keys.Space && down) { down = false; Redo(); OnClick(EventArgs.Empty); } }
  protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Redo(); } protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); down = false; Redo(); } protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); over = false; Redo(); } protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Redo(); } protected override void OnChangeUICues(UICuesEventArgs e) { base.OnChangeUICues(e); if (e.ChangeFocus) Redo(); }
  protected override void WndProc(ref Message m) { if (m.Msg == 0x84 && Plain) { m.Result = C.N(-1); return; } base.WndProc(ref m); }   // labels let the mouse through
  void Move2() { if (Plain) return; if (Motion.Off) { hot = over ? 1 : 0; Redo(); } else Motion.Add(this); }
  public bool Step(float k) {
    float h = over ? 1 : 0, s = showing ? 1 : 0; hot = hot < h ? Math.Min(h, hot + k * 9) : Math.Max(h, hot - k * 6); seen = seen < s ? Math.Min(s, seen + k * 8) : Math.Max(s, seen - k * 5); if (seen == 0 && !showing) Visible = false; else Redo(); return hot != h || seen != s;
  }
  // Floating pieces appear and disappear softly over the video.
  public bool Showing { get { return showing; } } public void Show(bool yes) { if (yes == showing && Visible == yes) return; showing = yes; if (!Float || Motion.Off) { seen = yes ? 1 : 0; Visible = yes; if (yes) Redo(); return; } if (yes) { if (!Visible) { seen = 0; Redo(); } Visible = true; } Motion.Add(this); }

  public void Vanish() { showing = false; seen = 0; Visible = false; }

  // ---------- drawing ----------
  public Size Fit() { var t = Draw.Measure(Text, S(Size) * 1f, Weight); int w = (int)t.Width; if (Kind == Kind.Main || Kind == Kind.Second || Kind == Kind.Quiet) w += icon == "" ? S(Kind == Kind.Quiet ? 24 : 34) : Text == "" ? S(38) : S(Kind == Kind.Quiet ? 46 : 54); if (Kind == Kind.Check) w += S(32); if (note != "" && Kind == Kind.Quiet) w += S(18); if (Kind == Kind.Pill) w += S(32); return new Size(w, S(38)); }
  public void Redo() { if (!IsHandleCreated) return; if (Float) Push(); else Invalidate(); }
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Redo(); } protected override void OnResize(EventArgs e) { base.OnResize(e); if (Float) Redo(); } protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) Redo(); }
  protected override void OnPaint(PaintEventArgs e) { if (Float || Width < 1 || Height < 1) return; cues = ShowFocusCues; var dc = e.Graphics.GetHdc(); try { Draw.Into(dc, Width, Height, Under ?? Look.Page, delegate { if (Under == null) Draw.Veil(this); Paint2(); }); } finally { e.Graphics.ReleaseHdc(dc); } base.OnPaint(e); } protected override void OnMove(EventArgs e) { base.OnMove(e); if (!Float && Art.On) Invalidate(); }
  void Push() {
    int w = Width, h = Height; if (w < 1 || h < 1) return; cues = ShowFocusCues;   // asked before drawing: the first time, Windows answers by asking for a new drawing
    var dc = CreateCompatibleDC(IntPtr.Zero); IntPtr bits, bmp = IntPtr.Zero, old = IntPtr.Zero; var b = stackalloc int[11]; for (int i = 0; i < 11; i++) b[i] = 0; b[0] = 40; b[1] = w; b[2] = -h; b[3] = 1 | 32 << 16;
    try { bmp = CreateDIBSection(dc, b, 0, out bits, IntPtr.Zero, 0); if (bmp == IntPtr.Zero) return; old = SelectObject(dc, bmp); Draw.Into(dc, w, h, Color.Transparent, Paint2); var size = stackalloc int[2]; size[0] = w; size[1] = h; long zero = 0; int blend = 1 << 24 | (int)(seen * 255) << 16; UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, size, dc, (int*)&zero, 0, &blend, 2); }
    finally { if (old != IntPtr.Zero) SelectObject(dc, old); if (bmp != IntPtr.Zero) DeleteObject(bmp); DeleteDC(dc); }
  }
  static readonly Color glass = Color.FromArgb(185, 24, 18, 15), clear = Color.FromArgb(0, 128, 128, 128);
  protected virtual void Paint2() {
    float w = Width, h = Height, k = down ? 1 : hot, r = S(13), size = S(Size), pad = S(16); var fill = clear; var ink = Look.Ink;
    switch (Kind) {
      case Kind.Main: fill = down ? Look.Mix(Look.AccentHot, Look.OnAccent, 0.08f) : Look.Mix(Look.Accent, Look.AccentHot, k); ink = Look.OnAccent; break;
      case Kind.Second: fill = Look.Mix(Look.Soft, Look.Press, k); break;
      case Kind.Quiet: fill = on ? Look.Mix(Look.Tint, Look.Press, k * 0.4f) : Look.Mix(Color.FromArgb(0, Look.Press), Look.Press, k); pad = S(11); if (on) ink = Look.OnTint; else if (Strong) ink = Look.Mute; if (Red) { fill = Look.Mix(Color.FromArgb(0, Look.Red), Look.Red, k); ink = Look.Mix(Look.Red, Look.OnRed, k); } break;
      case Kind.Row: fill = Look.Mix(Look.Sheet, Look.Press, k * 0.7f); pad = S(12); break;
      case Kind.Tile: fill = on ? Look.Tint : Look.Mix(Color.FromArgb(0, Look.Soft), Look.Soft, k); if (on) ink = Look.OnTint; r = S(16); break;
      case Kind.Pill: fill = Look.Sheet; r = S(19); break;
      case Kind.Glass: fill = glass; ink = Color.White; r = S(15); break;
      case Kind.GlassButton: fill = Color.FromArgb((int)(k * 60) + 1, 255, 255, 255); ink = Color.White; r = S(10); break;
      case Kind.Label: ink = Color2 != null ? Color2() : Look.Ink; pad = 0; break;
    }
    if (Look.Contrast && k > 0 && !Plain && Kind != Kind.GlassButton) ink = Look.OnTint; if (!Enabled && !Look.Contrast) { ink = Look.Mute; if (Kind == Kind.Main) fill = Look.Soft; } else if (!Enabled) ink = SystemColors.GrayText;
    if (Kind == Kind.Corner) { int q = Turn; Draw.Ring((q & 1) == 0 ? -w : -2 * w, (q & 2) == 0 ? -w : -2 * w, 4 * w, 4 * w, 2 * w, w, Look.Page); return; }
    if (Kind == Kind.Person) {
      float d = S(32), x = (w - d) / 2, y = (h - d) / 2; if (live) Draw.Ring(x - S(4), y - S(4), d + S(8), d + S(8), 99999, S(2), Look.Contrast ? Look.Ink : Look.Accent); Draw.Round(x, y, d, d, 99999, live ? Look.Tint : Look.Mix(Look.Soft, Look.Press, k)); if (Look.Contrast && !live) Draw.Ring(x, y, d, d, 99999, 1, Look.Ink);
      Draw.Text(icon != "" ? icon : Initial(Text), x, y, d, d, S(13), live ? Look.OnTint : Look.Ink, 2, 400, false, icon != ""); if (Focused && cues) Draw.Ring(0, 0, w, h, 99999, S(2), Look.Ink); return;
    }
    if (Kind != Kind.Check && Kind != Kind.Label) { Draw.Round(0, 0, w, h, r, fill); if (Look.Contrast || Kind == Kind.Pill && !Look.Dark) Draw.Ring(0, 0, w, h, r, Math.Max(1, S(1)), Look.Contrast ? Look.Ink : Look.Press); }
    if (Kind == Kind.Check) { float d = S(20), y = (h - d) / 2, x = S(2); Draw.Round(x, y, d, d, S(6), on ? Look.Accent : Look.Mix(Look.Soft, Look.Press, k)); Draw.Ring(x, y, d, d, S(6), Math.Max(1, S(1)), on ? Look.Accent : Look.Mute); if (on) Draw.Icon(Icons.Check, x, y, d, d, S(12), Look.OnAccent); Draw.Text(Text, S(31), 0, w - S(31), h, size, Look.Ink); }
    else if (Kind == Kind.Row) { float d = S(30), y = (h - d) / 2; Draw.Round(pad, y, d, d, 99999, Look.Soft); Draw.Text(icon != "" ? icon : Initial(Letter != "" ? Letter : Text), pad, y, d, d, S(13), Look.Ink, 2, 400, false, icon != ""); float n = Draw.Measure(note, S(13)).Width; Draw.Text(Text, pad + d + S(12), 0, w - pad * 2 - d - S(24) - n, h, size, ink); Draw.Text(note, w - pad - n - 1, 0, n + 1, h, S(13), Look.Contrast ? ink : Look.Mute, 1); }
    else if (Kind == Kind.Tile) { float b = S(30); Draw.Round(S(6), S(6), w - S(12), h - b - S(8), S(11), on ? Look.Mix(Look.Tint, Look.Press, 0.4f) : Look.Soft); Draw.Text(Text, S(10), h - b, w - S(20), b - S(2), S(13), ink); }
    else if (Kind == Kind.Pill) Draw.Text(Text, pad, 0, Align > 0 ? Align - pad : w - pad * 2, h, size, ink);
    else if (Kind == Kind.Glass) Draw.Text(Text, S(14), 0, Math.Max(0, Align - S(14)), h, S(13), ink);
    else if (Kind == Kind.Label) Draw.Text(Text, 0, 0, w, h, size, ink, Math.Max(0, Align), Weight, Wrap);
    else if (Text == "" || Kind == Kind.GlassButton) Draw.Icon(icon, 0, 0, w, h, S(icon == Icons.Close ? 10 : 16), ink);
    else {
      float i = icon == "" ? 0 : S(16) + S(8), n = note == "" ? 0 : S(18), t = Math.Min(w - pad * 2 - i - n + 2, Draw.Measure(Text, size, Weight).Width), x = (w - t - i - n) / 2; if (i > 0) Draw.Icon(icon, x - S(2), 0, S(20), h, S(16), ink); Draw.Text(Text, x + i, 0, t + 1, h, size, ink, 0, Weight); if (n > 0) Draw.Icon(note, x + i + t + S(4), 0, S(14), h, S(10), ink);
    }
    if (Focused && cues) Draw.Ring(Kind == Kind.Check ? 0 : S(2), Kind == Kind.Check ? S(6) : S(2), Kind == Kind.Check ? w : w - S(4), Kind == Kind.Check ? h - S(12) : h - S(4), r - S(2), S(2), Float && Kind == Kind.GlassButton ? Color.White : Kind == Kind.Main ? Look.OnAccent : Look.Ink);
  }
  public static string Initial(string s) { s = (s ?? "").Trim(); return s == "" ? "?" : StringInfo.GetNextTextElement(s).ToUpper(); }

  // ---------- screen readers ----------
  protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }
  sealed class Spoken : ControlAccessibleObject { readonly Soft s; public Spoken(Soft s) : base(s) { this.s = s; } public override AccessibleStates State { get { return base.State | (s.on ? AccessibleStates.Checked : 0) | (s.down ? AccessibleStates.Pressed : 0); } } public override string DefaultAction { get { return s.Plain ? null : Room.T("Pressionar", "Press"); } } public override void DoDefaultAction() { if (!s.Plain) s.PerformClick(); } public override string Value { get { return s is Slide ? ((Slide)s).Level + "%" : base.Value; } set { } } }
}
// A line to slide: the volume, over the video, and the picture settings, over a sheet.
sealed class Slide : Soft {
  int level; public int Level { get { return level; } set { value = Math.Max(0, Math.Min(100, value)); if (level == value) return; level = value; Redo(); if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1); } } public event Action Moved = delegate { };
  public Func<float, Color> Track;   // colors along the line, for choosing one
  public Slide(bool over = true) : base(Kind.GlassButton, "", over) { AccessibleRole = AccessibleRole.Slider; } void To(int x) { int m = S(9); Level = (int)Math.Round((x - m) * 100.0 / Math.Max(1, Width - 2 * m)); Moved(); }
  protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) To(e.X); } protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button == MouseButtons.Left) To(e.X); }
  protected override bool IsInputKey(Keys k) { return (k & Keys.KeyCode) >= Keys.Left && (k & Keys.KeyCode) <= Keys.Down || base.IsInputKey(k); }
  protected override void OnKeyDown(KeyEventArgs e) { int d = e.KeyCode == Keys.Right || e.KeyCode == Keys.Up ? 5 : e.KeyCode == Keys.Left || e.KeyCode == Keys.Down ? -5 : 0; if (d != 0) { Level += d; Moved(); e.Handled = true; } base.OnKeyDown(e); }
  protected override void Paint2() { float m = S(9), y = Height / 2f, w = Width - 2 * m, x = w * level / 100f, t = S(4), d = S(14); if (Track != null) { t = S(8); d = S(18); Draw.Round(m, y - t / 2, w, t, t, Track(0)); Draw.Round(m + w / 2, y - t / 2, w / 2, t, t, Track(1)); int n = (int)((w - t) / 2); for (int i = 0; i < n; i++) Draw.Round(m + t / 2 + i * 2, y - t / 2, 2, t, 0, Track((i + 0.5f) / n)); Draw.Round(m + x - d / 2, y - d / 2, d, d, d, Look.Ink); Draw.Round(m + x - d / 2 + S(2), y - d / 2 + S(2), d - 2 * S(2), d - 2 * S(2), d, Track(level / 100f)); if (Focused && cues) Draw.Ring(0, S(2), Width, Height - S(4), S(8), S(2), Look.Ink); return; } Draw.Round(0, 0, Width, Height, 0, Color.FromArgb(1, 255, 255, 255)); Draw.Round(m, y - t / 2, w, t, t, Float ? Color.FromArgb(90, 255, 255, 255) : Look.Press); Draw.Round(m, y - t / 2, x, t, t, Float ? Color.White : Look.Contrast ? Look.Ink : Look.Accent); Draw.Round(m + x - d / 2, y - d / 2, d, d, d, Look.Accent); if (Focused && cues) Draw.Ring(0, S(2), Width, Height - S(4), S(8), S(2), Float ? Color.White : Look.Ink); }
}
// A text field: Windows' own box, for accents, pasting and selection, on a soft background.
sealed class Field : Control {
  public readonly TextBox Box; sealed class Inner : TextBox { public string Hint; [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w); protected override void WndProc(ref Message m) { base.WndProc(ref m); if (m.Msg == 15 && TextLength == 0) using (var g = CreateGraphics()) TextRenderer.DrawText(g, Hint, Font, ClientRectangle, Look.Mute, Look.Soft, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.Top); } protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (TextLength < 2) Invalidate(); } }
  public Color Under = Color.Empty; public Field(string hint, int max) { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true); TabStop = false; Cursor = Cursors.IBeam; Box = new Inner { Hint = hint, BorderStyle = BorderStyle.None, MaxLength = max, AccessibleName = hint }; Controls.Add(Box); Box.GotFocus += delegate { Invalidate(); }; Box.LostFocus += delegate { Invalidate(); }; }
  public void Translate() { var b = (Inner)Box; b.Hint = b.AccessibleName = Room.Again(b.Hint); Box.Invalidate(); }
  public void Restyle() { var old = Box.Font; Box.Font = new Font("Segoe UI", Soft.S(15), GraphicsUnit.Pixel); Box.BackColor = Look.Soft; Box.ForeColor = Look.Ink; OnLayout(null); Invalidate(); Box.Invalidate(); }
  protected override void OnLayout(LayoutEventArgs e) { if (e != null) base.OnLayout(e); if (Box != null) Box.SetBounds(Soft.S(14), (Height - Box.Height) / 2, Math.Max(10, Width - Soft.S(28)), Box.Height); }
  protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); } protected override void OnPaint(PaintEventArgs e) { var dc = e.Graphics.GetHdc(); try { Draw.Into(dc, Width, Height, Look.Page, delegate { Draw.Veil(this); Draw.Round(0, 0, Width, Height, Soft.S(13), Look.Soft); if (Box.Focused || Look.Contrast) Draw.Ring(0, 0, Width, Height, Soft.S(13), Soft.S(2), Look.Contrast ? Look.Ink : Look.Accent); }); } finally { e.Graphics.ReleaseHdc(dc); } }
}
// Menus in the app's look. Windows still runs them, so arrows, Escape and screen readers work as in any menu.
sealed class SoftMenu : ToolStripProfessionalRenderer {
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int what, ref int v, int n); static readonly bool rounds = Environment.OSVersion.Version.Build >= 22000; SoftMenu() { RoundedEdges = false; }
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Look.Sheet); } protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { } protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { if (!rounds || Look.Contrast) using (var p = new Pen(Look.Contrast ? Look.Ink : Look.Press)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
  public sealed class Entry : ToolStripMenuItem {
    readonly int shape; public string Glyph = "", Value = "", Note = ""; public bool Danger, Live; public Skin Skin; public readonly string Label; static int S(float v) { return Soft.S(v); }
    public Entry(string label, int shape) : base(label.Replace("&", "&&")) { Label = label; this.shape = shape; Margin = Padding.Empty; Enabled = shape == 0; if (shape > 2) AccessibleRole = AccessibleRole.Separator; } public bool IsLine { get { return shape == 3; } } public int Common; public override Size GetPreferredSize(Size s) { return new Size(Common, High); }
    public int High { get { return S(shape == 0 ? Skin != null ? 36 : Note != "" ? 54 : 40 : shape == 1 ? 56 : shape == 2 ? 30 : shape == 3 ? 13 : 6); } }
    public int Wide { get { float w = Draw.Measure(Label, S(shape == 2 ? 12 : 14), shape == 1 ? 600 : 400).Width; if (shape == 1) w = Math.Max(w, Draw.Measure(Value, S(12)).Width) + S(44); else if (shape == 0) w = Math.Max(w, Note == "" ? 0 : Draw.Measure(Note, S(12)).Width) + (Glyph != "" || Skin != null ? S(30) : 0) + (Value != "" ? Draw.Measure(Value, S(13)).Width + S(28) : 0) + S(HasDropDownItems ? 22 : 34); return (int)w + S(40); } }
    protected override void OnPaint(PaintEventArgs e) { var dc = e.Graphics.GetHdc(); try { Draw.Into(dc, Width, Height, Look.Sheet, Paint2); } finally { e.Graphics.ReleaseHdc(dc); } }
    void Paint2() {
      float w = Width, h = Height, x = S(18), right = w - S(18); if (shape == 4) return;
      if (shape == 3) { Draw.Round(S(18), h / 2, w - S(36), Math.Max(1, S(1)), 0, Look.Soft); return; } if (shape == 2) { Draw.Text(Label, x, S(4), w - S(36), h - S(4), S(12), Look.Mute); return; }
      if (shape == 1) { float d = S(34), y = (h - d) / 2; Draw.Round(x, y, d, d, 99999, Live ? Look.Tint : Look.Soft); Draw.Text(Soft.Initial(Label), x, y, d, d, S(14), Live ? Look.OnTint : Look.Ink, 2); x += S(44); Draw.Text(Label, x, Value == "" ? 0 : S(8), right - x, Value == "" ? h : S(22), S(14), Look.Ink, 0, 600); Draw.Text(Value, x, S(28), right - x, S(18), S(12), Look.Mute); return; }
      bool hot = Selected || Pressed || HasDropDownItems && DropDown.Visible; var ink = hot ? Look.OnTint : Danger ? Look.Alert : Look.Ink; var dim = hot ? Look.OnTint : Look.Mute; if (hot) Draw.Round(S(6), S(1), w - S(12), h - S(2), S(10), Look.Tint); if (Skin != null) { float d = S(20), y = (h - d) / 2; Draw.Round(x - S(1), y, d, d, 99999, Look.Plain(Look.Dark ? Skin.DarkA : Skin.A)); if (Skin.Charm != Charm.None) Draw.Shape(Skin, x - S(1) + d / 2, h / 2, S(6), 0, Look.Plain(Look.Dark ? Skin.OnDarkA : Skin.OnA)); x += S(30); } if (Glyph != "") { Draw.Icon(Glyph, x, 0, S(18), h, S(16), ink); x += S(30); }
      if (HasDropDownItems) { Draw.Icon("\uE76C", right - S(10), 0, S(12), h, S(10), dim); right -= S(20); } else if (Checked) { float d = S(20); Draw.Round(right - d, (h - d) / 2, d, d, 99999, Look.Accent); Draw.Icon(Icons.Check, right - d, (h - d) / 2, d, d, S(11), Look.OnAccent); right -= S(28); }
      if (Value != "") { float v = Draw.Measure(Value, S(13)).Width + 1; Draw.Text(Value, right - v, 0, v, h, S(13), dim, 1); right -= v + S(12); } if (Note != "") { Draw.Text(Label, x, S(8), right - x, S(21), S(14), ink); Draw.Text(Note, x, S(28), right - x, S(18), S(12), dim); return; } Draw.Text(Label, x, 0, right - x, h, S(14), ink);
    }
  }
  static void Dress(ToolStripDropDownMenu m) { m.Renderer = new SoftMenu(); m.ShowImageMargin = m.ShowCheckMargin = false; m.BackColor = Look.Sheet; m.DropShadowEnabled = !rounds; m.HandleCreated += delegate { if (!rounds) return; int two = 2, line = Look.Press.R | Look.Press.G << 8 | Look.Press.B << 16; DwmSetWindowAttribute(m.Handle, 33, ref two, 4); DwmSetWindowAttribute(m.Handle, 34, ref line, 4); }; }
  static void Fill(ToolStripDropDownMenu m, Entry[] items) { int w = Math.Min(Soft.S(360), Math.Max(Soft.S(190), items.Max(i => i.Wide))); var l = items.Where((e, n) => !e.IsLine || n > 0 && n < items.Length - 1 && !items[n - 1].IsLine).ToList(); /* a line only where it separates something */ l.Insert(0, new Entry("", 4)); l.Add(new Entry("", 4)); foreach (var i in l) i.Common = w; m.MinimumSize = new Size(w, 0); m.Items.AddRange(l.ToArray()); }
  // A sheet with controls instead of choices. It closes like a menu does.
  public static ToolStripDropDown Sheet(Control on, Point at, Control inside) { var m = new ToolStripDropDownMenu(); Dress(m); m.Padding = Padding.Empty; m.Items.Add(new ToolStripControlHost(inside) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = inside.Size }); m.Closed += (o, e) => { var f = on.FindForm(); if (f != null && e.CloseReason != ToolStripDropDownCloseReason.AppFocusChange) f.Activate(); /* or the next menu would close by itself */ if (on.IsHandleCreated) on.BeginInvoke(new Action(delegate { m.Dispose(); })); }; m.Show(on, at, ToolStripDropDownDirection.AboveRight); return m; }
  public static Entry Item(string text, Action a, bool check = false, string glyph = "") { var i = new Entry(text, 0) { Checked = check, Glyph = glyph }; i.Click += delegate { a(); }; return i; } public static Entry Title(string text) { return new Entry(text, 2); } public static Entry Line() { return new Entry("", 3); } public static Entry Head(string name, string note, bool live) { return new Entry(name, 1) { Value = note, Live = live }; }
  public static Entry Group(string text, string value, string glyph, params Entry[] items) { var i = new Entry(text, 0) { Value = value, Glyph = glyph }; var d = (ToolStripDropDownMenu)i.DropDown; Dress(d); Fill(d, items); return i; }
#if TEST
  public static ContextMenuStrip Last;
#endif
  // Opens above the button, lined up with its nearest edge.
  public static ContextMenuStrip Open(Control at, params Entry[] items) { var m = Made(at, items); bool end = at.Parent != null && at.Left + at.Width / 2 > at.Parent.ClientSize.Width * 0.6; m.Show(at, new Point(end ? at.Width : 0, -Soft.S(8)), end ? ToolStripDropDownDirection.AboveLeft : ToolStripDropDownDirection.AboveRight); return m; }
  // Or right under it, like the choices of a settings line.
  public static ContextMenuStrip Drop(Control at, params Entry[] items) { var m = Made(at, items); m.Show(at, new Point(at.Width, at.Height + Soft.S(2)), ToolStripDropDownDirection.BelowLeft); return m; }
  static ContextMenuStrip Made(Control at, Entry[] items) { var m = new ContextMenuStrip(); Dress(m);
#if TEST
    Last = m;
#endif
    Fill(m, items); m.Closed += delegate { if (at.IsHandleCreated) at.BeginInvoke(new Action(delegate { m.Dispose(); })); }; return m; }
}
// Small explanations when the mouse rests on something.
sealed class SoftTip : ToolTip {
  public SoftTip() { OwnerDraw = true; InitialDelay = 450; Popup += delegate(object o, PopupEventArgs e) { var s = global::Draw.Measure(GetToolTip(e.AssociatedControl), Soft.S(13), 400, Soft.S(280)); e.ToolTipSize = new Size((int)s.Width + Soft.S(22), (int)s.Height + Soft.S(14)); }; Draw += delegate(object o, DrawToolTipEventArgs e) { var b = e.Bounds; var dc = e.Graphics.GetHdc(); try { global::Draw.Into(dc, b.Width, b.Height, Look.Press, delegate { global::Draw.Round(1, 1, b.Width - 2, b.Height - 2, 0, Look.Sheet); global::Draw.Text(e.ToolTipText, Soft.S(11), 0, b.Width - Soft.S(21), b.Height, Soft.S(13), Look.Ink, 0, 400, true); }); } finally { e.Graphics.ReleaseHdc(dc); } }; }
}
