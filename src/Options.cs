// The settings: a small window of its own, in four pages. The room behind it keeps working, and every change is seen at once.
using System; using System.Collections.Generic; using System.Drawing; using System.Linq; using System.Runtime.InteropServices; using System.Windows.Forms;
enum Way { Page, Open, Switch, Choice, Act, Box }   // Box: a small framed choice, its name above what is chosen
// One line of the settings. What it says is asked again at every change, so the language and the state are always the current ones.
sealed class Option : Soft {
  public readonly Way Way; public Func<string> Says, Tells, Shows; public Func<bool> Is, Fits, Ready; public Action Do; string value = "";
  public Option(Way way, string icon, Func<string> says, Action act) : base(Kind.Row, "") { Way = way; Icon = icon; Says = says; Do = act; AccessibleRole = way == Way.Page ? AccessibleRole.PageTab : way == Way.Open || way == Way.Box ? AccessibleRole.ButtonDropDown : way == Way.Switch ? AccessibleRole.CheckButton : way == Way.Choice ? AccessibleRole.RadioButton : AccessibleRole.PushButton; }
  public int High { get { return S(Way == Way.Page ? 38 : 54); } }
  public void Fresh() {
    Under = Way == Way.Page ? Look.Page : Look.Sheet; var was = value; Text = Says(); Note = Tells == null ? "" : Tells(); value = Shows == null ? "" : Shows(); On = Is != null && Is(); Enabled = Ready == null || Ready();
    var name = value == "" ? Text : Text + ": " + value; if (AccessibleName != name) AccessibleName = name; if (AccessibleDescription != Note) AccessibleDescription = Note; if (was != value) Redo();
  }
  protected override void Paint2() {
    if (Way == Way.Box) { Frame(); return; } bool page = Way == Way.Page; float w = Width, h = Height, k = Lit, x = S(12), right = w - S(14); bool flip = Look.Contrast && (k > 0 || page && On); var back = page ? Look.Page : Look.Sheet;
    Draw.Round(0, 0, w, h, S(11), page && On ? Look.Mix(Look.Tint, Look.Press, k * 0.3f) : Look.Mix(back, Look.Press, k * (Look.Contrast ? 1 : 0.45f))); var ink = flip || page && On ? Look.OnTint : Enabled ? Look.Ink : Look.Mute; var dim = flip ? Look.OnTint : Look.Mute;
    if (Icon != "") { Draw.Icon(Icon, x, 0, S(20), h, S(16), ink); x += S(32); }
    if (Way == Way.Switch) { float a = S(38), b = S(22), y = (h - b) / 2, d = S(On ? 14 : 12), l = right - a; Draw.Round(l, y, a, b, 99999, On ? Look.Accent : Look.Soft); if (!On || Look.Contrast) Draw.Ring(l, y, a, b, 99999, Math.Max(1, S(1)), flip ? Look.OnTint : Look.Mute); Draw.Round(On ? l + a - S(4) - d : l + S(5), (h - d) / 2, d, d, 99999, On ? Look.OnAccent : Look.Mute); right = l - S(14); }
    else if (Way == Way.Choice) { float d = S(20), y = (h - d) / 2, n = S(8); Draw.Round(right - d, y, d, d, 99999, On ? Look.Accent : Look.Soft); if (!On || Look.Contrast) Draw.Ring(right - d, y, d, d, 99999, Math.Max(1, S(1)), flip ? Look.OnTint : Look.Mute); if (On) Draw.Round(right - d + (d - n) / 2, (h - n) / 2, n, n, 99999, Look.OnAccent); right -= d + S(14); }
    else if (Way == Way.Open) { Draw.Icon(Icons.Down, right - S(12), 0, S(12), h, S(10), dim); right -= S(22); if (value != "") { float v = Math.Min((right - x) / 2, Draw.Measure(value, S(13)).Width + 1); Draw.Text(value, right - v, 0, v, h, S(13), dim, 1); right -= v + S(14); } }
    if (Note == "") Draw.Text(Text, x, 0, right - x, h, S(14), ink, 0, page && On ? 600 : 400); else { Draw.Text(Text, x, S(8), right - x, S(21), S(14), ink); Draw.Text(Note, x, S(28), right - x, S(18), S(12), dim); }
    if (Focused && cues) Draw.Ring(S(1), S(1), w - S(2), h - S(2), S(10), S(2), Look.Ink);
  }
  void Frame() {
    float w = Width, h = Height, k = Lit, p = S(12); bool flip = Look.Contrast && k > 0; var dim = flip ? Look.OnTint : Look.Mute; Draw.Round(0, 0, w, h, S(12), Look.Mix(Look.Soft, Look.Press, k)); if (Look.Contrast) Draw.Ring(0, 0, w, h, S(12), 1, Look.Ink);
    Draw.Text(Text, p, S(6), w - p - S(28), S(17), S(12), Look.Contrast ? dim : Look.Mix(Look.Mute, Look.Ink, 0.25f)); Draw.Text(value, p, S(23), w - p - S(30), S(21), S(14), flip ? Look.OnTint : Look.Ink); Draw.Icon(Icons.Down, w - S(26), 0, S(12), h, S(10), dim); if (Focused && cues) Draw.Ring(S(2), S(2), w - S(4), h - S(4), S(10), S(2), Look.Ink);
  }
#if TEST
  public string Value2 { get { return value; } }
  public string Cut() { if (Way == Way.Box) return Draw.Measure(value, S(14)).Width > Width - S(42) + 1 ? value : Draw.Measure(Text, S(12)).Width > Width - S(40) + 1 ? Text : ""; float room = Width - S(12) - S(14) - (Icon != "" ? S(32) : 0) - (Way == Way.Switch ? S(52) : Way == Way.Choice ? S(34) : Way == Way.Open ? S(22) + (value == "" ? 0 : S(14) + Draw.Measure(value, S(13)).Width) : 0); return Draw.Measure(Text, S(14), Way == Way.Page ? 600 : 400).Width > room + 1 ? Text : Draw.Measure(Note, S(12)).Width > room + 1 ? Note : ""; }
#endif
}
sealed class Options : Form {
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int what, ref int v, int n); static readonly bool rounds = Environment.OSVersion.Version.Build >= 22000;
  static int S(float v) { return Soft.S(v); } static string T(string p, string e) { return Room.T(p, e); }
  public readonly List<Option> Tabs = new List<Option>(); public readonly List<List<Option>> Pages = new List<List<Option>>(); readonly List<Func<string>> heads = new List<Func<string>>(); public int Page;
  readonly Soft title = new Soft(Kind.Label, "") { Size = 17, Weight = 600 }, head = new Soft(Kind.Label, "") { Size = 15, Weight = 600 }, foot = new Soft(Kind.Label, "") { Size = 12, Wrap = true, Color2 = () => Look.Mute }; public readonly Soft Exit = new Soft(Kind.Quiet, "") { Icon = Icons.Close }; string said = ""; long saidAt; public Func<int, string> Hint = i => "";
  public Options() {
    AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; KeyPreview = true; DoubleBuffered = true; ResizeRedraw = true;
    foreach (var c in new[] { title, head, foot, Exit }) Controls.Add(c); Exit.Click += delegate { Close(); }; Exit.TabIndex = 1000;
  }
  public void Add(string icon, Func<string> name, Func<string> heading, params Option[] lines) {
    int n = Pages.Count; var tab = new Option(Way.Page, icon, name, delegate { Turn(n); }) { Is = () => Page == n, TabIndex = n }; Tabs.Add(tab); Pages.Add(lines.ToList()); heads.Add(heading); int i = 100 * (n + 1);
    foreach (var o in new[] { tab }.Concat(lines)) { var line = o; if (line != tab) line.TabIndex = i++; line.Visible = false; line.Click += delegate { line.Do(); if (!IsDisposed) Fresh(); }; Controls.Add(line); }
  }
  public void Turn(int page) { Page = page; said = ""; Fresh(); }
  public void Say(string t) { said = t; saidAt = Clock.Now; Fresh(); }
  // Words, states and places, all at once. Cheap enough to run every second.
  public void Fresh(bool paint = false) {
    if (IsDisposed) return; if (said != "" && Clock.Now - saidAt > 8000000000) said = ""; Text = T("Configurações", "Settings"); title.Text = Text; head.Text = heads[Page](); foot.Text = said != "" ? said : Hint(Page); foot.AccessibleRole = said != "" ? AccessibleRole.Alert : AccessibleRole.StaticText; Exit.AccessibleName = T("Fechar", "Close"); title.Under = Look.Page; head.Under = foot.Under = Exit.Under = BackColor = Look.Sheet;
    var size = new Size(S(660), S(456)); if (ClientSize != size) ClientSize = size; int side = Side, y = S(62); title.SetBounds(S(20), S(16), side - S(28), S(28)); foreach (var t in Tabs) { t.Fresh(); t.SetBounds(S(10), y, side - S(20), t.High); t.Visible = true; y += t.High + S(4); }
    int x = side + S(12), w = size.Width - x - S(12); head.SetBounds(x + S(12), S(16), w - S(60), S(28)); Exit.SetBounds(size.Width - S(46), S(12), S(34), S(34)); y = S(58); Control lost = null;
    for (int p = 0; p < Pages.Count; p++) foreach (var o in Pages[p]) { bool on = p == Page && (o.Fits == null || o.Fits()); if (!on) { if (o.Visible) { if (o.Focused) lost = o; o.Visible = false; } continue; } o.Fresh(); o.SetBounds(x, y, w, o.High); o.Visible = true; y += o.High + S(2); }
    if (lost != null) Tabs[Page].Focus(); foot.SetBounds(x + S(12), size.Height - S(52), w - S(24), S(40)); if (paint) { Frame(); foreach (Control c in Controls) ((Soft)c).Redo(); Invalidate(); }
  }
  static int Side { get { return S(184); } }
  void Frame() { if (!rounds || !IsHandleCreated) return; int two = 2, line = Look.Press.R | Look.Press.G << 8 | Look.Press.B << 16; DwmSetWindowAttribute(Handle, 33, ref two, 4); DwmSetWindowAttribute(Handle, 34, ref line, 4); }
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Frame(); } protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ClassStyle |= 0x20000; return p; } }   // with a shadow
  protected override void OnPaint(PaintEventArgs e) { using (var b = new SolidBrush(Look.Page)) e.Graphics.FillRectangle(b, 0, 0, Side, ClientSize.Height); using (var p = new Pen(Look.Contrast ? Look.Ink : Look.Press)) { e.Graphics.DrawLine(p, Side, 0, Side, ClientSize.Height); if (!rounds || Look.Contrast) e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1); } }
  protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; } base.OnKeyDown(e); }
  // Any empty place at the top moves the window.
  protected override void WndProc(ref Message m) { base.WndProc(ref m); if (m.Msg == 0x84 && (int)m.Result == 1 && PointToClient(new Point((short)((long)m.LParam & 0xffff), (short)((long)m.LParam >> 16 & 0xffff))).Y < S(58)) m.Result = (IntPtr)2; }
}

sealed unsafe partial class App {
  Options settings; void Shut() { if (settings != null) settings.Close(); }
  void More() {
    if (settings != null) { settings.Activate(); return; } FindCameras(); var f = settings = new Options();
    Func<string, Func<string>, Func<string>, Func<string>, Func<SoftMenu.Entry[]>, Option> open = (icon, says, tells, shows, items) => { Option o = null; o = new Option(Way.Open, icon, says, delegate { SoftMenu.Drop(o, items()).Closed += delegate { Later(delegate { if (settings == f) f.Fresh(); }); }; }) { Tells = tells, Shows = shows }; return o; };
    Func<string, Func<string>, Func<string>, Func<bool>, Action, Option> flip = (icon, says, tells, now, act) => new Option(Way.Switch, icon, says, act) { Tells = tells, Is = now };
    Func<Source> shown = () => share == null ? null : current; Action heardNow = delegate { if (share != null) { share.Sound.Choose(prefs.Everything, OnlyFor(current)); ShowRoom(); } };
    f.Add(Icons.Share, () => T("Transmissão", "Sharing"), () => T("Como os outros veem você", "How others see you"),
      open("\uE740", () => T("Tamanho da imagem", "Picture size"), () => T("Maior fica mais nítido, mas usa mais internet.", "Bigger is sharper, but uses more internet."), () => SizeName(prefs.Size), SizeList),
      open("\uE916", () => T("Fluidez", "Smoothness"), () => T("60 FPS é melhor para jogos e vídeos.", "60 FPS is better for games and videos."), () => Rates[prefs.Rate] + " FPS", PaceList),
      With(open(Icons.Camera, () => T("Câmera", "Camera"), null, () => CameraNow, CameraList), () => cameras.Count > 1),
      With(flip("\uE7B3", () => T("Ver minha própria tela", "See my own screen"), () => T("Mostra aqui na sala o que você está transmitindo.", "Shows in your room what you are sharing."), () => prefs.Mirror, delegate { prefs.Mirror = !prefs.Mirror; prefs.Save(); Reflect(); }), () => !Loops),
      flip("\uE72E", () => T("Esconder a Telinha dos prints", "Hide Telinha from screenshots"), () => T("Só vale enquanto você mostra a tela inteira.", "Only while you share a whole screen."), () => prefs.Shield, delegate { prefs.Shield = !prefs.Shield; prefs.Save(); Reflect(); }));
    f.Add(Icons.Sound, () => T("Som", "Sound"), () => T("O que os outros ouvem quando você compartilha", "What others hear when you share"),
      new Option(Way.Choice, "", () => HearAll, delegate { hear = Hear.Pc; prefs.Everything = false; prefs.Save(); heardNow(); }) { Tells = () => HearAllNote, Is = () => HearFor(shown()) == Hear.Pc && !prefs.Everything },
      new Option(Way.Choice, "", () => HearCall, delegate { hear = Hear.Pc; prefs.Everything = true; prefs.Save(); heardNow(); }) { Tells = () => HearCallNote, Is = () => HearFor(shown()) == Hear.Pc && prefs.Everything },
      With(new Option(Way.Choice, "", () => HearThis, delegate { hear = Hear.Shown; heardNow(); }) { Tells = () => HearThisNote, Is = () => HearFor(shown()) == Hear.Shown }, () => IsWindowSource(shown())),
      Picker(f, heardNow));
    f.Add("\uE790", () => T("Aparência", "Appearance"), () => T("As cores e o fundo da Telinha", "Telinha's colors and background"),
      open("\uE790", () => T("Tema", "Theme"), null, () => Look.Skin.Name, () => Skins().ToArray()),
      open("\uE706", () => T("Modo", "Mode"), null, () => Modes()[prefs.Theme], ModeList),
      flip("\uE771", () => T("Enfeites no fundo", "Background drawings"), null, () => prefs.Charms, Charm2),
      With(new Option(Way.Act, "\uE70F", () => T("Cores do tema", "Theme colors"), delegate { Shut(); Recolor(); }) { Tells = () => T("Abre ao lado, para você ver a mudança na hora.", "Opens to the side, so you see the change at once.") }, () => !Look.Contrast),
      open("\uE8B9", () => T("Imagem de fundo", "Background image"), () => T("Uma imagem sua. Ninguém mais vê.", "A picture of yours. Nobody else sees it."), () => Art.On ? T("ligada", "on") : T("nenhuma", "none"), () => Art.On ? ArtList() : new[] { SoftMenu.Item(T("Escolher imagem", "Choose image"), delegate { AskArt(); }, false, "\uE8B9") }),
      open("\uE72D", () => T("Trocar temas com amigos", "Share themes with friends"), null, null, ThemeFileList));
    f.Add("\uE713", () => T("Geral", "General"), () => T("O programa", "The program"),
      open(Icons.World, () => T("Idioma", "Language"), null, () => Language, Languages),
      flip("\uEA8F", () => T("Avisos sonoros", "Sound alerts"), () => T("Toca quando alguém entra, sai ou compartilha. Só você ouve.", "Plays when someone joins, leaves or shares. Only you hear it."), () => prefs.Sounds, delegate { prefs.Sounds = !prefs.Sounds; prefs.Save(); }),
      flip("\uE9D9", () => T("Mostrar FPS e conexão", "Show FPS and connection"), () => T("Números na sala, para achar travamentos.", "Numbers in the room, to track down stutter."), () => details, delegate { details = !details; ShowStatus(); }),
      new Option(Way.Act, "\uE72C", () => Updater.Found != "" ? news.Text : T("Procurar atualização", "Check for updates"), delegate { if (Updater.Found != "") Renew(); else LookForNews(); }) { Tells = () => about.Text, Ready = () => !checking && news.Enabled },
      new Option(Way.Act, "\uE73F", () => T("Esconder na bandeja", "Hide in tray"), delegate { ToTray(); }) { Tells = () => T("Continua aberta ao lado do relógio.", "Keeps running next to the clock.") });
    f.Hint = i => i == 1 ? T("O som da Telinha nunca vai junto. Discord aberto no navegador conta como navegador, então a chamada dele vai.", "Telinha's own sound is never included. Discord in a browser counts as the browser, so its call is heard.") : "";
    f.FormClosed += delegate { if (settings == f) settings = null; }; f.Fresh(); var a = Screen.FromControl(this).WorkingArea; f.Location = new Point(Math.Max(a.Left, Math.Min(a.Right - f.Width, Left + (Width - f.Width) / 2)), Math.Max(a.Top, Math.Min(a.Bottom - f.Height, Top + (Height - f.Height) / 2))); f.Show(this); Shield(); f.Tabs[0].Focus();
  }
  static Option With(Option o, Func<bool> fits) { o.Fits = fits; return o; }
  Option Picker(Options f, Action then) {
    Option o = null; o = new Option(Way.Choice, "", () => HearOne, delegate { SoftMenu.Drop(o, Programs(Windows(), HearFor(share == null ? null : current), then)).Closed += delegate { Later(delegate { if (settings == f) f.Fresh(); }); }; }) { Is = () => HearFor(share == null ? null : current) == Hear.Other, Tells = () => hear == Hear.Other ? Brief(heard.Name) + T(". Clique para trocar.", ". Click to change.") : HearOneNote }; return o;
  }
  // The same words here and where the person chooses what to share.
  static string HearAll { get { return T("Tudo, menos o Discord", "Everything except Discord"); } } static string HearAllNote { get { return T("Jogo, música e vídeos. A chamada do Discord não vai.", "Games, music and videos. Your Discord call stays out."); } }
  static string HearCall { get { return T("Tudo, com o Discord", "Everything, with Discord"); } } static string HearCallNote { get { return T("Quem assiste também ouve a sua chamada.", "Whoever watches also hears your call."); } }
  static string HearThis { get { return T("Só o programa que estou mostrando", "Only the program I am showing"); } } static string HearThisNote { get { return T("Por exemplo, só o jogo.", "For example, just the game."); } }
  static string HearOne { get { return T("Só um programa que eu escolher", "Only one program I choose"); } } static string HearOneNote { get { return T("Mesmo que ele não seja o que aparece na tela.", "Even if it is not the one on screen."); } }
  static string Brief(string s) { return s.Length > 42 ? s.Substring(0, 40) + "…" : s; }
  SoftMenu.Entry[] Programs(List<Source> windows, Hear k, Action then) { return windows.Count == 0 ? new[] { SoftMenu.Title(T("Nenhum programa aberto", "No programs open")) } : new[] { SoftMenu.Title(T("Som de qual programa?", "Sound from which program?")) }.Concat(windows.Take(14).Select(x => SoftMenu.Item(Brief(x.Name), delegate { hear = Hear.Other; heard = x; then(); }, k == Hear.Other && heard.Handle == x.Handle))).ToArray(); }
  SoftMenu.Entry[] Hearings(Source s, List<Source> windows, Action then) {
    var k = HearFor(s); var l = new List<SoftMenu.Entry> { SoftMenu.Title(T("O que os outros vão ouvir", "What others will hear")), Noted(SoftMenu.Item(HearAll, delegate { hear = Hear.Pc; prefs.Everything = false; prefs.Save(); then(); }, k == Hear.Pc && !prefs.Everything), HearAllNote), Noted(SoftMenu.Item(HearCall, delegate { hear = Hear.Pc; prefs.Everything = true; prefs.Save(); then(); }, k == Hear.Pc && prefs.Everything), HearCallNote) };
    if (IsWindowSource(s)) l.Add(Noted(SoftMenu.Item(HearThis, delegate { hear = Hear.Shown; then(); }, k == Hear.Shown), HearThisNote));
    l.Add(Noted(SoftMenu.Group(HearOne, "", "", Programs(windows, k, then)), k == Hear.Other ? Brief(heard.Name) : HearOneNote)); return l.ToArray();
  }
  static SoftMenu.Entry Noted(SoftMenu.Entry e, string note) { e.Note = note; return e; }
}
