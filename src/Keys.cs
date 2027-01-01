using System; using System.Collections.Generic; using System.IO; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Text;
static unsafe class Bcrypt {
  [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptOpenAlgorithmProvider(out IntPtr a, string id, string impl, uint flags);
  [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptSetProperty(IntPtr o, string name, string value, int size, uint flags);
  [DllImport("bcrypt.dll")] static extern int BCryptGenerateSymmetricKey(IntPtr a, out IntPtr k, IntPtr obj, int objSize, byte[] secret, int size, uint flags);
  [DllImport("bcrypt.dll")] public static extern int BCryptEncrypt(IntPtr k, byte* i, int n, void* info, IntPtr iv, int ivn, byte* o, int on, out int done, uint flags);
  [DllImport("bcrypt.dll")] public static extern int BCryptDecrypt(IntPtr k, byte* i, int n, void* info, IntPtr iv, int ivn, byte* o, int on, out int done, uint flags);
  [DllImport("bcrypt.dll")] public static extern int BCryptDestroyKey(IntPtr k);
  static IntPtr alg;
  public static IntPtr Key(byte[] secret) {
    lock (typeof(Bcrypt)) if (alg == IntPtr.Zero) { IntPtr a; if (BCryptOpenAlgorithmProvider(out a, "AES", null, 0) != 0 || BCryptSetProperty(a, "ChainingMode", "ChainingModeGCM", 32, 0) != 0) throw new CryptographicException("AES-GCM"); alg = a; }
    IntPtr k; if (secret.Length != 32 || BCryptGenerateSymmetricKey(alg, out k, IntPtr.Zero, 0, secret, 32, 0) != 0) throw new CryptographicException("AES key"); return k;
  }
  public static void Info(byte* m, byte* nonce, byte* tag) { for (int i = 0; i < 88; i++) m[i] = 0; *(int*)m = 88; *(int*)(m + 4) = 1; *(byte**)(m + 8) = nonce; *(int*)(m + 16) = 12; *(byte**)(m + 40) = tag; *(int*)(m + 48) = 16; }
}
// AES-256-GCM for messages: 12 random bytes + encrypted text + seal.
sealed unsafe class Aes256 : IDisposable {
  IntPtr key; public Aes256(byte[] secret) { key = Bcrypt.Key(secret); }
  public byte[] Lock(byte[] text) { lock (this) return Lock1(text); } public byte[] Unlock(byte[] box) { lock (this) return Unlock1(box); }
  byte[] Lock1(byte[] text) { var r = new byte[text.Length + 28]; var iv = Crypto.Random(12); iv.CopyTo(r, 0); text.CopyTo(r, 12); byte* m = stackalloc byte[88]; int d; fixed (byte* p = r) { Bcrypt.Info(m, p, p + 12 + text.Length); if (Bcrypt.BCryptEncrypt(key, p + 12, text.Length, m, IntPtr.Zero, 0, p + 12, text.Length, out d, 0) != 0) throw new CryptographicException("encrypt"); } return r; }
  byte[] Unlock1(byte[] box) { int n = box.Length - 28; if (n < 1) return null; var r = (byte[])box.Clone(); var t = new byte[n]; byte* m = stackalloc byte[88]; int d; fixed (byte* p = r) { Bcrypt.Info(m, p, p + 12 + n); if (Bcrypt.BCryptDecrypt(key, p + 12, n, m, IntPtr.Zero, 0, p + 12, n, out d, 0) != 0) return null; } Buffer.BlockCopy(r, 12, t, 0, n); return t; }
  public void Dispose() { if (key != IntPtr.Zero) Bcrypt.BCryptDestroyKey(key); key = IntPtr.Zero; GC.SuppressFinalize(this); } ~Aes256() { if (key != IntPtr.Zero) Bcrypt.BCryptDestroyKey(key); }
}
static class Crypto {
  static readonly RandomNumberGenerator rng = RandomNumberGenerator.Create();
  public static byte[] Random(int n) { var b = new byte[n]; lock (rng) rng.GetBytes(b); return b; }
  public static string B64(byte[] b) { return Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_').TrimEnd('='); }
  public static byte[] Un64(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4)); }
  public static byte[] Sha(byte[] b) { using (var h = SHA256.Create()) return h.ComputeHash(b); }
  public static string IdOf(byte[] pub) { var h = Sha(pub); var c = new byte[18]; Buffer.BlockCopy(h, 0, c, 0, 18); return B64(c); }
  public static byte[] Hkdf(byte[] secret, string label) { byte[] prk; using (var h = new HMACSHA256(new byte[32])) prk = h.ComputeHash(secret); var i = Encoding.UTF8.GetBytes(label); Array.Resize(ref i, i.Length + 1); i[i.Length - 1] = 1; using (var h = new HMACSHA256(prk)) return h.ComputeHash(i); }
  static CngKey Make(CngAlgorithm a) { return CngKey.Create(a, null, new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.AllowPlaintextExport }); }
  public static CngKey NewSigner() { return Make(CngAlgorithm.ECDsaP256); } public static CngKey NewBox() { return Make(CngAlgorithm.ECDiffieHellmanP256); }
  public static byte[] Save(CngKey k) { return k.Export(CngKeyBlobFormat.EccPrivateBlob); }
  public static CngKey Load(byte[] b) { return CngKey.Import(b, CngKeyBlobFormat.EccPrivateBlob); }
  public static byte[] Public(CngKey k) { var b = k.Export(CngKeyBlobFormat.EccPublicBlob); var r = new byte[65]; r[0] = 4; Buffer.BlockCopy(b, 8, r, 1, 64); return r; }
  // Windows refuses points that are not on the curve.
  static CngKey Import(byte[] raw, uint magic) { if (raw.Length != 65 || raw[0] != 4) throw new CryptographicException("key"); var b = new byte[72]; BitConverter.GetBytes(magic).CopyTo(b, 0); BitConverter.GetBytes(32).CopyTo(b, 4); Buffer.BlockCopy(raw, 1, b, 8, 64); return CngKey.Import(b, CngKeyBlobFormat.EccPublicBlob); }
  public static byte[] Sign(CngKey k, byte[] text) { lock (k) using (var e = new ECDsaCng(k)) return e.SignHash(Sha(text)); }
  public static bool Verify(byte[] pub, byte[] text, byte[] sig) { if (sig.Length != 64) return false; try { using (var k = Import(pub, 0x31534345)) using (var e = new ECDsaCng(k)) return e.VerifyHash(Sha(text), sig); } catch (CryptographicException) { return false; } }
  public static Aes256 Shared(CngKey mine, byte[] theirs) { using (var k = Import(theirs, 0x314B4345)) using (var e = new ECDiffieHellmanCng(mine)) { e.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash; e.HashAlgorithm = CngAlgorithm.Sha256; e.SecretAppend = Encoding.ASCII.GetBytes("p2p-screen-share native 1"); return new Aes256(e.DeriveKeyMaterial(k)); } }
}
// Plain binary fields, each with a limit. Anything odd raises an error and the message is dropped.
sealed class Out { readonly MemoryStream m = new MemoryStream(); readonly BinaryWriter w; public Out() { w = new BinaryWriter(m, Encoding.UTF8); } public Out Byte(int v) { w.Write((byte)v); return this; } public Out Int(int v) { w.Write(v); return this; } public Out Long(long v) { w.Write(v); return this; } public Out Bytes(byte[] b) { w.Write((ushort)b.Length); w.Write(b); return this; } public Out Text(string s) { return Bytes(Encoding.UTF8.GetBytes(s ?? "")); } public byte[] Done() { w.Flush(); return m.ToArray(); } }
sealed class In { readonly byte[] b; int at; public In(byte[] b) { this.b = b; } public bool More { get { return at < b.Length; } } void Need(int n) { if (n < 0 || at + n > b.Length) throw new InvalidDataException(); } public int Byte() { Need(1); return b[at++]; } public int Int() { Need(4); at += 4; return BitConverter.ToInt32(b, at - 4); } public long Long() { Need(8); at += 8; return BitConverter.ToInt64(b, at - 8); } public byte[] Bytes(int most = 65535) { Need(2); int n = BitConverter.ToUInt16(b, at); at += 2; if (n > most) throw new InvalidDataException(); Need(n); var r = new byte[n]; Buffer.BlockCopy(b, at, r, 0, n); at += n; return r; } public string Text(int most) { return Encoding.UTF8.GetString(Bytes(most)); } public int Count(int most) { Need(2); int n = BitConverter.ToUInt16(b, at); at += 2; if (n > most) throw new InvalidDataException(); return n; } public static void PutCount(Out o, int n) { o.Byte(n & 255).Byte(n >> 8); } }
