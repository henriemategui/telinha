using System; using System.Collections.Generic; using System.IO; using System.Net; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions; using System.Threading;
// New versions come from the repository. Only files signed with the publisher's key are accepted, and never an older version.
// The names P2PScreenShare stay because versions 1.x, which had that name, look for them.
static class Updater {
  public const string AppVersion = "2.1.0";
  const string Repository = "henriemategui/telinha";      // owner/name on GitHub; empty = never checks for updates
  const string PublicKey = "<RSAKeyValue><Modulus>xEfjmEVO7x/KMmOGCtujA+r9FiF2xG+1Q95I3JPs8ztWv8+st3f+1pRKYBm5pZoNL8mxYCeUXrAWW7lc3/DinYyCH3MiMjvX2vekp46JRsYIoXKGGw78+TzrgzQ6qjbyUmCBWg81ailzn4fQK5pcGHYq1vxdO5RTrk3KTDmjIhs4ZBCtzAwPTF4I07t00CuSts2OSXHicmIaHECfCpcIa7HOajY/DRP5Zg58QO8+my8iWQXBHxziIRWpc+zTYSlnncp9b2IvjF3sBOEtkFTbqxYdUxljXq44BtbS0IMMSe70PIK4L+kE28b/SiVjlQhenBm7RAPaffnXpOEP7rka1sQxqijiCYZ+vCr4T2zvBA4iPgBP3BnADqhdso1GzloyCuVO5josmnmjRMVD3bbjde31eKT4Ez6/jlwINfRMeBZNIK9Yrxf525lO7sP1wC+1iVmBkL0rLoCGQCIQLY7rWBDgxhT1GY2yhqXUIbKywKP7cMPLW5h8t3Syh5A+fdoJ</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";     // only accepts versions signed by the matching private key
  public static volatile string Found = ""; public static string Next; static string hash; static readonly object gate = new object();
  static string Base { get {
#if TEST
    return Environment.GetEnvironmentVariable("P2P_UPDATE") ?? "";
#else
    return Repository == "" ? "" : "https://raw.githubusercontent.com/" + Repository + "/main/dist/";
#endif
  } }
  static string Key { get {
#if TEST
    return Environment.GetEnvironmentVariable("P2P_KEY") ?? PublicKey;
#else
    return PublicKey;
#endif
  } }
  static byte[] Download(string url, int limit, string accept = null) {
    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; var q = (HttpWebRequest)WebRequest.Create(url); q.AllowAutoRedirect = false; q.Timeout = q.ReadWriteTimeout = 15000; q.UserAgent = "P2PScreenShare"; q.Accept = accept;
    using (var r = (HttpWebResponse)q.GetResponse()) using (var i = r.GetResponseStream()) using (var o = new MemoryStream()) { if (r.StatusCode != HttpStatusCode.OK) throw new WebException("unexpected response from GitHub"); var b = new byte[65536]; int n; while ((n = i.Read(b, 0, b.Length)) > 0) { o.Write(b, 0, n); if (o.Length > limit) throw new WebException("file too large"); } return o.ToArray(); }
  }
  // GitHub keeps serving old copies of a branch for about 5 minutes. The address of the newest commit has no old copies.
  static string Files() {
    var url = Base; try { var c = Encoding.ASCII.GetString(Download("https://api.github.com/repos/" + Repository + "/commits/main", 4096, "application/vnd.github.sha")).Trim(); if (Regex.IsMatch(c, @"^[0-9a-f]{40}\z")) url = url.Replace("/main/", "/" + c + "/"); } catch (WebException) { } catch (IOException) { } return url;   // too many questions from this network: use the branch
  }
  // update.txt: version, SHA-256 of the .exe and a signature over both, one per line. True when the answer could be trusted.
  public static bool Check() {
    if (Base == "") return false; try {
      var l = Encoding.ASCII.GetString(Download(Files() + "update.txt", 4096)).Replace("\r", "").Split('\n'); if (l.Length < 3 || !Regex.IsMatch(l[0], @"^\d{1,5}\.\d{1,5}\.\d{1,5}\z") || !Regex.IsMatch(l[1], @"^[0-9a-f]{64}\z")) return false;
      using (var rsa = new RSACng()) { rsa.FromXmlString(Key); if (!rsa.VerifyData(Encoding.ASCII.GetBytes("P2PScreenShare|" + l[0] + "|" + l[1]), Convert.FromBase64String(l[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pss)) return false; }
      if (new Version(l[0]) > new Version(AppVersion)) lock (gate) { hash = l[1]; Found = l[0]; } return true;
    } catch (WebException) { } catch (IOException) { } catch (FormatException) { } catch (CryptographicException) { } return false;
  }
  // Swaps the .exe. The new one starts when this one closes.
  public static void Install(string exe) {
    lock (gate) {
      if (Next != null || Found == "") return; var b = Download(Files() + "P2PScreenShare.exe", 50000000); using (var s = SHA256.Create()) if (BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant() != hash) throw new InvalidDataException(Room.T("O arquivo baixado não confere. Tente de novo em alguns minutos.", "The downloaded file does not match. Try again in a few minutes."));
      string folder = Path.GetDirectoryName(exe), renamed = Path.Combine(folder, "Telinha-" + Found + ".exe"), fresh = exe + ".new", old = exe + ".old";
      if (File.Exists(exe + ".config") || File.Exists(renamed + ".config")) throw new IOException("unexpected .config file");   // .NET obeys a file with this name next to the program. We never create one.
      File.Delete(old); File.WriteAllBytes(fresh, b); try { File.Move(exe, old); } catch { File.Delete(fresh); throw; }   // Windows allows renaming a running program
      var next = Regex.IsMatch(Path.GetFileName(exe), @"^(P2PScreenShare|Telinha)-\d+\.\d+\.\d+\.exe\z") && !File.Exists(renamed) ? renamed : exe;   // a name with the version in it follows the version
      try { File.Move(fresh, next); } catch { File.Move(old, exe); File.Delete(fresh); throw; } Next = next;
    }
  }
  static IEnumerable<string> Previous(string exe) { yield return exe + ".old"; foreach (var f in Directory.GetFiles(Path.GetDirectoryName(exe), "*.exe.old")) if (Regex.IsMatch(Path.GetFileName(f), @"^(P2PScreenShare|Telinha)-\d+\.\d+\.\d+\.exe\.old\z")) yield return f; }
  public static void Start(string exe, Action found) {
    new Thread(delegate() {
      foreach (var f in Previous(exe)) for (int i = 0; i < 50 && File.Exists(f); i++) try { File.Delete(f); } catch (IOException) { Thread.Sleep(200); } catch (UnauthorizedAccessException) { Thread.Sleep(200); }   // the previous version may still be closing
      while (Base != "") { Check(); if (Found != "") found(); Thread.Sleep(30 * 60 * 1000); }
    }) { IsBackground = true, Name = "update" }.Start();
  }
}
