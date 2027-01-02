// Direct connection between two PCs over UDP. Both send at the same time, which opens the way through their routers.
using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.IO; using System.Linq; using System.Net; using System.Net.NetworkInformation; using System.Net.Sockets; using System.Runtime.InteropServices; using System.Threading;
// AES-256-GCM. Each side and each packet uses a different number, never repeated with the same key.
// Packet: connection (8) + number (8) + encrypted text + seal (16).
sealed unsafe class Seal : IDisposable {
  public const int Head = 16, Extra = 32; IntPtr key; readonly byte mine, theirs; long sent, top; readonly ulong[] seen = new ulong[32]; readonly object gate = new object(); public long Top { get { return top; } } public long Count;
  public Seal(byte[] secret, byte mine, byte theirs) { this.mine = mine; this.theirs = theirs; key = Bcrypt.Key(secret); }
  static void Nonce(byte* n, byte side, long c) { *(int*)n = side; *(long*)(n + 4) = c; }
  public int Close(byte[] b, int n) { lock (gate) { if (key == IntPtr.Zero) return 0; long c = ++sent; byte* m = stackalloc byte[88], iv = stackalloc byte[12]; int d; fixed (byte* p = b) { *(long*)(p + 8) = c; Nonce(iv, mine, c); Bcrypt.Info(m, iv, p + Head + n); if (Bcrypt.BCryptEncrypt(key, p + Head, n, m, IntPtr.Zero, 0, p + Head, n, out d, 0) != 0) throw new Exception("encrypt"); } return n + Extra; } }
  // Returns the size of the text, or -1 for anything forged or repeated.
  public int Open(byte[] b, int size) {
    lock (gate) { int n = size - Extra; if (n < 1 || key == IntPtr.Zero) return -1; byte* m = stackalloc byte[88], iv = stackalloc byte[12]; int d; long c;
      fixed (byte* p = b) { c = *(long*)(p + 8); if (c <= 0 || c <= top - 1984 || c <= top && (seen[(c >> 6) & 31] >> (int)(c & 63) & 1) != 0) return -1; Nonce(iv, theirs, c); Bcrypt.Info(m, iv, p + Head + n); if (Bcrypt.BCryptDecrypt(key, p + Head, n, m, IntPtr.Zero, 0, p + Head, n, out d, 0) != 0) return -1; }
      if (c > top) { for (long w = (top >> 6) + 1; w <= c >> 6 && w <= (top >> 6) + 32; w++) seen[w & 31] = 0; top = c; } seen[(c >> 6) & 31] |= 1UL << (int)(c & 63); Count++; return n; }
  }
  public void Dispose() { lock (gate) { if (key != IntPtr.Zero) Bcrypt.BCryptDestroyKey(key); key = IntPtr.Zero; } }
}
// One connection to one person.
sealed class Link {
  sealed class Path { public IPEndPoint To; public long Heard, Asked; public double Rtt = 1e9; }
  const long Ms = 1000000; readonly Hub hub; public readonly long Id; readonly Seal seal; readonly List<Path> paths = new List<Path>(); volatile Path best; readonly byte[] b = new byte[64]; readonly object gate = new object(); readonly long born = Clock.Now; long heard, upAt, pinged; volatile bool closed; bool everUp; public volatile bool Tried; public readonly bool First;
  public event Action Up, Closed; public event Action<bool> Down; public Action<byte[], int> Packet; public Action<long> Tick; public bool IsClosed { get { return closed; } } public bool Connected { get { return best != null && !closed; } } public double Rtt { get { var x = best; return x == null ? 0 : x.Rtt; } } public Seal Numbers { get { return seal; } } public string Route { get { var x = best; return x == null ? "" : x.To.Address.IsIPv4MappedToIPv6 || x.To.AddressFamily == AddressFamily.InterNetwork ? "IPv4" : "IPv6"; } }
  public Link(Hub h, byte[] key, bool first) { hub = h; First = first; Id = BitConverter.ToInt64(Crypto.Hkdf(key, "id"), 0); seal = new Seal(Crypto.Hkdf(key, "data"), (byte)(first ? 1 : 2), (byte)(first ? 2 : 1)); }
  public void Try(List<IPEndPoint> places) { lock (gate) { Tried = true; foreach (var p in places) AddPath(p); pinged = 0; } }
  Path AddPath(IPEndPoint p) { foreach (var x in paths) if (x.To.Equals(p)) return x; if (paths.Count >= 24) return null; var n = new Path { To = p }; paths.Add(n); return n; }
  // b: the text starts at Seal.Head and there is room for the seal after it.
  public int Send(byte[] buffer, int n) { var p = best; return p == null || closed ? 0 : SendTo(buffer, n, p.To); }
  int SendTo(byte[] buffer, int n, IPEndPoint to) { BitConverter.GetBytes(Id).CopyTo(buffer, 0); int size = seal.Close(buffer, n); if (size > 0) hub.Send(buffer, size, to); return size; }
  void Ping(Path p, long now) { p.Asked = now; b[Seal.Head] = 5; BitConverter.GetBytes(now).CopyTo(b, Seal.Head + 1); SendTo(b, 9, p.To); }
  public void Got(byte[] r, int size, IPEndPoint from) {
    int n = seal.Open(r, size); if (n < 1 || closed) return; long now = Clock.Now; heard = now; int t = r[Seal.Head]; bool up = false;
    if (t == 5 && n == 9) { lock (gate) { AddPath(from); r[Seal.Head] = 6; SendTo(r, 9, from); } }
    else if (t == 6 && n == 9) { lock (gate) { var p = AddPath(from); double ms = (now - BitConverter.ToInt64(r, Seal.Head + 1)) / 1e6; if (p == null || ms < 0 || ms > 5000) return; p.Heard = now; p.Rtt = p.Rtt > 1e8 ? ms : p.Rtt * 0.8 + ms * 0.2; if (best == null) { best = p; upAt = now; up = !everUp; everUp = true; } else if (p != best && (p.Rtt < best.Rtt * 0.7 || now - best.Heard > 3000 * Ms)) best = p; } if (up) Hub.Note("ligou " + (First ? "envia" : "recebe")); if (up && Up != null) Up(); }
    else { var k = Packet; if (k != null) k(r, n); }
  }
  public void Beat(long now) {
    if (closed) return; var k = Tick; if (k != null) k(now); bool dead = false;
    lock (gate) {
      var x = best; if (x != null && now - x.Heard > 4000 * Ms) { best = x = null; upAt = now; }   // the way closed: look for another
      if (x == null || now - upAt < 1500 * Ms) { if (now - pinged > (now - Math.Max(born, upAt) < 4000 * Ms ? 100 : 500) * Ms) { pinged = now; foreach (var p in paths) Ping(p, now); } } else if (now - x.Asked > 300 * Ms) Ping(x, now);
      dead = x == null && now - Math.Max(born, heard) > 15000 * Ms;
    }
    if (dead) { bool never = !everUp; Close(); if (Down != null) Down(never); }
  }
  public void Close() { if (closed) return; closed = true; hub.Forget(this); if (Closed != null) Closed(); seal.Dispose(); }
}
// The one network socket, shared by every connection.
sealed class Hub : IDisposable {
  [System.Diagnostics.Conditional("TEST")] public static void Note(string s) { var t = Room.Trace; if (t != null) t(DateTime.Now.ToString("ss.fff ") + s); }
  readonly Socket s; readonly bool six; readonly ConcurrentDictionary<long, Link> links = new ConcurrentDictionary<long, Link>(); volatile bool stop; readonly Thread loop; readonly object gate = new object(); static readonly string[] Stun = { "stun.l.google.com:19302", "stun.cloudflare.com:3478" };
  readonly Dictionary<IPEndPoint, byte[]> asked = new Dictionary<IPEndPoint, byte[]>(); readonly List<IPEndPoint> outside = new List<IPEndPoint>(); long outsideAt; List<Action<List<IPEndPoint>>> waiting; readonly int port; readonly byte[] r = new byte[2048];
  public Hub() {
    try { s = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp) { DualMode = true }; s.Bind(new IPEndPoint(IPAddress.IPv6Any, 0)); six = true; } catch (SocketException) { if (s != null) s.Close(); s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); s.Bind(new IPEndPoint(IPAddress.Any, 0)); }
    s.IOControl(unchecked((int)0x9800000C), new byte[4], null); s.SendBufferSize = s.ReceiveBufferSize = 2 << 20; port = ((IPEndPoint)s.LocalEndPoint).Port; loop = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "network" }; loop.Start();
  }
  public Link Add(byte[] key, bool first) { var l = new Link(this, key, first); links[l.Id] = l; return l; } public void Forget(Link l) { Link x; links.TryRemove(l.Id, out x); }
  IPEndPoint Fit(IPEndPoint p) { bool v6 = p.AddressFamily == AddressFamily.InterNetworkV6; if (six) return v6 ? p : new IPEndPoint(p.Address.MapToIPv6(), p.Port); return !v6 ? p : p.Address.IsIPv4MappedToIPv6 ? new IPEndPoint(p.Address.MapToIPv4(), p.Port) : null; }
#if TEST
  // Pretends to be a worse network: returns the delay in ms, or -1 to lose the packet.
  public static Func<int, double> Simulate; readonly List<KeyValuePair<long, Action>> late = new List<KeyValuePair<long, Action>>(); Thread slow;
  public void Send(byte[] b, int n, IPEndPoint to) {
    var f = Simulate; if (f == null) { Now(b, n, to); return; } double ms; lock (late) ms = f(n); if (ms < 0) return; var c = new byte[n]; Buffer.BlockCopy(b, 0, c, 0, n); long at = Clock.Now + (long)(ms * 1e6);
    lock (late) { int i = late.Count; while (i > 0 && late[i - 1].Key > at) i--; late.Insert(i, new KeyValuePair<long, Action>(at, delegate { Now(c, n, to); })); if (slow == null) { slow = new Thread(delegate() { while (!stop) { Thread.Sleep(1); while (true) { Action a = null; lock (late) if (late.Count > 0 && late[0].Key <= Clock.Now) { a = late[0].Value; late.RemoveAt(0); } if (a == null) break; a(); } } }) { IsBackground = true }; slow.Start(); } }
  }
  void Now(byte[] b, int n, IPEndPoint to)
#else
  public void Send(byte[] b, int n, IPEndPoint to)
#endif
  { to = Fit(to); if (to == null) return; try { s.SendTo(b, 0, n, SocketFlags.None, to); } catch (SocketException) { } catch (ObjectDisposedException) { } }
  void Loop() {
    long beat = 0; EndPoint from = new IPEndPoint(six ? IPAddress.IPv6Any : IPAddress.Any, 0); while (!stop) {
      try { if (s.Poll(links.IsEmpty ? 50000 : 4000, SelectMode.SelectRead)) { int n = s.ReceiveFrom(r, ref from); Link l; if (n >= 20) { if (links.TryGetValue(BitConverter.ToInt64(r, 0), out l)) l.Got(r, n, (IPEndPoint)from); else if (r[0] == 1 && r[1] == 1) Answered(r, n, (IPEndPoint)from); } } } catch (SocketException) { } catch (ObjectDisposedException) { return; } catch (Exception e) { if (Room.Log != null) Room.Log(e); }
      long now = Clock.Now; if (now - beat > 4000000 && (now - beat > 30000000 || !s.Poll(0, SelectMode.SelectRead))) {   // first read what already arrived, or it would look lost
        beat = now; foreach (var x in links) try { x.Value.Beat(now); } catch (Exception e) { if (Room.Log != null) Room.Log(e); } }
    }
  }
  // ---------- where this PC can be reached ----------
  public void Places(Action<List<IPEndPoint>> ready) {
    lock (gate) { if (outside.Count > 0 && Clock.Now - outsideAt < 20000000000L) { } else { if (waiting != null) { waiting.Add(ready); return; } waiting = new List<Action<List<IPEndPoint>>> { ready }; ready = null; asked.Clear(); outside.Clear(); } }
    if (ready != null) { ready(Mine()); return; }
    new Thread(delegate() {
      foreach (var a in Stun) { var h = a; new Thread(delegate() { try { var q = h.Split(':'); var all = new Dictionary<IPEndPoint, byte[]>(); foreach (var ip in Dns.GetHostAddresses(q[0]).GroupBy(x => x.AddressFamily).Select(g => g.First())) { var to = Fit(new IPEndPoint(ip, int.Parse(q[1]))); if (to == null) continue; var m = new byte[20]; m[1] = 1; m[4] = 0x21; m[5] = 0x12; m[6] = 0xA4; m[7] = 0x42; Crypto.Random(12).CopyTo(m, 8); all[to] = m; lock (gate) asked[to] = m; } for (int i = 0; i < 4; i++) { foreach (var x in all) Send(x.Value, 20, x.Key); Thread.Sleep(150); } } catch (SocketException) { } }) { IsBackground = true }.Start(); }
      for (int i = 0; i < 30 && !stop; i++) { Thread.Sleep(50); lock (gate) if (outside.Count > 0 && (outside.Any(IsV4) && Clock.Now - outsideAt > 150000000L || Clock.Now - outsideAt > 800000000L)) break; /* IPv4 matters most: many homes have no IPv6 */ }
      List<Action<List<IPEndPoint>>> w; lock (gate) { w = waiting; waiting = null; } var mine = Mine(); foreach (var x in w) x(mine);
    }) { IsBackground = true }.Start();
  }
  void Answered(byte[] m, int n, IPEndPoint from) {
    lock (gate) { byte[] q; if (!asked.TryGetValue(from, out q)) return; for (int i = 4; i < 20; i++) if (m[i] != q[i]) return; int end = Math.Min(n, 20 + (m[2] << 8 | m[3]));
      for (int at = 20; at + 4 <= end; ) { int type = m[at] << 8 | m[at + 1], len = m[at + 2] << 8 | m[at + 3]; at += 4; if (at + len > end) return; if (type == 0x20 && len >= 8) { int size = m[at + 1] == 1 ? 4 : m[at + 1] == 2 ? 16 : 0; if (size == 0 || len < 4 + size) return; var a = new byte[size]; for (int i = 0; i < size; i++) a[i] = (byte)(m[at + 4 + i] ^ q[4 + i]); var p = new IPEndPoint(new IPAddress(a), (m[at + 2] << 8 | m[at + 3]) ^ 0x2112); if (!outside.Contains(p)) { if (outside.Count == 0) outsideAt = Clock.Now; outside.Add(p); } return; } at += len + 3 & ~3; } }
  }
  List<IPEndPoint> Mine() {
    var l = new List<IPEndPoint>(); try { foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; var p = n.GetIPProperties(); if (p.GatewayAddresses.Count == 0) continue; foreach (var u in p.UnicastAddresses) if (Usable(u.Address) && (six || u.Address.AddressFamily == AddressFamily.InterNetwork)) l.Add(new IPEndPoint(u.Address, port)); } } catch (NetworkInformationException) { }
    l = l.Take(8).ToList(); lock (gate) foreach (var p in outside) if (!l.Contains(p)) l.Add(p); return l;
  }
  static bool IsV4(IPEndPoint p) { return p.AddressFamily == AddressFamily.InterNetwork || p.Address.IsIPv4MappedToIPv6; }
  static bool Usable(IPAddress a) { var b = a.GetAddressBytes(); if (b.Length == 4) return b[0] != 0 && b[0] != 127 && b[0] < 224 && !(b[0] == 169 && b[1] == 254); return (b[0] & 0xE0) == 0x20 || (b[0] & 0xFE) == 0xFC; }   // never this PC itself, nor groups
  public static void PutPlaces(Out o, List<IPEndPoint> l) { o.Byte(Math.Min(12, l.Count)); foreach (var p in l.Take(12)) o.Bytes(p.Address.GetAddressBytes()).Int(p.Port); }
  public static List<IPEndPoint> GetPlaces(In i) { int n = i.Byte(); if (n > 12) throw new InvalidDataException(); var l = new List<IPEndPoint>(); while (n-- > 0) { var a = i.Bytes(16); int p = i.Int(); if (a.Length != 4 && a.Length != 16 || p < 1 || p > 65535) throw new InvalidDataException(); var ip = new IPAddress(a); if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4(); if (Usable(ip)) { var e = new IPEndPoint(ip, p); l.Add(e.AddressFamily == AddressFamily.InterNetwork && Socket.OSSupportsIPv6 ? new IPEndPoint(ip.MapToIPv6(), p) : e); } } return l; }
  public void Dispose() { stop = true; foreach (var l in links.Values.ToList()) l.Close(); s.Close(); if (Thread.CurrentThread != loop) loop.Join(500); }
}
static class Wire { public const int Chunk = 1130, Head = 26; }   // 1204 bytes at most: fits any connection
// Sends frames in small, evenly spaced pieces, repeats the lost ones and finds out how much the connection can take.
sealed class Sending : IDisposable {
  [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms); [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
  struct Bit { public uint F; public int I; } sealed class Kept { public byte[] D; public long[] Sent; public bool Key; public long Stamp; public int W, H; }
  public readonly Link Link; readonly Kept[] kept = new Kept[128]; readonly Queue<Bit> fresh = new Queue<Bit>(), again = new Queue<Bit>(); readonly byte[] b = new byte[1300]; uint id; volatile bool stop; readonly object gate = new object(); volatile Action wantKey; bool skipping = true; long keyAt, slowed; volatile int max; public volatile Share Owner; public double Rate; public long Bytes, Repeated, Skipped; public double Loss; double usual; public int Queueing;
  public Sending(Link l, int max, Action wantKey) { Link = l; this.max = max; this.wantKey = wantKey; Rate = Math.Min(max, 5e6); l.Packet = Got; l.Up += Key; l.Closed += Dispose; new Thread(Pace) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "sending" }.Start(); }
  // Another screen takes over the same connection. Nothing of it goes out before its first full frame.
  public void Aim(Share owner, int most, Action key) { Owner = owner; lock (gate) { skipping = true; wantKey = key; Rate = Rate >= max * 0.95 ? Math.Min(most, Math.Max(Rate, 5e6)) : Math.Min(most, Rate); max = most; } }
  void Key() { long now = Clock.Now; lock (gate) { if (now - keyAt < 300000000) return; keyAt = now; } wantKey(); }
  public void Frame(byte[] d, bool key, long stamp, int w, int h) {
    bool ask = false; lock (gate) { if (stop || !Link.Connected) { skipping = true; return; }
      double behind = fresh.Count * 8.0 * Wire.Chunk, most = Math.Max(3e6, Rate);   // about 0.45 s of sending
      if (behind > most && !key) { if (!skipping) Skipped++; skipping = true; } if (key) { skipping = false; if (behind > most / 3) fresh.Clear(); } if (skipping) ask = behind < most / 3;
      else { id++; kept[id & 127] = new Kept { D = d, Sent = new long[(d.Length + Wire.Chunk - 1) / Wire.Chunk], Key = key, Stamp = stamp, W = w, H = h }; int n = (d.Length + Wire.Chunk - 1) / Wire.Chunk; for (int i = 0; i < n; i++) fresh.Enqueue(new Bit { F = id, I = i }); } } if (ask) Key();
  }
  void Pace() {
    timeBeginPeriod(1); long last = Clock.Now, said = 0; double budget = 0; try { while (!stop) {
      bool idle; lock (gate) idle = fresh.Count == 0 && again.Count == 0; Thread.Sleep(idle ? 2 : 1); long now = Clock.Now; lock (gate) { double pace = Math.Max(Rate * 2.2, 3e6) / 8e9; budget = Math.Min(budget + (now - last) * pace, Math.Max(6000, pace * 25e6)); last = now; while (budget > 0 && (again.Count > 0 || fresh.Count > 0)) { var x = again.Count > 0 ? again.Dequeue() : fresh.Dequeue(); budget -= Piece(x); } if (id > 0 && now - said > 40000000) { said = now; b[Seal.Head] = 4; BitConverter.GetBytes(id).CopyTo(b, Seal.Head + 1); Bytes += Link.Send(b, 5); } }
    } } finally { timeEndPeriod(1); }
  }
  unsafe int Piece(Bit x) {
    var k = kept[x.F & 127]; if (k == null || id - x.F >= 128) return 0; int n = (k.D.Length + Wire.Chunk - 1) / Wire.Chunk, len = Math.Min(Wire.Chunk, k.D.Length - x.I * Wire.Chunk);
    fixed (byte* q = b) { var p = q + Seal.Head; p[0] = 1; *(uint*)(p + 1) = x.F; *(ushort*)(p + 5) = (ushort)x.I; *(ushort*)(p + 7) = (ushort)n; p[9] = (byte)(k.Key ? 1 : 0); *(ushort*)(p + 10) = (ushort)k.W; *(ushort*)(p + 12) = (ushort)k.H; *(long*)(p + 14) = k.Stamp; *(int*)(p + 22) = unchecked((int)(Clock.Now / 1000)); } Buffer.BlockCopy(k.D, x.I * Wire.Chunk, b, Seal.Head + Wire.Head, len); k.Sent[x.I] = Clock.Now; int sent = Link.Send(b, Wire.Head + len); Bytes += sent; return sent;
  }
  // Sound goes out at once, ahead of the picture. Each packet also carries the piece before it; on bad networks it goes twice.
  readonly byte[] sb = new byte[1300]; public void Sound(byte[] now, byte[] before, uint number, bool last) {
    if (before != null && now.Length + before.Length > 1140) { Sound(before, null, number - 1, false); before = null; }
    if (stop || !Link.Connected) return; lock (sb) { for (int k = Loss > 0.02 ? 2 : 1; k > 0; k--) { int q = Seal.Head, n = 8 + now.Length; sb[q] = 8; BitConverter.GetBytes(number).CopyTo(sb, q + 1); sb[q + 5] = (byte)(last ? 1 : 0); BitConverter.GetBytes((ushort)now.Length).CopyTo(sb, q + 6); now.CopyTo(sb, q + 8); if (before != null) { before.CopyTo(sb, q + n); n += before.Length; } Bytes += Link.Send(sb, n); } }
  }
  void Repeat(uint f, int i, long[] sent, long recent) { if (sent[i] == 0 || sent[i] > recent) return; sent[i] = 0; again.Enqueue(new Bit { F = f, I = i }); Repeated++; }
  void Got(byte[] r, int n) {
    int o = Seal.Head; if (r[o] == 3) { lock (gate) skipping = true; Key(); }
    if (r[o] == 2 && n >= 7) lock (gate) { uint f = BitConverter.ToUInt32(r, o + 1); int c = BitConverter.ToUInt16(r, o + 5); if (f == 0 || f > id || id - f >= 128 || kept[f & 127] == null || again.Count > 3000) return; int all = (kept[f & 127].D.Length + Wire.Chunk - 1) / Wire.Chunk; var sent = kept[f & 127].Sent; long recent = Clock.Now - (long)(Link.Rtt * 1e6) - 5000000;   // not sent yet, or still on its way when this was asked
      if (c == 0xffff) { for (int i = 0; i < all; i++) Repeat(f, i, sent, recent); } else for (int k = 0; k < c && 7 + 2 * k + 2 <= n; k++) { int i = BitConverter.ToUInt16(r, o + 7 + 2 * k); if (i < all) Repeat(f, i, sent, recent); } }
    if (r[o] == 7 && n >= 17) lock (gate) {   // what arrived in the last 100 ms
      int got = BitConverter.ToInt32(r, o + 1), due = BitConverter.ToInt32(r, o + 5), late = BitConverter.ToInt32(r, o + 9); double rate = BitConverter.ToInt32(r, o + 13); if (got < 0 || due < got || rate < 0) return; if (due > 0) Loss = Loss * 0.8 + (due - got) / (double)due * 0.2; Queueing = late; long now = Clock.Now;
      // Loss that stays the same when sending less comes from the network itself (Wi-Fi, for example), not from too much video.
      usual = Math.Min(0.2, Loss < usual ? Loss : usual + (Loss - usual) * 0.04); if (Loss > usual * 1.3 + 0.07 || late > 60) { if (now - slowed > 300000000) { slowed = now; Rate = Math.Max(400000, Math.Min(Rate * 0.8, Math.Max(rate * 0.9, Rate * 0.5))); } } else if (late < 25 && Loss < usual + 0.04 && now - slowed > 800000000) Rate = Math.Min(max, Math.Min(Rate * 1.03, Math.Max(Rate, rate * 1.6 + 500000)));
    }
  }
  public void Dispose() { stop = true; }
}
sealed class Receiving : IDisposable {
  sealed class Part { public byte[] Data; public bool[] Got; public int Count, Size, W, H, Max = -1; public bool Key; public long Born, Asked, Last; public bool Done { get { return Got != null && Count == Got.Length; } } }
  public delegate void FrameReady(byte[] d, int n, int w, int h);
  public readonly Link Link; public volatile FrameReady Ready; public volatile Action<byte[], int, int> Sound; readonly Dictionary<uint, Part> parts = new Dictionary<uint, Part>(); uint next = 1, newest; bool needKey = true; long asked, reported, baseAt, lastNew; readonly byte[] o = new byte[1300]; public int Frames, Skips; readonly BlockingCollection<Part> ripe = new BlockingCollection<Part>(); long lastTop, lastCount, arrived; int low = int.MaxValue, floor, floorNext; bool hasFloor; public long Bytes; int held;
  public Receiving(Link l) { Hub.Note("recebendo"); Link = l; l.Packet = Take; l.Tick = Beat; l.Closed += Dispose; new Thread(delegate() { foreach (var p in ripe.GetConsumingEnumerable()) { while (Ready == null && !ripe.IsAddingCompleted) Thread.Sleep(5); var r = Ready;   // the first frame must not be lost
      if (r != null) try { r(p.Data, p.Size, p.W, p.H); } catch (Exception e) { if (Room.Log != null) Room.Log(e); } } }) { IsBackground = true, Name = "decoding" }.Start(); }
  public void Again() { needKey = true; }   // the picture broke: ask for a full frame
  void Take(byte[] r, int n) {
    int q = Seal.Head; Bytes += n; arrived += n + Seal.Extra; if (r[q] == 8) { var s = Sound; if (s != null) s(r, q + 1, n - 1); return; } if (r[q] == 4 && n >= 5) { uint l = BitConverter.ToUInt32(r, q + 1); if (l > newest && l - newest < 128 && !needKey) newest = l; return; }
    if (r[q] != 1 || n <= Wire.Head) return; uint f = BitConverter.ToUInt32(r, q + 1); int i = BitConverter.ToUInt16(r, q + 5), c = BitConverter.ToUInt16(r, q + 7), len = n - Wire.Head; int d = unchecked((int)(Clock.Now / 1000) - BitConverter.ToInt32(r, q + 22)); if (!hasFloor) { hasFloor = true; floor = floorNext = d; baseAt = Clock.Now; } if (low == int.MaxValue || unchecked(d - low) < 0) low = d;
    if (c < 1 || c > 4000 || i >= c || len > Wire.Chunk || i < c - 1 && len != Wire.Chunk || f < next) return; if (f - next >= 128) { needKey = true; parts.Clear(); held = 0; next = f; }   // too far behind: start again at a full frame
    Part p; if (!parts.TryGetValue(f, out p)) parts[f] = p = new Part { Born = Clock.Now }; if (p.Got == null) { if (held + c > 20000) return; held += c; p.Got = new bool[c]; p.Data = new byte[c * Wire.Chunk]; p.Key = (r[q + 9] & 1) != 0; p.W = BitConverter.ToUInt16(r, q + 10); p.H = BitConverter.ToUInt16(r, q + 12); }
    if (p.Got.Length != c || p.Got[i]) return; p.Got[i] = true; p.Count++; p.Last = Clock.Now; if (i > p.Max) p.Max = i; if (f >= newest) lastNew = Clock.Now; Buffer.BlockCopy(r, q + Wire.Head, p.Data, i * Wire.Chunk, len); if (i == c - 1) p.Size = i * Wire.Chunk + len; if (f > newest) newest = f; Deliver();
  }
  void Let(uint f) { Part p; if (parts.TryGetValue(f, out p)) { if (p.Got != null) held -= p.Got.Length; parts.Remove(f); } }
  void Deliver() {
    if (needKey) { uint best = 0; foreach (var k in parts) if (k.Value.Done && k.Value.Key && k.Key >= best) best = k.Key; if (best == 0) return; for (uint f = next; f < best; f++) Let(f); next = best; needKey = false; }
    else if (!parts.ContainsKey(next) || !parts[next].Done) { uint full = 0; foreach (var k in parts) if (k.Key > next && k.Value.Done && k.Value.Key && k.Key > full) full = k.Key; if (full != 0) { for (uint f = next; f < full; f++) Let(f); next = full; } }   // a full frame already arrived: no need to wait for older ones
    Part p; while (parts.TryGetValue(next, out p) && p.Done) { Let(next++); Frames++; if (Frames == 1) Hub.Note("primeiro quadro completo"); if (ripe.Count < 60 && !ripe.IsAddingCompleted) try { ripe.Add(p); } catch (InvalidOperationException) { } else needKey = true; }
  }
  void Beat(long now) {
    if (!Link.Connected) return; double rtt = Math.Min(400, Link.Rtt); int q = Seal.Head;
    if (now - reported > 100000000) { var s = Link.Numbers; long top = s.Top, count = s.Count; int late = 0; if (low != int.MaxValue) { if (unchecked(low - floor) < 0) floor = low; if (unchecked(low - floorNext) < 0) floorNext = low; if (now - baseAt > 10000000000L) { baseAt = now; floor = floorNext; floorNext = low; } late = Math.Max(0, unchecked(low - floor) / 1000); } low = int.MaxValue; int due = (int)Math.Max(0, top - lastTop), got = (int)Math.Min(due, count - lastCount); int bps = (int)Math.Min(1e9, arrived * 8e9 / (now - reported)); arrived = 0; lastTop = top; lastCount = count; bool first = reported == 0; reported = now; if (!first) { o[q] = 7; BitConverter.GetBytes(got).CopyTo(o, q + 1); BitConverter.GetBytes(due).CopyTo(o, q + 5); BitConverter.GetBytes(late).CopyTo(o, q + 9); BitConverter.GetBytes(bps).CopyTo(o, q + 13); Link.Send(o, 17); } }
    if (needKey && now - asked > (300 + rtt) * 1e6) { asked = now; o[q] = 3; Link.Send(o, 1); }
    if (newest >= next && newest - next < 128) for (uint f = next; f <= newest; f++) {
      Part p; if (!parts.TryGetValue(f, out p)) parts[f] = p = new Part { Born = now }; if (p.Done || now - p.Born < 8000000 || now - p.Asked < Math.Max(25, rtt * 1.3) * 1e6) continue; if (needKey && !p.Key) continue;
      if (!needKey && f == next && now - Math.Max(p.Born, p.Last) > (400 + 2 * rtt) * 1e6) { needKey = true; Skips++; return; }
      p.Asked = now; o[q] = 2; BitConverter.GetBytes(f).CopyTo(o, q + 1); int c = 0, end = p.Got == null ? 0 : f < newest || now - lastNew > 15000000 ? p.Got.Length : p.Max;   // the end of the newest frame may still be on its way
      for (int i = 0; i < end && c < 500; i++) if (!p.Got[i]) { BitConverter.GetBytes((ushort)i).CopyTo(o, q + 7 + 2 * c); c++; } BitConverter.GetBytes((ushort)(p.Got == null ? 0xffff : c)).CopyTo(o, q + 5); if (c > 0 || p.Got == null) Link.Send(o, 7 + 2 * c); else p.Asked = 0;
    }
  }
  public void Dispose() { try { ripe.CompleteAdding(); } catch (ObjectDisposedException) { } }
}
