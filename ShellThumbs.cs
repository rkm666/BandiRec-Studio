using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace BandiRec
{
    // =========================================================================
    // Galeri için Windows Shell küçük resimleri ve video süreleri.
    // Explorer'ın kullandığı önbellek kullanılır (IShellItemImageFactory),
    // tek bir arka plan STA thread'inde sırayla işlenir; arayüzü kilitlemez.
    // vtable sıraları Windows SDK ShObjIdl_core.h'den doğrulandı.
    // =========================================================================
    public static class ShellThumbs
    {
        public sealed class Result
        {
            public string Path;
            public Image Thumbnail;   // null olabilir
            public TimeSpan? Duration; // sadece videolar
        }

        private static readonly Guid IID_IShellItem2 = new Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93");
        private static readonly Guid IID_IShellItemImageFactory = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
        private const int VT_ImageFactory_GetImage = 3;
        private const int VT_ShellItem2_GetUInt64 = 19;
        private const int SIIGBF_BIGGERSIZEOK = 0x1;

        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] private struct PROPERTYKEY { public Guid fmtid; public uint pid; }

        // System.Media.Duration (100 ns birimi)
        private static readonly PROPERTYKEY PKEY_Media_Duration = new PROPERTYKEY { fmtid = new Guid("64440490-4C8B-11D1-8B70-080036B11A03"), pid = 3 };

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetImageDel(IntPtr self, SIZE size, int flags, out IntPtr hbmp);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetUInt64Del(IntPtr self, ref PROPERTYKEY key, out ulong value);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IntPtr ppv);

        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);

        private static T VCall<T>(IntPtr obj, int index) where T : class
        {
            IntPtr vtbl = Marshal.ReadIntPtr(obj);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vtbl, index * IntPtr.Size), typeof(T));
        }

        // ---- Önbellek + iş kuyruğu ----
        private static readonly Dictionary<string, Result> _cache = new Dictionary<string, Result>(StringComparer.OrdinalIgnoreCase);
        private static readonly BlockingCollection<KeyValuePair<string, Action<Result>>> _queue = new BlockingCollection<KeyValuePair<string, Action<Result>>>();
        private static Thread _worker;

        private static string Key(string path)
        {
            try { return path + "|" + File.GetLastWriteTimeUtc(path).Ticks; } catch { return path; }
        }

        /// <summary>Sonuç önbellekteyse hemen döner; değilse arka planda hazırlayıp callback'i çağırır (arka plan thread'inden).</summary>
        public static Result Request(string path, Action<Result> onReady)
        {
            lock (_cache)
            {
                Result r;
                if (_cache.TryGetValue(Key(path), out r)) return r;
            }
            EnsureWorker();
            _queue.Add(new KeyValuePair<string, Action<Result>>(path, onReady));
            return null;
        }

        private static void EnsureWorker()
        {
            if (_worker != null) return;
            _worker = new Thread(() =>
            {
                foreach (KeyValuePair<string, Action<Result>> job in _queue.GetConsumingEnumerable())
                {
                    Result r = Load(job.Key);
                    lock (_cache) { _cache[Key(job.Key)] = r; }
                    try { job.Value(r); } catch (Exception ex) { AppLog.Error(ex); }
                }
            });
            _worker.IsBackground = true;
            _worker.SetApartmentState(ApartmentState.STA);
            _worker.Start();
        }

        private static Result Load(string path)
        {
            Result r = new Result { Path = path };
            IntPtr factory = IntPtr.Zero, item2 = IntPtr.Zero;
            try
            {
                Guid iidF = IID_IShellItemImageFactory;
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iidF, out factory) == 0 && factory != IntPtr.Zero)
                {
                    IntPtr hbmp;
                    SIZE sz = new SIZE { cx = 320, cy = 180 };
                    if (VCall<GetImageDel>(factory, VT_ImageFactory_GetImage)(factory, sz, SIIGBF_BIGGERSIZEOK, out hbmp) == 0 && hbmp != IntPtr.Zero)
                    {
                        try { r.Thumbnail = Image.FromHbitmap(hbmp); }
                        finally { DeleteObject(hbmp); }
                    }
                }

                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".mp4" || ext == ".avi")
                {
                    Guid iid2 = IID_IShellItem2;
                    if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid2, out item2) == 0 && item2 != IntPtr.Zero)
                    {
                        PROPERTYKEY k = PKEY_Media_Duration;
                        ulong v;
                        if (VCall<GetUInt64Del>(item2, VT_ShellItem2_GetUInt64)(item2, ref k, out v) == 0 && v > 0)
                            r.Duration = TimeSpan.FromTicks((long)v);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Küçük resim: " + Path.GetFileName(path), ex);
            }
            finally
            {
                if (factory != IntPtr.Zero) Marshal.Release(factory);
                if (item2 != IntPtr.Zero) Marshal.Release(item2);
            }
            return r;
        }
    }
}
