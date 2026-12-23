using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Sightline;

/// Writes the objects MissionState names to bytes and back. The graph is kept as a graph: a unit that
/// stands in five lists is written once and is one unit again after a load. The rules walk some hash sets
/// and dictionaries, and where a new entry lands in that order depends on the holes left by removed ones.
/// So writing a snapshot also closes the holes in the live collection: what is played on and what is
/// loaded then walk alike for good.
public abstract class MissionCodec
{
    public sealed class Enc
    {
        public readonly MemoryStream Mem = new(1 << 17);
        public readonly BinaryWriter W;
        public readonly Dictionary<object, int> Ids = new(ReferenceEqualityComparer.Instance);
        public bool RulesOnly;              // leave the Cosmetic fields out (the twin runs' hash)
        public List<string> Trace; public string Path = "";
        public Enc() { W = new BinaryWriter(Mem); }
        /// Null, a repeat, or true = a new object whose content follows.
        public bool Fresh(object o)
        {
            if (o == null) { W.Write(0); Note("null"); return false; }
            if (Ids.TryGetValue(o, out int id)) { W.Write(id); Note("#" + id); return false; }
            id = Ids.Count + 1; Ids[o] = id; W.Write(id); Note("#" + id); return true;
        }
        public void Note(string v) => Trace?.Add(Path + "=" + v);
    }
    public sealed class Dec
    {
        public readonly BinaryReader R;
        public readonly List<object> Objs = new() { null };
        public Dec(byte[] b, int at, int n) { R = new BinaryReader(new MemoryStream(b, at, n)); }
        public bool Fresh(out object o)
        {
            int id = R.ReadInt32();
            if (id < Objs.Count) { o = Objs[id]; return false; }
            if (id != Objs.Count) throw new InvalidDataException("object id");
            o = null; return true;
        }
        public int Count(int max = 1 << 20) { int n = R.ReadInt32(); return n >= 0 && n <= max ? n : throw new InvalidDataException("count"); }
    }

    public abstract void Write(Enc e, object v);
    public abstract object Read(Dec d);
    /// Put a loaded value into a collection that already exists (a `static readonly` one).
    public virtual void Fill(object into, object from) => throw new NotSupportedException();

    static readonly Dictionary<Type, MissionCodec> _all = new();

    public static MissionCodec For(Type t)
    {
        if (_all.TryGetValue(t, out var c)) return c;
        if (t.IsPrimitive && t != typeof(IntPtr) && t != typeof(UIntPtr) || t.IsEnum || t == typeof(string)) c = new Plain(t);
        else if (t.IsArray && Blit(t.GetElementType()) > 0) c = new Block(t);
        else if (t.IsArray) c = new Arr(t);
        else if (t.IsGenericType && Generic(t) is { } g) c = g;
        else if (t.IsValueType && !t.IsPointer && (t.Assembly == typeof(Game).Assembly || t.FullName.StartsWith("System.ValueTuple`") || t.Namespace == "System.Numerics" || t == typeof(Raylib_cs.Color))) c = new Obj(t);
        else if (MissionState.IsStateClass(t)) c = new Obj(t);
        else throw new NotSupportedException($"{t} cannot be put in a mission save. Plain state: add the class to StateClasses. Anything else: list the field in Skip with a reason (src/MissionState.cs).");
        _all[t] = c;
        try { c.Bind(); } catch { _all.Remove(t); throw; }
        return c;
    }
    protected virtual void Bind() { }
    /// The codec of one field; a refusal names the innermost field at fault.
    public static MissionCodec Of(FieldInfo f)
    {
        try { return For(f.FieldType); }
        catch (NotSupportedException e) when (!e.Message.StartsWith("field ")) { throw new NotSupportedException($"field {f.DeclaringType.Name}.{f.Name}: {e.Message}"); }
    }

    static MissionCodec Generic(Type t)
    {
        var d = t.GetGenericTypeDefinition(); var a = t.GetGenericArguments();
        if (d == typeof(Nullable<>)) return new Maybe(a[0]);
        Type c = d == typeof(List<>) || d == typeof(IReadOnlyList<>) ? typeof(Lst<>) : d == typeof(HashSet<>) ? typeof(Set<>) : d == typeof(Dictionary<,>) ? typeof(Map<,>) : null;
        return c == null ? null : (MissionCodec)Activator.CreateInstance(c.MakeGenericType(a), true);
    }

    static int Blit(Type t)
    {
        if (t.IsEnum) t = Enum.GetUnderlyingType(t);
        return t == typeof(bool) || t == typeof(byte) || t == typeof(sbyte) ? 1 : t == typeof(char) || t == typeof(short) || t == typeof(ushort) ? 2
             : t == typeof(int) || t == typeof(uint) || t == typeof(float) ? 4 : t == typeof(long) || t == typeof(ulong) || t == typeof(double) ? 8 : 0;
    }

    public static ulong Hash(ReadOnlySpan<byte> b) => BitConverter.ToUInt64(System.Security.Cryptography.SHA256.HashData(b));

    sealed class Plain : MissionCodec
    {
        readonly Type _t; readonly TypeCode _c;
        public Plain(Type t) { _t = t; _c = Type.GetTypeCode(t); }
        public override void Write(Enc e, object v)
        {
            var w = e.W; e.Note(v?.ToString() ?? "null");
            switch (_c)
            {
                case TypeCode.String: w.Write(v != null); if (v != null) w.Write((string)v); break;
                case TypeCode.Boolean: w.Write((bool)v); break;
                case TypeCode.Single: w.Write((float)v); break;
                case TypeCode.Double: w.Write((double)v); break;
                case TypeCode.Char: w.Write((ushort)(char)v); break;
                case TypeCode.UInt64: w.Write(Convert.ToUInt64(v)); break;
                case TypeCode.Int32: w.Write((int)v); break;
                default: w.Write(Convert.ToInt64(v)); break;
            }
        }
        public override object Read(Dec d)
        {
            var r = d.R;
            object v = _c switch
            {
                TypeCode.String => r.ReadBoolean() ? r.ReadString() : null,
                TypeCode.Boolean => r.ReadBoolean(), TypeCode.Single => r.ReadSingle(), TypeCode.Double => r.ReadDouble(),
                TypeCode.Char => (char)r.ReadUInt16(), TypeCode.UInt64 => r.ReadUInt64(), TypeCode.Int32 => r.ReadInt32(),
                _ => r.ReadInt64(),
            };
            return _t.IsEnum ? Enum.ToObject(_t, v) : v is long l && _t != typeof(long) ? Convert.ChangeType(l, _t) : v;
        }
    }

    sealed class Maybe : MissionCodec
    {
        readonly Type _t; MissionCodec _c;
        public Maybe(Type t) { _t = t; }
        protected override void Bind() => _c = For(_t);
        public override void Write(Enc e, object v) { e.W.Write(v != null); if (v != null) _c.Write(e, v); else e.Note("null"); }
        public override object Read(Dec d) => d.R.ReadBoolean() ? _c.Read(d) : null;
    }

    /// An array of numbers, whole.
    sealed class Block : MissionCodec
    {
        readonly Type _e; readonly int _size, _rank;
        public Block(Type t) { _e = t.GetElementType(); _size = Blit(_e); _rank = t.GetArrayRank(); }
        static Span<byte> Bytes(Array a, int size) => MemoryMarshal.CreateSpan(ref MemoryMarshal.GetArrayDataReference(a), a.Length * size);
        public override void Write(Enc e, object v)
        {
            if (!e.Fresh(v)) return;
            var a = (Array)v; for (int i = 0; i < _rank; i++) e.W.Write(a.GetLength(i));
            if (a.Length == 0) return;
            var b = Bytes(a, _size); e.W.Write(b);
            if (e.Trace != null) e.Note($"{a.Length}@{Hash(b):x16}");
        }
        public override object Read(Dec d)
        {
            if (!d.Fresh(out var o)) return o;
            var n = new int[_rank]; long all = 1; for (int i = 0; i < _rank; i++) all *= n[i] = d.Count();
            if (all > 1 << 22) throw new InvalidDataException("array size");
            var a = Array.CreateInstance(_e, n); d.Objs.Add(a);
            if (a.Length > 0) d.R.BaseStream.ReadExactly(Bytes(a, _size));
            return a;
        }
    }

    sealed class Arr : MissionCodec
    {
        readonly Type _e; MissionCodec _c;
        public Arr(Type t)
        {
            _e = t.GetElementType();
            if (t.GetArrayRank() != 1) throw new NotSupportedException($"{t}: a many-dimensional array of anything but numbers is not supported");
        }
        protected override void Bind() => _c = For(_e);
        public override void Write(Enc e, object v)
        {
            if (!e.Fresh(v)) return;
            var a = (Array)v; e.W.Write(a.Length); foreach (var x in a) _c.Write(e, x);
        }
        public override object Read(Dec d)
        {
            if (!d.Fresh(out var o)) return o;
            var a = Array.CreateInstance(_e, d.Count()); d.Objs.Add(a);
            for (int i = 0; i < a.Length; i++) a.SetValue(_c.Read(d), i);
            return a;
        }
    }

    /// One of our classes, or a struct: its fields in order.
    sealed class Obj : MissionCodec
    {
        readonly Type _t; FieldInfo[] _f; MissionCodec[] _c; bool[] _cos;
        public Obj(Type t) { _t = t; }
        protected override void Bind()
        {
            _f = MissionState.Fields(_t); _c = _f.Select(Of).ToArray(); _cos = _f.Select(MissionState.IsCosmetic).ToArray();
        }
        public override void Write(Enc e, object v)
        {
            if (!_t.IsValueType && !e.Fresh(v)) return;
            if (v != null && v.GetType() != _t) throw new NotSupportedException($"a {v.GetType()} where {_t} was declared");
            string p = e.Path;
            for (int i = 0; i < _f.Length; i++)
            {
                if (e.RulesOnly && _cos[i]) continue;
                if (e.Trace != null) e.Path = p + "." + _f[i].Name;
                _c[i].Write(e, _f[i].GetValue(v));
            }
            e.Path = p;
        }
        public override object Read(Dec d)
        {
            object o = null;
            if (!_t.IsValueType && !d.Fresh(out o)) return o;
            o = !_t.IsValueType && _t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) == null
                ? RuntimeHelpers.GetUninitializedObject(_t) : Activator.CreateInstance(_t, true);
            if (!_t.IsValueType) d.Objs.Add(o);
            for (int i = 0; i < _f.Length; i++) _f[i].SetValue(o, _c[i].Read(d));
            return o;
        }
    }

    sealed class Lst<T> : MissionCodec
    {
        MissionCodec _c;
        protected override void Bind() => _c = For(typeof(T));
        public override void Write(Enc e, object v)
        {
            if (!e.Fresh(v)) return;
            var l = (IReadOnlyList<T>)v; e.W.Write(l.Count); string p = e.Path;
            for (int i = 0; i < l.Count; i++) { if (e.Trace != null) e.Path = $"{p}[{i}]"; _c.Write(e, l[i]); }
            e.Path = p;
        }
        public override object Read(Dec d)
        {
            if (!d.Fresh(out var o)) return o;
            var l = new List<T>(); d.Objs.Add(l);
            for (int n = d.Count(); n > 0; n--) l.Add((T)_c.Read(d));
            return l;
        }
        public override void Fill(object into, object from) { var l = (List<T>)into; l.Clear(); if (from != null) l.AddRange((List<T>)from); }
    }

    // Sets and maps are rebuilt as they are written, the empty ones too: one that was emptied by Remove still hands
    // its old slots out last first, and would then walk in another order than its loaded copy.
    sealed class Set<T> : MissionCodec
    {
        MissionCodec _c;
        protected override void Bind() => _c = For(typeof(T));
        public override void Write(Enc e, object v)
        {
            if (!e.Fresh(v)) return;
            var s = (HashSet<T>)v; if (!e.RulesOnly) { var all = s.ToArray(); s.Clear(); foreach (var x in all) s.Add(x); }
            e.W.Write(s.Count); string p = e.Path; int i = 0;
            foreach (var x in s) { if (e.Trace != null) e.Path = $"{p}{{{i++}}}"; _c.Write(e, x); }
            e.Path = p;
        }
        public override object Read(Dec d)
        {
            if (!d.Fresh(out var o)) return o;
            var s = new HashSet<T>(); d.Objs.Add(s);
            for (int n = d.Count(); n > 0; n--) s.Add((T)_c.Read(d));
            return s;
        }
        public override void Fill(object into, object from) { var s = (HashSet<T>)into; s.Clear(); if (from != null) foreach (var x in (HashSet<T>)from) s.Add(x); }
    }

    sealed class Map<K, V> : MissionCodec
    {
        MissionCodec _k, _v;
        protected override void Bind() { _k = For(typeof(K)); _v = For(typeof(V)); }
        public override void Write(Enc e, object v)
        {
            if (!e.Fresh(v)) return;
            var m = (Dictionary<K, V>)v; if (!e.RulesOnly) { var all = m.ToArray(); m.Clear(); foreach (var kv in all) m[kv.Key] = kv.Value; }
            e.W.Write(m.Count); string p = e.Path; int i = 0;
            foreach (var kv in m)
            {
                if (e.Trace != null) e.Path = $"{p}<{i}>"; _k.Write(e, kv.Key);
                if (e.Trace != null) e.Path = $"{p}<{i++}>:"; _v.Write(e, kv.Value);
            }
            e.Path = p;
        }
        public override object Read(Dec d)
        {
            if (!d.Fresh(out var o)) return o;
            var m = new Dictionary<K, V>(); d.Objs.Add(m);
            for (int n = d.Count(); n > 0; n--) { var k = (K)_k.Read(d); m[k] = (V)_v.Read(d); }
            return m;
        }
        public override void Fill(object into, object from) { var m = (Dictionary<K, V>)into; m.Clear(); if (from != null) foreach (var kv in (Dictionary<K, V>)from) m[kv.Key] = kv.Value; }
    }
}
