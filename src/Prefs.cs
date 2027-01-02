using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.Serialization; using System.Runtime.Serialization.Json; using System.Security.Cryptography;
// Name and last five rooms, encrypted by Windows for this user only.
sealed class Prefs {
  public string Name = ""; public int Size = 1, Rate = 1, Volume = 100, Theme, Skin, Language; public bool Charms = true; public bool Everything, Sounds = true, Mirror = true, Shield; public string Camera = ""; public string Again = ""; public long AgainAt; public List<SavedRoom> Rooms = new List<SavedRoom>(); readonly string file, folder, before; readonly object gate = new object();
  // Versions 1.x had another name and kept other preferences. Only the name is brought over: their rooms do not work here.
  [DataContract] sealed class Old { [DataMember(Name = "name")] public string Name = null; }
  // How loud each person was left, newest first. The id only holds within one room, so the name helps to find the same friend in another.
  sealed class Loud { public string Id, Name; public int Level; public bool Mute; } readonly List<Loud> louds = new List<Loud>(); bool unsaved;
  // "here" are the people in the room: two with the same name never share a volume.
  public int LevelOf(string id, string name, ICollection<string> here) { var l = Find(id, name, here); return l == null ? Volume : l.Level; } public bool MutedOf(string id, string name, ICollection<string> here) { var l = Find(id, name, here); return l != null && l.Mute; }
  Loud Find(string id, string name, ICollection<string> here) { lock (gate) return louds.FirstOrDefault(x => x.Id == id) ?? louds.FirstOrDefault(x => name != "" && !here.Contains(x.Id) && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)); }
  public void SetLevel(string id, string name, int level, bool mute) { lock (gate) { louds.RemoveAll(x => x.Id == id); louds.Insert(0, new Loud { Id = id, Name = name, Level = level, Mute = mute }); if (louds.Count > 200) louds.RemoveRange(200, louds.Count - 200); unsaved = true; } }
  // Dragging the slider changes the volume many times, so it is written once in a while.
  public void SaveLevels() { lock (gate) if (unsaved) Save(); }
  public Prefs(string folder) {
    this.folder = folder; file = Path.Combine(folder, "prefs.dat"); before = Path.Combine(Path.GetDirectoryName(folder), "P2PScreenShare", "preferences.dat");
    if (!File.Exists(file)) try { using (var m = new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(before), null, DataProtectionScope.CurrentUser))) { var o = (Old)new DataContractJsonSerializer(typeof(Old)).ReadObject(m); var n = o == null || o.Name == null ? "" : o.Name.Trim(); Name = n.Length > 24 ? n.Substring(0, 24) : n; } return; } catch (Exception e) { if (!(e is IOException || e is CryptographicException || e is SerializationException || e is UnauthorizedAccessException)) throw; }
    try { var i = new In(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)); int version = i.Byte(); if (version < 1 || version > 6) return; Name = i.Text(200); Size = Math.Min(2, i.Byte()); Rate = Math.Min(1, i.Byte()); if (version >= 2) { i.Byte(); /* was one volume for everyone */ Everything = i.Byte() == 1; } if (version >= 3) Theme = Math.Min(2, i.Byte()); if (version >= 4) { Skin = i.Byte(); Charms = i.Byte() == 1; } if (version >= 5) { Sounds = i.Byte() == 1; Mirror = i.Byte() == 1; Again = i.Text(46); AgainAt = i.Long(); } if (version >= 6) { Shield = i.Byte() == 2;   /* 1 was the old default, not a choice */ Camera = i.Text(1000); Language = Math.Min(2, i.Byte()); }
      for (int n = i.Count(5); n > 0; n--) { var r = new SavedRoom { Code = i.Text(46), Name = i.Text(200), At = i.Long(), Own = i.Byte() == 1 }; if (i.Byte() == 1) { r.Pair = i.Bytes(); r.Box = i.Bytes(); } for (int k = i.Count(400); k > 0; k--) r.Records.Add(Record.Read(i)); if (Room.ReadCode(r.Code) == r.Code) Rooms.Add(r); }
      if (i.More) for (int n = i.Count(200); n > 0; n--) louds.Add(new Loud { Id = i.Text(200), Name = i.Text(200), Level = Math.Min(100, i.Byte()), Mute = i.Byte() == 1 });   // after the rooms, where older versions do not look
    } catch (Exception e) { if (!(e is IOException || e is CryptographicException || e is InvalidDataException || e is UnauthorizedAccessException)) throw; }
  }
  public SavedRoom Find(string code) { lock (gate) return Rooms.FirstOrDefault(r => r.Code == code); }
  public void Keep(SavedRoom r) { lock (gate) { Rooms.RemoveAll(x => x.Code == r.Code); Rooms.Insert(0, r); if (Rooms.Count > 5) Rooms.RemoveRange(5, Rooms.Count - 5); } Save(); }
  public void Forget(string code) { lock (gate) Rooms.RemoveAll(x => x.Code == code); Save(); }
  public void Erase() { lock (gate) { Name = ""; Rooms.Clear(); louds.Clear(); unsaved = false; Again = ""; foreach (var f in new[] { file, file + ".new", before }) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } foreach (var d in new[] { folder, Path.GetDirectoryName(before) }) try { Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
  public void Save() {
    lock (gate) { var o = new Out().Byte(6).Text(Name).Byte(Size).Byte(Rate).Byte(Volume).Byte(Everything ? 1 : 0).Byte(Theme).Byte(Skin).Byte(Charms ? 1 : 0).Byte(Sounds ? 1 : 0).Byte(Mirror ? 1 : 0).Text(Again).Long(AgainAt).Byte(Shield ? 2 : 0).Text(Camera.Length > 300 ? "" : Camera).Byte(Language); In.PutCount(o, Rooms.Count); foreach (var r in Rooms) { o.Text(r.Code).Text(r.Name).Long(r.At).Byte(r.Own ? 1 : 0).Byte(r.Pair != null ? 1 : 0); if (r.Pair != null) o.Bytes(r.Pair).Bytes(r.Box); var l = r.Pair != null ? r.Records.Take(400).ToList() : new List<Record>(); In.PutCount(o, l.Count); foreach (var x in l) x.Write(o); }
      In.PutCount(o, louds.Count); foreach (var x in louds) o.Text(x.Id).Text(x.Name).Byte(x.Level).Byte(x.Mute ? 1 : 0); unsaved = false;
      try { Directory.CreateDirectory(Path.GetDirectoryName(file)); var t = file + ".new"; File.WriteAllBytes(t, ProtectedData.Protect(o.Done(), null, DataProtectionScope.CurrentUser)); if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
  }
}
