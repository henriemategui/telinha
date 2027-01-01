// The room. Nobody runs it: everyone approved can approve and remove alone, without waiting for anyone else.
// - Entries and removals are signed records. Every app adds up the ones it receives, in any order, and reaches the same list.
// - An entry counts if its signatures lead back to the creator, whose id is in the code. A removal always wins.
// - Each person encrypts with their own key, handed to each approved person and replaced when someone leaves or is removed.
// - The key in the code only lets someone knock.
// Same rules as index.html, in a binary format. All of it runs on one thread.
using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.IO; using System.Linq; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions; using System.Threading;
sealed class Record {
  public string Id, By; public byte[] Box, Key, Sig; public string[] Ok; public long At;
  public void Write(Out o) { o.Byte(Ok != null ? 2 : 1).Text(Id).Long(At).Bytes(Key).Bytes(Sig); if (Ok == null) o.Bytes(Box); else { In.PutCount(o, Ok.Length); foreach (var x in Ok) o.Text(x); } }
  public static Record Read(In i) { var r = new Record(); int kind = i.Byte(); r.Id = Name(i); r.At = i.Long(); r.Key = i.Bytes(65); r.Sig = i.Bytes(64); if (kind == 1) { r.Box = i.Bytes(65); if (r.Box.Length != 65) throw new InvalidDataException(); } else if (kind == 2) { r.Ok = new string[i.Count(Room.MaxRecords)]; for (int n = 0; n < r.Ok.Length; n++) r.Ok[n] = Name(i); } else throw new InvalidDataException(); return r; }
  static string Name(In i) { var s = i.Text(24); if (!Room.IsId(s)) throw new InvalidDataException(); return s; }
  public byte[] Signed(string topic) { var o = new Out().Text(Ok != null ? "out" : "in").Text(topic).Text(Id).Long(At); if (Ok == null) o.Bytes(Box); else { In.PutCount(o, Ok.Length); foreach (var x in Ok) o.Text(x); } return o.Done(); }
}
sealed class SavedRoom { public string Code, Name = ""; public long At; public bool Own; public byte[] Pair, Box; public List<Record> Records = new List<Record>(); }
sealed class RoomView { public bool In, Online, Conflict; public string Notice = "", Problem = "", Code; public sealed class Person { public string Id, Name; public bool Me, Live, Cam, Hidden; } public List<Person> People = new List<Person>(), Waiting = new List<Person>(); }

sealed class Room : IDisposable {
  public const int MaxRecords = 100, MaxPeople = 16, MaxRate = 40, Version = 1; static readonly string[] Relays = { "wss://broker.emqx.io:8084/mqtt", "wss://broker.hivemq.com:8884/mqtt", "wss://test.mosquitto.org:8081/mqtt" };
  enum M { Knock = 1, Beacon, Grant, Key, Refused, Bye, Gone, Hello = 20, Records, Watch, Unwatch, Offer, Answer, Stop, CamOffer }
  public static bool IsId(string s) { return s.Length == 24 && Regex.IsMatch(s, @"^[A-Za-z0-9_-]{24}\z"); }
  public static string ReadCode(string s) { var m = Regex.Match(s ?? "", @"(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{46}(?![A-Za-z0-9_-])"); return m.Success ? m.Value : null; }
  static long Now { get { return (DateTime.UtcNow.Ticks - 621355968000000000) / 10000; } } static long Mono { get { return Clock.Now / 1000000; } }

  sealed class Person { public string Name; public bool Live, Cam, Cams; public long At; public byte[] Box; } sealed class TheirKey { public Aes256 Key; public long N; } sealed class Shown { public List<Record> List; public long At, Sent; } sealed class Request { public string Name; public long At; public byte[] Box; }
  readonly Dictionary<string, Record> entries = new Dictionary<string, Record>(), removals = new Dictionary<string, Record>(); Dictionary<string, byte[]> members = new Dictionary<string, byte[]>(); HashSet<string> gone = new HashSet<string>();
  readonly Dictionary<string, Person> people = new Dictionary<string, Person>(); readonly Dictionary<string, TheirKey> theirKeys = new Dictionary<string, TheirKey>(); readonly HashSet<string> away = new HashSet<string>(), hidden = new HashSet<string>(), notWatching = new HashSet<string>(); readonly Dictionary<string, Request> waiting = new Dictionary<string, Request>(); readonly Dictionary<string, Shown> beacons = new Dictionary<string, Shown>(); readonly Dictionary<string, long> sessions = new Dictionary<string, long>(), outSince = new Dictionary<string, long>(), ended = new Dictionary<string, long>(); readonly Dictionary<string, int> rate = new Dictionary<string, int>();
  readonly HashSet<string> seen = new HashSet<string>(); readonly Queue<string> seenOrder = new Queue<string>(); readonly Dictionary<string, string> proven = new Dictionary<string, string>(); readonly Dictionary<string, Action> often = new Dictionary<string, Action>();
  readonly BlockingCollection<Action> work = new BlockingCollection<Action>(); readonly List<Relay> relays = new List<Relay>(); readonly List<Timer> timers = new List<Timer>(); int pending; volatile bool closed; readonly long started = Now;
  CngKey pair, box; byte[] pub, boxPub, savedPair, savedBox; readonly string topic, creatorId, myName; readonly Aes256 doorKey; Aes256 myKey; byte[] myRaw; long myTurn, firstBeacon; string digest = "", notice = "", problem = ""; bool conflict; int turnedAway; bool live, cam; Mutex claim;
  public readonly string Code, Me; public event Action<RoomView> Changed; public event Action<string, bool> Sound; public Action<SavedRoom> Remember = delegate { }; readonly Hub hub;
  // Screens: the window decides what to do with them.
  public event Action<string, Link, string, bool> Incoming; public event Action<Link, bool> Outgoing; sealed class Pipe { public Link Link; public string Peer; public bool Out, Cam; } readonly Dictionary<string, Pipe> pipes = new Dictionary<string, Pipe>();

  public Room(string name, string code, SavedRoom saved) {
    myName = Clean(name); bool mine = false; if (saved != null && saved.Pair != null) { try { pair = Crypto.Load(saved.Pair); box = Crypto.Load(saved.Box); savedPair = saved.Pair; savedBox = saved.Box; mine = Reserve(Crypto.IdOf(Crypto.Public(pair))); } catch (CryptographicException) { } }
    if (!mine) { pair = Crypto.NewSigner(); box = Crypto.NewBox(); savedPair = Crypto.Save(pair); savedBox = Crypto.Save(box); } pub = Crypto.Public(pair); boxPub = Crypto.Public(box); Me = Crypto.IdOf(pub); if (!mine) Reserve(Me);
    Code = code ?? Crypto.B64(Crypto.Random(16)) + Me; creatorId = Code.Substring(22); var secret = Encoding.ASCII.GetBytes(Code.Substring(0, 22)); doorKey = new Aes256(Crypto.Hkdf(secret, "native 1 messages")); topic = "sala/" + BitConverter.ToString(Crypto.Hkdf(secret, "native 1 topic"), 0, 16).Replace("-", "").ToLowerInvariant();
    hub = new Hub(); start = delegate { var l = mine ? new List<Record>(saved.Records) : new List<Record>(); if (Me == creatorId) l.Add(Sign(new Record { Id = Me, Box = boxPub, At = Now })); if (l.Count > 0) EnterWith(l);
      foreach (var u in Relays) relays.Add(new Relay(u, topic, delegate { return Seal(M.Gone, "", null); }, Receive, delegate { Do(delegate { Announce(); Render(); }); })); Render(); };
  }
  readonly Action start; public void Open() { new Thread(Loop) { IsBackground = true, Name = "room" }.Start(); Do(start); timers.Add(new Timer(delegate { Do(delegate { Announce(); Prune(); rate.Clear(); turnedAway = 0; }); }, null, 10000, 10000)); }
  bool Reserve(string id) { bool fresh; var m = new Mutex(false, @"Local\P2PScreenShareNative-" + id, out fresh); if (fresh) claim = m; else m.Dispose(); return fresh; }
  void Loop() { try { foreach (var a in work.GetConsumingEnumerable()) try { a(); } catch (Exception e) { if (Log != null) Log(e); } } catch (ObjectDisposedException) { } } internal static Action<Exception> Log; internal static Action<string> Trace;
  void Do(Action a) { if (!closed) try { work.Add(a); } catch (InvalidOperationException) { } }
  void After(int ms, Action a) { Timer t = null; t = new Timer(delegate { Do(a); lock (timers) timers.Remove(t); t.Dispose(); }); lock (timers) timers.Add(t); t.Change(ms, Timeout.Infinite); }
  // At most one of each kind of answer per second, and one at the end.
  void Soon(string what, Action run) { if (often.ContainsKey(what)) { often[what] = run; return; } often[what] = null; After(1000, delegate { var again = often[what]; often.Remove(what); if (again != null) Soon(what, again); }); run(); }
  bool IsIn(string id) { return members.ContainsKey(id); }

  // ---------- records ----------
  Record Sign(Record r) { r.Key = pub; r.By = Me; r.Sig = Crypto.Sign(pair, r.Signed(topic)); return r; }
  bool Check(Record r, Func<string, bool> allowed = null) {
    var by = Crypto.IdOf(r.Key); if (allowed != null && !allowed(by)) return false;   // cheap check first: strangers cannot keep this PC busy
    var o = new Out(); r.Write(o); var k = Crypto.B64(Crypto.Sha(o.Done())); if (!proven.ContainsKey(k)) { if (!Crypto.Verify(r.Key, r.Signed(topic), r.Sig)) return false; if (proven.Count > 1000) proven.Clear(); proven[k] = by; } r.By = by; return true;
  }
  static int Order(byte[] a, byte[] b) { for (int i = 0; i < 64; i++) if (a[i] != b[i]) return a[i] - b[i]; return 0; }
  bool Put(Record r) {
    var map = r.Ok != null ? removals : entries; var k = r.By + ">" + r.Id; Record old; bool had = map.TryGetValue(k, out old); if (had && (old.At > r.At || old.At == r.At && Order(old.Sig, r.Sig) >= 0) || r.Ok != null && r.By == r.Id) return false;
    // Removing someone who got in must always be possible, so only declined strangers count towards the limit.
    if (!had && (r.Ok != null ? !entries.Values.Any(e => e.Id == r.Id) && map.Count >= MaxRecords * 3 : map.Count >= MaxRecords)) return false; map[k] = r; return true;
  }
  HashSet<string> Reach(Func<Record, bool> allowed) { var f = new HashSet<string> { creatorId }; for (bool grew = true; grew; ) { grew = false; foreach (var r in entries.Values) if (!f.Contains(r.Id) && f.Contains(r.By) && allowed(r)) { f.Add(r.Id); grew = true; } } return f; }
  // The same records always give the same answer, whatever order they arrived in.
  void WorkOut(out Dictionary<string, byte[]> found, out HashSet<string> removed) {
    var rooted = Reach(r => true); var why = new Dictionary<string, List<HashSet<string>>>(); foreach (var r in removals.Values) if (rooted.Contains(r.By)) { if (!why.ContainsKey(r.Id)) why[r.Id] = new List<HashSet<string>>(); why[r.Id].Add(new HashSet<string>(r.Ok)); }
    Func<Record, bool> fine = r => !why.ContainsKey(r.By) || why[r.By].All(ok => ok.Contains(r.Id)); var trusted = Reach(fine); var f = new Dictionary<string, byte[]>();
    foreach (var r in entries.Values.OrderBy(x => x.At).ThenBy(x => Crypto.B64(x.Sig), StringComparer.Ordinal)) if (trusted.Contains(r.By) && trusted.Contains(r.Id) && !why.ContainsKey(r.Id) && fine(r)) f[r.Id] = r.Box; found = f; removed = new HashSet<string>(why.Keys);
  }
  // Entries that can never count again make room for others, unless that person's removals still need them.
  void Tidy() { var rooted = Reach(r => true); var signers = new HashSet<string>(removals.Values.Select(r => r.By)); foreach (var k in entries.Where(e => !signers.Contains(e.Value.Id) && removals.Values.Any(r => r.Id == e.Value.By && rooted.Contains(r.By) && !r.Ok.Contains(e.Value.Id))).Select(e => e.Key).ToList()) entries.Remove(k); }
  // Two people may remove each other at the same moment. After that, removals signed by someone already out are worthless.
  bool TooLate(Record r) { long since; return r.Ok != null && gone.Contains(r.By) && Mono - (outSince.TryGetValue(r.By, out since) ? since : -100000) > 10000 && !removals.ContainsKey(r.By + ">" + r.Id); }
  void Refresh() {
    Tidy(); var before = members; bool wasIn = IsIn(Me); Dictionary<string, byte[]> found; HashSet<string> removed; WorkOut(out found, out removed); members = found; gone = removed; foreach (var id in gone) if (!outSince.ContainsKey(id)) outSince[id] = Mono;
    digest = Crypto.B64(Crypto.Sha(Encoding.ASCII.GetBytes(string.Join("", entries.Values.Concat(removals.Values).Select(r => Crypto.B64(r.Sig)).OrderBy(x => x, StringComparer.Ordinal)))));
    foreach (var id in waiting.Keys.Where(x => IsIn(x) || gone.Contains(x)).ToList()) waiting.Remove(id);
    if (wasIn && !IsIn(Me)) { KickedOut(true); return; } if (!IsIn(Me)) { Render(); return; }
    bool lost = false; foreach (var id in before.Keys) if (!IsIn(id)) { lost = true; theirKeys.Remove(id); away.Remove(id); Forget(id); }
    if (lost) { NewKey(); Beacon(); } else if (found.Keys.Any(x => !before.ContainsKey(x))) ShareKey(); Save(); Render();   // whoever was removed cannot read anything from here on
  }
  List<Record> EntriesTo(string id) { var l = new List<Record>(); var s = new HashSet<string>(); Action<string> climb = null; climb = delegate(string x) { if (!s.Add(x)) return; foreach (var r in entries.Values) if (r.Id == x) { if (r.By != x) climb(r.By); l.Add(r); } }; climb(id); return l; }   // signers first
  List<Record> Proof(string id) { var l = EntriesTo(id); var rooted = Reach(r => true); foreach (var r in removals.Values) if (rooted.Contains(r.Id) && rooted.Contains(r.By) && r.Id != id) { l.AddRange(EntriesTo(r.By)); l.AddRange(EntriesTo(r.Id)); l.Add(r); } return l.Distinct().ToList(); }
  bool Take(List<Record> list, bool doorOnly) {
    bool fresh = false; foreach (var r in list) {
      if (doorOnly && r.Ok != null) continue; if (!Check(r, doorOnly ? (Func<string, bool>)(by => by == creatorId || IsIn(by) || gone.Contains(by)) : null)) { if (doorOnly) break; continue; }
      if (!doorOnly) { fresh = !TooLate(r) && Put(r) || fresh; continue; }
      // From outside the room, only what someone in the room signed (or the creator coming back).
      if (r.By == r.Id ? r.Id == creatorId && !gone.Contains(r.Id) : IsIn(r.By)) if (Put(r)) { fresh = true; Refresh(); }
    }
    if (fresh && !doorOnly) Refresh(); return fresh;
  }
  static void PutList(Out o, IList<Record> l) { int n = Math.Min(l.Count, MaxRecords * 4); In.PutCount(o, n); for (int i = 0; i < n; i++) l[i].Write(o); }
  static List<Record> GetList(In i) { int n = i.Count(MaxRecords * 4); var l = new List<Record>(n); while (n-- > 0) l.Add(Record.Read(i)); return l; }
  void ShareRecords(List<Record> l = null) { l = l ?? entries.Values.Concat(removals.Values).ToList(); for (int i = 0; i < l.Count; i += 40) { var part = l.Skip(i).Take(40).ToList(); Send(M.Records, "", o => PutList(o, part)); } }

  // ---------- messages ----------
  // Packet: 12 random bytes + encrypted[ public key (65) + signature of those 12 and the text (64) + text ]
  byte[] Seal(M t, string to, Action<Out> body) {
    var o = new Out().Byte((int)t).Text(to).Long(started).Bytes(boxPub); if (t >= M.Hello) o.Text(myName).Byte(live ? 1 : 0); if (body != null) body(o); var text = o.Done(); var nonce = Crypto.Random(12); var sig = Crypto.Sign(pair, Join(nonce, text)); return (t >= M.Hello ? myKey : doorKey).Lock(Join(pub, sig, nonce, text));
  }
  static byte[] Join(params byte[][] p) { var r = new byte[p.Sum(x => x.Length)]; int n = 0; foreach (var x in p) { x.CopyTo(r, n); n += x.Length; } return r; } static byte[] Cut(byte[] b, int from, int n) { var r = new byte[n]; Buffer.BlockCopy(b, from, r, 0, n); return r; }
  void Send(M t, string to, Action<Out> body = null) { if (closed || t >= M.Hello && myKey == null) return; var s = Seal(t, to, body); foreach (var r in relays) r.Publish(s); }
  void Receive(byte[] d) { if (Interlocked.Increment(ref pending) > 300) { Interlocked.Decrement(ref pending); return; } Do(delegate { Interlocked.Decrement(ref pending); try { Open(d); } catch (InvalidDataException) { } catch (CryptographicException) { } catch (FormatException) { } }); }
  void Open(byte[] d) {
    if (d.Length < 200) return; string id = Crypto.B64(Cut(d, 0, 12)), owner = null; if (seen.Contains(id)) return; byte[] p = null; foreach (var k in theirKeys) if ((p = k.Value.Key.Unlock(d)) != null) { owner = k.Key; break; } if (p == null) p = doorKey.Unlock(d); if (p == null || p.Length < 145) return;
    byte[] raw = Cut(p, 0, 65), sig = Cut(p, 65, 64), signed = Cut(p, 129, p.Length - 129); var from = Crypto.IdOf(raw); if (from == Me || owner != null && owner != from) return; int n; rate.TryGetValue(from, out n); if (n >= (IsIn(from) ? MaxRate * 5 : MaxRate)) return; if (!Crypto.Verify(raw, signed, sig)) return;
    // Only now: a forged packet must not use up someone else's turn.
    id = "n" + Crypto.B64(Cut(signed, 0, 12)); if (!seen.Add(id)) return; seenOrder.Enqueue(id); var iv = Crypto.B64(Cut(d, 0, 12)); if (seen.Add(iv)) seenOrder.Enqueue(iv); while (seenOrder.Count > 20000) seen.Remove(seenOrder.Dequeue()); if (rate.Count > 5000) rate.Clear(); rate[from] = n + 1;
    var i = new In(Cut(signed, 12, signed.Length - 12)); var t = (M)i.Byte(); var to = i.Text(24); long s = i.Long(); var key = i.Bytes(65); if (key.Length != 65 || (t >= M.Hello) != (owner != null)) return; if (to != "" && to != Me) return; Handle(t, from, to, s, key, i);
  }
  byte[] Wrap(byte[] to, byte[] text) { using (var k = Crypto.Shared(box, to)) return k.Lock(text); } byte[] Unwrap(byte[] from, byte[] sealedText) { using (var k = Crypto.Shared(box, from)) return k.Unlock(sealedText); }
  static void PutBoxes(Out o, List<byte[]> l) { In.PutCount(o, l.Count); foreach (var b in l) o.Bytes(b); } static List<byte[]> GetBoxes(In i, int most) { int n = i.Count(most); var l = new List<byte[]>(n); while (n-- > 0) l.Add(i.Bytes(512)); return l; }
  byte[] OpenBox(byte[] from, List<byte[]> boxes) { if (boxes.Count == 0) return null; try { using (var k = Crypto.Shared(box, from)) foreach (var b in boxes) { var t = k.Unlock(b); if (t != null) return t; } } catch (CryptographicException) { } return null; }
  void NewKey() { myRaw = Crypto.Random(32); myTurn = Math.Max(Now, myTurn + 1); myKey = new Aes256(myRaw); ShareKey(); }
  // Each box opens for one person only, and nothing says whom it is for.
  void ShareKey() { if (!IsIn(Me) || myRaw == null) return; var text = new Out().Bytes(myRaw).Long(myTurn).Done(); var boxes = new List<byte[]>(); foreach (var m in members) if (m.Key != Me && !away.Contains(m.Key)) try { boxes.Add(Wrap(m.Value, text)); } catch (CryptographicException) { } if (boxes.Count > 0) { var l = EntriesTo(Me); Send(M.Key, "", o => { PutList(o, l); PutBoxes(o, boxes); }); } }

  // ---------- joining ----------
  // The last byte came with version 2.1 and older ones skip it: 1 knows about cameras, 2 has one on.
  void Hello(string to = "") { Send(M.Hello, to, o => o.Text(digest).Byte(cam ? 3 : 1)); }
  void Announce() { if (IsIn(Me)) { ShareKey(); Hello(); return; } if (notice != "") return; var name = Encoding.UTF8.GetBytes(myName); var who = new List<byte[]>(); foreach (var id in beacons.Keys.Where(IsIn).Take(MaxPeople)) try { who.Add(Wrap(members[id], name)); } catch (CryptographicException) { } Send(M.Knock, "", o => { o.Int(Version); PutBoxes(o, who); }); }
  void Beacon() { Soon("beacon", delegate { if (IsIn(Me)) Send(M.Beacon, "", o => { o.Long(Now).Int(Version); PutList(o, Proof(Me)); }); }); }
  void SawBeacon(string from, In i) {
    long at = i.Long(); int version = i.Int(); var got = GetList(i); var known = new HashSet<string> { creatorId }; var l = new List<Record>(); foreach (var r in got) { if (!Check(r, known.Contains)) break; l.Add(r); if (r.Ok == null) known.Add(r.Id); }
    if (!known.Contains(from) || beacons.Count >= 50 && !beacons.ContainsKey(from)) return; Shown old; if (beacons.TryGetValue(from, out old) && at < old.Sent) return; if (firstBeacon == 0) firstBeacon = Mono; beacons[from] = new Shown { List = l, At = Mono, Sent = at }; Listen(); if (!IsIn(from)) { Render(); return; }
    if (version != Version) { KickedOut(false, T("Esta sala usa outra versão do programa. Todos precisam da mesma.", "This room uses another version of the program. Everyone needs the same one.")); return; } Soon("knock", Announce);
  }
  // Outside, the list is rebuilt from what the people inside show. If they contradict each other, nobody is trusted.
  void Listen() { entries.Clear(); removals.Clear(); foreach (var b in beacons.ToList()) if (Mono - b.Value.At > 35000) beacons.Remove(b.Key); else foreach (var r in b.Value.List) Put(r); Refresh(); bool before = conflict; conflict = beacons.Count > 0 && !beacons.Keys.Any(IsIn); if (before && !conflict) Soon("knock", Announce); }
  void EnterWith(List<Record> l) { entries.Clear(); removals.Clear(); beacons.Clear(); outSince.Clear(); conflict = false; firstBeacon = 0; foreach (var r in l) if (Check(r)) Put(r); members = new Dictionary<string, byte[]>(); Dictionary<string, byte[]> f; HashSet<string> g; WorkOut(out f, out g); if (!f.ContainsKey(Me)) { Refresh(); return; } notice = ""; NewKey(); Refresh(); foreach (var id in gone) outSince[id] = -100000; Hello(); }
  // Someone removed could answer first, pretending to be the room. Waiting a moment lets the others contradict them.
  void Granted(string from, List<Record> l) { if (IsIn(Me) || notice != "") return; long wait = firstBeacon + 1500 - Mono; if (wait > 0) After((int)wait, delegate { Granted(from, l); }); else if (IsIn(from)) EnterWith(l); else Soon("knock", Announce); }
  void TurnAway(string id, IEnumerable<string> others = null) { var o = new HashSet<string>(others ?? new string[0]); var l = new List<Record>(); foreach (var r in removals.Values) if (r.Id == id || o.Contains(r.Id)) { l.AddRange(EntriesTo(r.By)); l.Add(r); } if (l.Count > 0 && ++turnedAway <= 8) Send(M.Refused, id, x => PutList(x, l)); }
  void WasRefused(string from, List<Record> l) { if (!IsIn(from)) return; if (l.Take(50).Any(r => r.Ok != null && r.Id == Me && Check(r) && !TooLate(r))) { KickedOut(IsIn(Me)); return; } if (IsIn(Me)) Take(l, false); }   // only from someone in the room, showing the signed removal
  void KickedOut(bool wasInside, string why = null) {
    bool had = myRaw != null; notice = why ?? (wasInside ? T("Você foi removido da sala.", "You were removed from the room.") : T("Seu pedido para entrar foi recusado.", "Your request to join was declined.")); live = cam = false; waiting.Clear(); entries.Clear(); removals.Clear(); theirKeys.Clear(); away.Clear(); beacons.Clear(); outSince.Clear(); members = new Dictionary<string, byte[]>(); gone = new HashSet<string>(); myKey = null; myRaw = null; conflict = false; foreach (var id in people.Keys.ToList()) Forget(id); foreach (var s in pipes.Keys.ToList()) Drop(s); if (had) Save(); Render();
  }
  void Knocked(string from, byte[] theirBox, In i) {
    int version = i.Int(); var who = GetBoxes(i, MaxPeople); if (IsIn(from)) { Soon("grant" + from, delegate { Grant(from); away.Remove(from); ShareKey(); Hello(); }); return; } if (gone.Contains(from)) { TurnAway(from); return; } var b = version == Version ? OpenBox(theirBox, who) : null; if (b == null || b.Length > 200) { Beacon(); return; }   // does not know me yet, so could not tell me the name
    bool isNew = !waiting.ContainsKey(from); if (isNew && waiting.Count >= 8) return; var n = Clean(Encoding.UTF8.GetString(b)); if (people.Values.Select(p => p.Name).Concat(new[] { myName }).Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase))) n += T(" (outra pessoa com nome igual)", " (someone else with the same name)"); waiting[from] = new Request { Name = n, At = Mono, Box = theirBox }; if (isNew && Sound != null) Sound("request", live); Render();
  }
  void Grant(string id) { var l = EntriesTo(id); l.AddRange(Proof(Me)); Send(M.Grant, id, o => PutList(o, l)); }
  public void Decide(string id, bool allow) { Do(delegate { Request p; if (!waiting.TryGetValue(id, out p) || !IsIn(Me)) return; if (!allow) { RemoveNow(id); return; } if (people.Count >= MaxPeople - 1 || entries.Count >= MaxRecords) { problem = T("A sala está cheia.", "The room is full."); Render(); return; } waiting.Remove(id); if (gone.Contains(id)) return; var r = Sign(new Record { Id = id, Box = p.Box, At = Now }); Put(r); Grant(id); Refresh(); ShareRecords(new List<Record> { r }); Hello(); }); }
  public void Remove(string id) { Do(delegate { RemoveNow(id); }); }
  // Removing someone and declining a request are the same thing. Those they let in stay only if present, where everyone can see them.
  void RemoveNow(string id) { if (!IsIn(Me) || id == Me) return; var r = Sign(new Record { Id = id, Ok = entries.Values.Where(e => e.By == id && (e.Id == Me || people.ContainsKey(e.Id))).Select(e => e.Id).Distinct().ToArray(), At = Now }); var chain = EntriesTo(id); if (!Put(r)) { waiting.Remove(id); var l = EntriesTo(Me); l.Add(r); Send(M.Refused, id, o => PutList(o, l)); Render(); return; } Refresh(); chain.Add(r); ShareRecords(chain); TurnAway(id); Hello(); }
  void GotKey(string from, long s, byte[] theirBox, In i) {
    var l = GetList(i); var boxes = GetBoxes(i, MaxRecords); Take(l, true); if (!IsIn(from)) { TurnAway(from, l.Select(r => r.Id)); return; } long last; bool had = sessions.TryGetValue(from, out last); if (had && s < last) return; if (had && s > last) { theirKeys.Remove(from); Forget(from); } sessions[from] = s;
    bool back = away.Remove(from); var b = OpenBox(theirBox, boxes); if (b != null) { var k = new In(b); var raw = k.Bytes(32); long n = k.Long(); TheirKey old; if (!theirKeys.TryGetValue(from, out old) || n > old.N) theirKeys[from] = new TheirKey { Key = new Aes256(raw), N = n }; } if (back || b == null || !people.ContainsKey(from)) Soon("key" + from, delegate { ShareKey(); Hello(); });
  }
  static readonly Regex odd = new Regex(@"[\p{Cc}\p{Cf}\p{Co}\p{Cn}\p{Zl}\p{Zp}]"); internal static string Clean(string n) { n = odd.Replace(n ?? "", "").Trim(); if (n.Length > 24) n = n.Substring(0, char.IsHighSurrogate(n[23]) ? 23 : 24); return n == "" ? T("Sem nome", "No name") : n; }
  void Prune() { foreach (var w in waiting.Where(x => Mono - x.Value.At > 35000).Select(x => x.Key).ToList()) waiting.Remove(w); bool old = false; foreach (var b in beacons.Where(x => Mono - x.Value.At > 35000).Select(x => x.Key).ToList()) { beacons.Remove(b); old = true; } if (old && !IsIn(Me)) Listen(); foreach (var p in people.Where(x => Mono - x.Value.At > 35000 && !pipes.Values.Any(l => l.Peer == x.Key && l.Link.Connected)).Select(x => x.Key).ToList()) Forget(p); Render(); }
  void Forget(string id) { if (people.Remove(id) && Sound != null && IsIn(Me)) Sound("leave", live); notWatching.Remove(id); foreach (var s in pipes.Where(x => x.Value.Peer == id).Select(x => x.Key).ToList()) Drop(s); }

  void Handle(M t, string from, string to, long s, byte[] theirBox, In i) {
    long done; if (ended.TryGetValue(from, out done) && s <= done) return;   // said goodbye: whatever arrives late is old
    long known; bool stale = sessions.TryGetValue(from, out known) && known != s;
#if TEST
    if (Trace != null && (t == M.Bye || t == M.Gone)) Trace(myName + " ouviu " + t + " de " + (people.ContainsKey(from) ? people[from].Name : from) + " stale " + stale);
#endif
    if (t == M.Bye) { if (stale) return; if (ended.Count > 1000) ended.Clear(); ended[from] = s; waiting.Remove(from); if (!IsIn(Me)) { if (beacons.Remove(from)) Listen(); Render(); return; } Forget(from); if (IsIn(from) && away.Add(from)) { theirKeys.Remove(from); NewKey(); Hello(); } Render(); return; }
    if (t == M.Gone) { if (stale) return; waiting.Remove(from); if (!IsIn(Me) && beacons.Remove(from)) Listen(); Person g; if (people.TryGetValue(from, out g)) { g.At = -100000; After(4000, Prune); } Render(); return; }   // may be just one relay: wait for a sign of life
    if (!IsIn(Me)) { if (notice != "") return; if (t == M.Beacon) SawBeacon(from, i); else if (t == M.Grant && to == Me) Granted(from, GetList(i)); else if (t == M.Refused && to == Me) WasRefused(from, GetList(i)); return; }
    if (t == M.Knock) { Knocked(from, theirBox, i); return; } if (t == M.Key) { GotKey(from, s, theirBox, i); return; } if (t == M.Refused) { if (to == Me) WasRefused(from, GetList(i)); return; } if (t < M.Hello || !IsIn(from)) return;
    var name = i.Text(200); bool on = i.Byte() == 1; Person p; bool isNew = !people.TryGetValue(from, out p), was = p != null && p.Live; if (isNew) people[from] = p = new Person { Name = Clean(name) }; p.Live = on; p.At = Mono; p.Box = theirBox; if (isNew) { Save(); if (Sound != null) Sound("join", live); } if (on != was && Sound != null) Sound(on ? "screen" : "stop", live);
    if (!on) foreach (var x in pipes.Where(x => !x.Value.Out && !x.Value.Cam && x.Value.Peer == from).Select(x => x.Key).ToList()) Drop(x); Render(); if (isNew && to == "") Hello(from);
    if (t == M.Hello) { if (i.Text(64) != digest) Soon("records", delegate { ShareRecords(); }); int extra = i.More ? i.Byte() : 0; p.Cams = (extra & 1) != 0; SawCamera(from, p, (extra & 2) != 0); Offer(from); Offer(from, true); } else if (t == M.Records) { if (Take(GetList(i), false) && IsIn(Me)) Soon("hello", delegate { Hello(); }); }
    else if (t == M.Watch) { notWatching.Remove(from); Offer(from); Offer(from, true); } else if (t == M.Unwatch) { notWatching.Add(from); foreach (var x in pipes.Where(x => x.Value.Out && x.Value.Peer == from).Select(x => x.Key).ToList()) Drop(x); }
    else if (t == M.Offer && to == Me) GotOffer(from, p, i.Text(24), i.Bytes(4096), false); else if (t == M.CamOffer && to == Me) { SawCamera(from, p, true); GotOffer(from, p, i.Text(24), i.Bytes(4096), true); } else if (t == M.Answer && to == Me) { var sid = i.Text(24); var b = i.Bytes(4096); Pipe q; if (pipes.TryGetValue(sid, out q) && q.Out && q.Peer == from) { var x = Unwrap(theirBox, b); if (x != null) q.Link.Try(Hub.GetPlaces(new In(x))); } }
    else if (t == M.Stop) { var sid = i.Text(24); Pipe q; if (pipes.TryGetValue(sid, out q) && q.Peer == from) Drop(sid); }
  }

  void SawCamera(string from, Person p, bool on) { if (p.Cam == on) return; p.Cam = on; if (!on) foreach (var x in pipes.Where(x => !x.Value.Out && x.Value.Cam && x.Value.Peer == from).Select(x => x.Key).ToList()) Drop(x); if (Sound != null) Sound(on ? "screen" : "stop", live); Render(); }

  // ---------- screens and cameras: one direct connection per viewer for each ----------
  void Offer(string to, bool camera = false) {
    Person p; if (!(camera ? cam : live) || !IsIn(to) || !people.TryGetValue(to, out p) || camera && !p.Cams || notWatching.Contains(to) || pipes.Values.Any(x => x.Out && x.Cam == camera && x.Peer == to)) return; var sid = Crypto.B64(Crypto.Random(18)); var key = Crypto.Random(32); var l = hub.Add(key, true); pipes[sid] = new Pipe { Link = l, Peer = to, Out = true, Cam = camera }; Wire(sid, l, to); if (Outgoing != null) Outgoing(l, camera);
    hub.Places(delegate(List<System.Net.IPEndPoint> mine) { Do(delegate { if (!pipes.ContainsKey(sid) || !people.ContainsKey(to)) return; var o = new Out().Bytes(key); Hub.PutPlaces(o, mine); var b = Wrap(people[to].Box, o.Done()); Send(camera ? M.CamOffer : M.Offer, to, x => x.Text(sid).Bytes(b)); }); });
  }
  void GotOffer(string from, Person p, string sid, byte[] b, bool camera) {
    if (!IsId(sid) || pipes.ContainsKey(sid) || !(camera ? p.Cam : p.Live)) return; if (hidden.Contains(from)) { Send(M.Unwatch, from); return; } var t = Unwrap(p.Box, b); if (t == null) return; var i = new In(t); var key = i.Bytes(32); var places = Hub.GetPlaces(i); foreach (var x in pipes.Where(x => !x.Value.Out && x.Value.Cam == camera && x.Value.Peer == from).Select(x => x.Key).ToList()) Drop(x); var l = hub.Add(key, false); pipes[sid] = new Pipe { Link = l, Peer = from, Cam = camera }; Wire(sid, l, from); if (Incoming != null) Incoming(from, l, p.Name, camera); l.Try(places);
    hub.Places(delegate(List<System.Net.IPEndPoint> mine) { Do(delegate { if (!pipes.ContainsKey(sid) || !people.ContainsKey(from)) return; var o = new Out(); Hub.PutPlaces(o, mine); var a = Wrap(people[from].Box, o.Done()); Send(M.Answer, from, x => x.Text(sid).Bytes(a)); }); });
  }
  void Wire(string sid, Link l, string peer) { l.Up += delegate { Do(delegate { problem = ""; Render(); }); }; l.Down += delegate(bool never) { Do(delegate { Pipe q; if (!pipes.TryGetValue(sid, out q)) return; if (never && l.Tried) problem = T("Não consegui ligar direto com ", "Could not connect directly to ") + (people.ContainsKey(peer) ? people[peer].Name : "?") + T(". A rede de um dos lados bloqueia conexões diretas.", ". One side's network blocks direct connections."); Drop(sid); Render(); }); }; }
  void Drop(string sid) { Pipe q; if (!pipes.TryGetValue(sid, out q)) return; pipes.Remove(sid); q.Link.Close(); }
  public void SetLive(bool on) { Do(delegate { if (!IsIn(Me)) on = false; live = on; if (!on) foreach (var s in pipes.Where(x => x.Value.Out && !x.Value.Cam).Select(x => x.Key).ToList()) Drop(s); Hello(); if (on) foreach (var id in people.Keys.ToList()) Offer(id); Render(); }); }
  public void SetCam(bool on) { Do(delegate { if (!IsIn(Me)) on = false; cam = on; if (!on) foreach (var s in pipes.Where(x => x.Value.Out && x.Value.Cam).Select(x => x.Key).ToList()) Drop(s); Hello(); if (on) foreach (var id in people.Keys.ToList()) Offer(id, true); Render(); }); }
  public void Watch(string id, bool on) { Do(delegate { if (on) hidden.Remove(id); else hidden.Add(id); Send(on ? M.Watch : M.Unwatch, id); if (!on) foreach (var s in pipes.Where(x => !x.Value.Out && x.Value.Peer == id).Select(x => x.Key).ToList()) Drop(s); Render(); }); }

  void Save() { string first; Person c; first = people.TryGetValue(creatorId, out c) ? c.Name : people.Values.Select(p => p.Name).FirstOrDefault() ?? ""; Remember(new SavedRoom { Code = Code, At = Now, Own = Me == creatorId && IsIn(Me), Name = first, Pair = IsIn(Me) ? savedPair : null, Box = IsIn(Me) ? savedBox : null, Records = entries.Values.Concat(removals.Values).ToList() }); }
  void Render() {
    if (Changed == null || closed) return; var v = new RoomView { In = IsIn(Me), Online = relays.Any(r => r.Ready), Conflict = conflict, Notice = notice, Problem = problem, Code = Code }; if (v.In) v.People.Add(new RoomView.Person { Id = Me, Name = myName, Me = true, Live = live, Cam = cam }); foreach (var p in people) v.People.Add(new RoomView.Person { Id = p.Key, Name = p.Value.Name, Live = p.Value.Live, Cam = p.Value.Cam, Hidden = hidden.Contains(p.Key) }); foreach (var w in waiting) v.Waiting.Add(new RoomView.Person { Id = w.Key, Name = w.Value.Name }); Changed(v);
  }
#if TEST
  static readonly bool system = Environment.GetEnvironmentVariable("P2P_PT") != null;
#else
  static readonly bool system = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";
#endif
  // Every text used so far is remembered with its pair, so the language can change with the window open.
  static volatile bool pt = system; static readonly ConcurrentDictionary<string, string[]> pairs = new ConcurrentDictionary<string, string[]>();
  internal static string T(string p, string e) { if (!pairs.ContainsKey(p) || !pairs.ContainsKey(e)) pairs[p] = pairs[e] = new[] { p, e }; return pt ? p : e; }
  internal static string Again(string s) { string[] x; return s != null && pairs.TryGetValue(s, out x) ? x[pt ? 0 : 1] : s; }
  internal static void Speak(int language) { pt = language == 0 ? system : language == 1; }   // 0 follows Windows, 1 Portuguese, 2 English
  public void Dispose() {
    if (closed) return; var done = new ManualResetEvent(false); Do(delegate { try { foreach (var s in pipes.Keys.ToList()) Drop(s); var m = Seal(M.Bye, "", null); System.Threading.Tasks.Task.WaitAll(relays.Select(r => r.Publish(m)).ToArray(), 700); } finally { closed = true; done.Set(); } }); done.WaitOne(1500); closed = true; lock (timers) foreach (var t in timers.ToList()) t.Dispose(); System.Threading.Tasks.Task.WaitAll(relays.Select(r => r.Close()).ToArray(), 1000); hub.Dispose(); work.CompleteAdding(); if (claim != null) claim.Dispose();
  }
}
