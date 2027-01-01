using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.Serialization; using System.Runtime.Serialization.Json; using System.Security.Cryptography;
// Name and last five rooms, encrypted by Windows for this user only.
sealed class Prefs {
  public string Name = ""; public int Size = 1, Rate = 1, Volume = 100, Theme, Skin; public bool Charms = true; public bool Everything, Sounds = true, Mirror = true; public string Again = ""; public long AgainAt; public List<SavedRoom> Rooms = new List<SavedRoom>(); readonly string file, folder, before; readonly object gate = new object();
  // Versions 1.x had another name and kept other preferences. Only the name is brought over: their rooms do not work here.
  [DataContract] sealed class Old { [DataMember(Name = "name")] public string Name = null; }
  public Prefs(string folder) {
    this.folder = folder; file = Path.Combine(folder, "prefs.dat"); before = Path.Combine(Path.GetDirectoryName(folder), "P2PScreenShare", "preferences.dat");
    if (!File.Exists(file)) try { using (var m = new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(before), null, DataProtectionScope.CurrentUser))) { var o = (Old)new DataContractJsonSerializer(typeof(Old)).ReadObject(m); var n = o == null || o.Name == null ? "" : o.Name.Trim(); Name = n.Length > 24 ? n.Substring(0, 24) : n; } return; } catch (Exception e) { if (!(e is IOException || e is CryptographicException || e is SerializationException || e is UnauthorizedAccessException)) throw; }
    try { var i = new In(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)); int version = i.Byte(); if (version < 1 || version > 5) return; Name = i.Text(200); Size = Math.Min(2, i.Byte()); Rate = Math.Min(1, i.Byte()); if (version >= 2) { Volume = Math.Min(100, i.Byte()); Everything = i.Byte() == 1; } if (version >= 3) Theme = Math.Min(2, i.Byte()); if (version >= 4) { Skin = i.Byte(); Charms = i.Byte() == 1; } if (version >= 5) { Sounds = i.Byte() == 1; Mirror = i.Byte() == 1; Again = i.Text(46); AgainAt = i.Long(); }
      for (int n = i.Count(5); n > 0; n--) { var r = new SavedRoom { Code = i.Text(46), Name = i.Text(200), At = i.Long(), Own = i.Byte() == 1 }; if (i.Byte() == 1) { r.Pair = i.Bytes(); r.Box = i.Bytes(); } for (int k = i.Count(400); k > 0; k--) r.Records.Add(Record.Read(i)); if (Room.ReadCode(r.Code) == r.Code) Rooms.Add(r); }
    } catch (Exception e) { if (!(e is IOException || e is CryptographicException || e is InvalidDataException || e is UnauthorizedAccessException)) throw; }
  }
  public SavedRoom Find(string code) { lock (gate) return Rooms.FirstOrDefault(r => r.Code == code); }
  public void Keep(SavedRoom r) { lock (gate) { Rooms.RemoveAll(x => x.Code == r.Code); Rooms.Insert(0, r); if (Rooms.Count > 5) Rooms.RemoveRange(5, Rooms.Count - 5); } Save(); }
  public void Forget(string code) { lock (gate) Rooms.RemoveAll(x => x.Code == code); Save(); }
  public void Erase() { lock (gate) { Name = ""; Rooms.Clear(); Again = ""; foreach (var f in new[] { file, file + ".new", before }) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } foreach (var d in new[] { folder, Path.GetDirectoryName(before) }) try { Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
  public void Save() {
    lock (gate) { var o = new Out().Byte(5).Text(Name).Byte(Size).Byte(Rate).Byte(Volume).Byte(Everything ? 1 : 0).Byte(Theme).Byte(Skin).Byte(Charms ? 1 : 0).Byte(Sounds ? 1 : 0).Byte(Mirror ? 1 : 0).Text(Again).Long(AgainAt); In.PutCount(o, Rooms.Count); foreach (var r in Rooms) { o.Text(r.Code).Text(r.Name).Long(r.At).Byte(r.Own ? 1 : 0).Byte(r.Pair != null ? 1 : 0); if (r.Pair != null) o.Bytes(r.Pair).Bytes(r.Box); var l = r.Pair != null ? r.Records.Take(400).ToList() : new List<Record>(); In.PutCount(o, l.Count); foreach (var x in l) x.Write(o); }
      try { Directory.CreateDirectory(Path.GetDirectoryName(file)); var t = file + ".new"; File.WriteAllBytes(t, ProtectedData.Protect(o.Done(), null, DataProtectionScope.CurrentUser)); if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
  }
}
