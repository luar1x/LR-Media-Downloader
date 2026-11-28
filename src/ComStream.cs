using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace LRMediaDownloader
{
    static class ComStream
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int QiFn(IntPtr self, ref Guid iid, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint RefFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadFn(IntPtr self, IntPtr pv, uint cb, IntPtr done);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SeekFn(IntPtr self, long move, int origin, IntPtr pos);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SizeFn(IntPtr self, long size);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CopyFn(IntPtr self, IntPtr stm, long cb, IntPtr read, IntPtr written);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FlagFn(IntPtr self, int flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int VoidFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int LockFn(IntPtr self, long offset, long cb, int type);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int StatFn(IntPtr self, IntPtr stat, int flag);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CloneFn(IntPtr self, out IntPtr stm);

        class Box
        {
            public Stream S;
            public long Length, Pos;
            public int Refs = 1;
            public IntPtr Ftm;
            public byte[] Buf;
            public readonly object L = new object();
        }

        const int S_OK = 0, S_FALSE = 1;
        const int E_NOTIMPL = unchecked((int)0x80004001), E_NOINTERFACE = unchecked((int)0x80004002);
        const int STG_E_INVALIDFUNCTION = unchecked((int)0x80030001), STG_E_ACCESSDENIED = unchecked((int)0x80030005);

        static readonly Guid IidUnknown = new Guid("00000000-0000-0000-C000-000000000046");
        static readonly Guid IidSequential = new Guid("0c733a30-2a1c-11ce-ade5-00aa0044773d");
        static readonly Guid IidStream = new Guid("0000000c-0000-0000-C000-000000000046");
        static readonly Guid IidMarshal = new Guid("00000003-0000-0000-C000-000000000046");
        static readonly Guid IidAgile = new Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90");

        static readonly Delegate[] keep;
        static readonly IntPtr vtbl;

        static ComStream()
        {
            keep = new Delegate[]
            {
                new QiFn(QueryInterface), new RefFn(AddRef), new RefFn(Release),
                new ReadFn(Read), new ReadFn(Write), new SeekFn(Seek), new SizeFn(SetSize), new CopyFn(CopyTo),
                new FlagFn(Commit), new VoidFn(Revert), new LockFn(LockRegion), new LockFn(LockRegion), new StatFn(Stat), new CloneFn(Clone),
            };
            vtbl = Marshal.AllocHGlobal(IntPtr.Size * keep.Length);
            for (int i = 0; i < keep.Length; i++) Marshal.WriteIntPtr(vtbl, i * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(keep[i]));
        }

        public static IntPtr Create(Stream s, long length)
        {
            var box = new Box { S = s, Length = length };
            var self = Marshal.AllocHGlobal(IntPtr.Size * 2);
            Marshal.WriteIntPtr(self, vtbl);
            Marshal.WriteIntPtr(self, IntPtr.Size, GCHandle.ToIntPtr(GCHandle.Alloc(box)));
            IntPtr ftm;
            if (CoCreateFreeThreadedMarshaler(self, out ftm) == 0) box.Ftm = ftm;
            return self;
        }

        static Box Get(IntPtr self) { return (Box)GCHandle.FromIntPtr(Marshal.ReadIntPtr(self, IntPtr.Size)).Target; }

        static int QueryInterface(IntPtr self, ref Guid iid, out IntPtr obj)
        {
            if (iid == IidUnknown || iid == IidSequential || iid == IidStream || iid == IidAgile)
            {
                AddRef(self);
                obj = self;
                return S_OK;
            }
            var b = Get(self);
            if (iid == IidMarshal && b.Ftm != IntPtr.Zero) return Marshal.QueryInterface(b.Ftm, ref iid, out obj);
            obj = IntPtr.Zero;
            return E_NOINTERFACE;
        }

        static uint AddRef(IntPtr self) { return (uint)Interlocked.Increment(ref Get(self).Refs); }

        static uint Release(IntPtr self)
        {
            var b = Get(self);
            int n = Interlocked.Decrement(ref b.Refs);
            if (n == 0)
            {
                var h = GCHandle.FromIntPtr(Marshal.ReadIntPtr(self, IntPtr.Size));
                try { b.S.Dispose(); } catch { }
                if (b.Ftm != IntPtr.Zero) Marshal.Release(b.Ftm);
                h.Free();
                Marshal.FreeHGlobal(self);
            }
            return (uint)Math.Max(0, n);
        }

        static int Read(IntPtr self, IntPtr pv, uint cb, IntPtr done)
        {
            var b = Get(self);
            int n = 0;
            lock (b.L)
            {
                try
                {
                    int want = (int)Math.Min(cb, 1u << 20);
                    if (b.Buf == null || b.Buf.Length < want) b.Buf = new byte[want];
                    if (want > 0) n = b.S.Read(b.Buf, 0, want);
                    if (n > 0) { Marshal.Copy(b.Buf, 0, pv, n); b.Pos += n; }
                }
                catch { n = 0; }
            }
            if (done != IntPtr.Zero) Marshal.WriteInt32(done, n);
            return n > 0 ? S_OK : S_FALSE;
        }

        static int Write(IntPtr self, IntPtr pv, uint cb, IntPtr done) { return STG_E_ACCESSDENIED; }

        static int Seek(IntPtr self, long move, int origin, IntPtr pos)
        {
            var b = Get(self);
            long p;
            lock (b.L)
            {
                if (b.S.CanSeek)
                {
                    try { p = b.S.Seek(move, origin == 0 ? SeekOrigin.Begin : origin == 1 ? SeekOrigin.Current : SeekOrigin.End); }
                    catch { return STG_E_INVALIDFUNCTION; }
                    b.Pos = p;
                }
                else if ((origin == 1 && move == 0) || (origin == 0 && move == b.Pos)) p = b.Pos;
                else return STG_E_INVALIDFUNCTION;
            }
            if (pos != IntPtr.Zero) Marshal.WriteInt64(pos, p);
            return S_OK;
        }

        static int Stat(IntPtr self, IntPtr stat, int flag)
        {
            var b = Get(self);
            long len = b.Length >= 0 ? b.Length : b.S.CanSeek ? b.S.Length : -1;
            if (len < 0) return E_NOTIMPL;
            var st = new System.Runtime.InteropServices.ComTypes.STATSTG { type = 2, cbSize = len };
            Marshal.StructureToPtr(st, stat, false);
            return S_OK;
        }

        static int SetSize(IntPtr self, long size) { return E_NOTIMPL; }
        static int CopyTo(IntPtr self, IntPtr stm, long cb, IntPtr read, IntPtr written) { return E_NOTIMPL; }
        static int Commit(IntPtr self, int flags) { return S_OK; }
        static int Revert(IntPtr self) { return E_NOTIMPL; }
        static int LockRegion(IntPtr self, long offset, long cb, int type) { return E_NOTIMPL; }
        static int Clone(IntPtr self, out IntPtr stm) { stm = IntPtr.Zero; return E_NOTIMPL; }

        [DllImport("ole32")]
        static extern int CoCreateFreeThreadedMarshaler(IntPtr outer, out IntPtr marshaler);
    }
}
