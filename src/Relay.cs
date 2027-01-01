using System; using System.Collections.Generic; using System.Net.WebSockets; using System.Text; using System.Threading; using System.Threading.Tasks;
// Public meeting point (MQTT over an encrypted WebSocket). It only passes sealed messages along.
sealed class Relay {
  static Relay() { System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12; System.Net.ServicePointManager.DefaultConnectionLimit = 64; }
  readonly string url, topic; readonly Func<byte[]> will; readonly Action<byte[]> got; readonly Action changed; readonly CancellationTokenSource end = new CancellationTokenSource(); ClientWebSocket ws; Task tail = Task.FromResult(0); int queued; readonly object gate = new object(); public volatile bool Ready;
  public Relay(string url, string topic, Func<byte[]> will, Action<byte[]> got, Action changed) { this.url = url; this.topic = topic; this.will = will; this.got = got; this.changed = changed; Task.Run((Func<Task>)Run); }
  static void Str(List<byte> o, byte[] b) { o.Add((byte)(b.Length >> 8)); o.Add((byte)b.Length); o.AddRange(b); }
  static byte[] Packet(byte type, List<byte> body) { var o = new List<byte> { type }; int n = body.Count; do { o.Add((byte)(n % 128 | (n > 127 ? 128 : 0))); n >>= 7; } while (n > 0); o.AddRange(body); return o.ToArray(); }
  Task Write(ClientWebSocket to, byte[] p) {
    lock (gate) { if (queued > 400) return tail; queued++; tail = tail.ContinueWith(delegate { try { if (to.State == WebSocketState.Open) to.SendAsync(new ArraySegment<byte>(p), WebSocketMessageType.Binary, true, end.Token).Wait(8000); } catch (Exception) { try { to.Abort(); } catch { } } finally { Interlocked.Decrement(ref queued); } }, TaskScheduler.Default); return tail; }
  }
  public Task Publish(byte[] m) { var to = ws; if (!Ready || to == null) return Task.FromResult(0); var b = new List<byte>(); Str(b, Encoding.ASCII.GetBytes(topic)); b.AddRange(m); return Write(to, Packet(0x30, b)); }
  async Task Run() {
    int wait = 1000; while (!end.IsCancellationRequested) {
      try { using (var s = new ClientWebSocket()) {
        s.Options.AddSubProtocol("mqtt"); s.Options.KeepAliveInterval = TimeSpan.FromSeconds(30); var join = s.ConnectAsync(new Uri(url), end.Token); if (await Task.WhenAny(join, Task.Delay(10000)) != join) { s.Abort(); throw new TimeoutException(); } await join; ws = s;
        var b = new List<byte>(); Str(b, Encoding.ASCII.GetBytes("MQTT")); b.AddRange(new byte[] { 4, 6, 0, 120 }); Str(b, Encoding.ASCII.GetBytes("t" + Crypto.B64(Crypto.Random(12)))); Str(b, Encoding.ASCII.GetBytes(topic)); Str(b, will()); var hi = Write(s, Packet(0x10, b));
        using (new Timer(delegate { Write(s, new byte[] { 0xC0, 0 }); }, null, 30000, 30000)) {
          var buf = new byte[16384]; var held = new byte[0]; long skip = 0; while (s.State == WebSocketState.Open) {
            var r = await s.ReceiveAsync(new ArraySegment<byte>(buf), end.Token); if (r.MessageType == WebSocketMessageType.Close) break; int from = (int)Math.Min(skip, r.Count); skip -= from; var j = new byte[held.Length + r.Count - from]; held.CopyTo(j, 0); Buffer.BlockCopy(buf, from, j, held.Length, r.Count - from); held = j; int at = 0;
            while (held.Length - at > 1) {
              int i = at + 1, shift = 0; long len = 0; bool whole = false; while (i < held.Length) { byte c = held[i++]; len += (long)(c & 127) << shift; shift += 7; if ((c & 128) == 0) { whole = true; break; } if (shift > 21) throw new Exception("not MQTT"); } if (!whole) break;
              if (len > 65536) { long here = Math.Min(len, held.Length - i); skip = len - here; at = i + (int)here; continue; } if (held.Length - i < len) break;
              int type = held[at] >> 4; bool stored = (held[at] & 1) != 0; var p = new byte[len]; Buffer.BlockCopy(held, i, p, 0, (int)len); at = i + (int)len;
              if (type == 2) { if (len < 2 || p[1] != 0) throw new Exception("refused"); var q = new List<byte> { 0, 1 }; Str(q, Encoding.ASCII.GetBytes(topic)); q.Add(0); var t = Write(s, Packet(0x82, q)); }
              if (type == 9 && len > 2 && p[2] != 128) { wait = 1000; Ready = true; changed(); }
              if (type == 3 && !stored && len > 2) { int n = 2 + (p[0] << 8 | p[1]); if (n < len) { var m = new byte[len - n]; Buffer.BlockCopy(p, n, m, 0, m.Length); got(m); } }
            }
            if (at > 0) { var k = new byte[held.Length - at]; Buffer.BlockCopy(held, at, k, 0, k.Length); held = k; }
          }
        }
      } } catch (Exception e) { if (Room.Trace != null) Room.Trace(url + ": " + e.GetBaseException().Message); }
      Ready = false; ws = null; if (end.IsCancellationRequested) return; changed(); try { await Task.Delay(wait, end.Token); } catch (OperationCanceledException) { return; } wait = Math.Min(wait * 2, 30000);
    }
  }
  // Lets what was sent arrive before hanging up.
  public Task Close() { var s = ws; var t = Ready ? Write(s, new byte[] { 0xE0, 0 }).ContinueWith(delegate { try { s.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", end.Token).Wait(400); Thread.Sleep(50); } catch (Exception) { } }) : Task.FromResult(0); return t.ContinueWith(delegate { end.Cancel(); }); }
}
