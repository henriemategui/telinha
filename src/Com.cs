// Talks to Direct3D and Media Foundation directly, through the addresses in each object's function table.
using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.Runtime.InteropServices;
static class C {
  delegate int F0(IntPtr t); delegate int F1(IntPtr t, IntPtr a); delegate int F2(IntPtr t, IntPtr a, IntPtr b); delegate int F3(IntPtr t, IntPtr a, IntPtr b, IntPtr c);
  delegate int F4(IntPtr t, IntPtr a, IntPtr b, IntPtr c, IntPtr d); delegate int F5(IntPtr t, IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e); delegate int F6(IntPtr t, IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e, IntPtr f);
  static class Cache<T> where T : class { internal static readonly ConcurrentDictionary<IntPtr, T> Known = new ConcurrentDictionary<IntPtr, T>(); }
  static unsafe T Get<T>(IntPtr o, int slot) where T : class {
    if (o == IntPtr.Zero) throw new NullReferenceException("slot " + slot);
    IntPtr f = (*(IntPtr**)o)[slot]; T d; if (!Cache<T>.Known.TryGetValue(f, out d)) Cache<T>.Known[f] = d = (T)(object)Marshal.GetDelegateForFunctionPointer(f, typeof(T)); return d;
  }
  public static int Call(IntPtr o, int s) { return Get<F0>(o, s)(o); }
  public static int Call(IntPtr o, int s, IntPtr a) { return Get<F1>(o, s)(o, a); }
  public static int Call(IntPtr o, int s, IntPtr a, IntPtr b) { return Get<F2>(o, s)(o, a, b); }
  public static int Call(IntPtr o, int s, IntPtr a, IntPtr b, IntPtr c) { return Get<F3>(o, s)(o, a, b, c); }
  public static int Call(IntPtr o, int s, IntPtr a, IntPtr b, IntPtr c, IntPtr d) { return Get<F4>(o, s)(o, a, b, c, d); }
  public static int Call(IntPtr o, int s, IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e) { return Get<F5>(o, s)(o, a, b, c, d, e); }
  public static int Call(IntPtr o, int s, IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e, IntPtr f) { return Get<F6>(o, s)(o, a, b, c, d, e, f); }
  public static void Ok(int hr, string what) { if (hr < 0) throw new COMException(what + " 0x" + hr.ToString("x8"), hr); }
  public static void Free(ref IntPtr o) { var p = o; o = IntPtr.Zero; if (p != IntPtr.Zero) Marshal.Release(p); }
  public static IntPtr Query(IntPtr o, string iid) { var g = new Guid(iid); IntPtr r; Ok(Marshal.QueryInterface(o, ref g, out r), "QueryInterface " + iid); return r; }
  static readonly ConcurrentDictionary<string, IntPtr> ids = new ConcurrentDictionary<string, IntPtr>();
  public static IntPtr Id(string g) { return ids.GetOrAdd(g, delegate(string k) { var p = Marshal.AllocHGlobal(16); Marshal.Copy(new Guid(k).ToByteArray(), 0, p, 16); return p; }); }
  public static IntPtr N(long v) { return new IntPtr(v); }
}
