using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BandiRec
{
    // =========================================================================
    // DXGI DESKTOP DUPLICATION (GPU ekran yakalama)
    // - Ekranı doğrudan GPU'dan alır: GDI BitBlt'e göre çok daha az CPU, oyun /
    //   DirectX / donanım hızlandırmalı videolarda siyah ekran sorunu yok.
    // - Harici DLL yok: D3D11 + DXGI COM arayüzleri vtable üzerinden çağrılır.
    //   (vtable indeksleri Windows SDK 10.0.26100 başlıklarından doğrulandı)
    // - Desteklenmeyen durumlarda (birden çok monitöre taşan alan, döndürülmüş
    //   ekran, uzak masaüstü, eski sürücü...) TryCreate null döner ve çağıran
    //   GDI'ya geri düşer. Çalışırken erişim kaybolursa (UAC, kilit ekranı,
    //   çözünürlük değişimi) otomatik yeniden bağlanır; arada Capture false döner.
    // Thread-safe: tüm çağrılar tek kilit altında.
    // =========================================================================
    public sealed class DxgiDesktopCapture : IDisposable
    {
        // ---- HRESULT'lar ----
        private const int S_OK = 0;
        private const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);
        private const int DXGI_ERROR_ACCESS_LOST = unchecked((int)0x887A0026);
        private const int DXGI_ERROR_WAIT_TIMEOUT = unchecked((int)0x887A0027);

        // ---- Sabitler ----
        private const int D3D_DRIVER_TYPE_UNKNOWN = 0;
        private const uint D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20;
        private const uint D3D11_SDK_VERSION = 7;
        private const int DXGI_FORMAT_B8G8R8A8_UNORM = 87;
        private const int D3D11_USAGE_STAGING = 3;
        private const uint D3D11_CPU_ACCESS_READ = 0x20000;
        private const int D3D11_MAP_READ = 1;

        private static readonly Guid IID_IDXGIFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        private static readonly Guid IID_IDXGIOutput1 = new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        private static readonly Guid IID_ID3D11Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

        // ---- vtable indeksleri ----
        private const int VT_Factory1_EnumAdapters1 = 12;
        private const int VT_Adapter_EnumOutputs = 7;
        private const int VT_Output_GetDesc = 7;
        private const int VT_Output1_DuplicateOutput = 22;
        private const int VT_Dupl_AcquireNextFrame = 8;
        private const int VT_Dupl_ReleaseFrame = 14;
        private const int VT_Device_CreateTexture2D = 5;
        private const int VT_Ctx_Map = 14;
        private const int VT_Ctx_Unmap = 15;
        private const int VT_Ctx_CopyResource = 47;
        private const int VT_Tex2D_GetDesc = 10;

        // ---- Yapılar ----
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_OUTPUT_DESC
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public RECT DesktopCoordinates;
            public int AttachedToDesktop;
            public int Rotation;
            public IntPtr Monitor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_OUTDUPL_FRAME_INFO
        {
            public long LastPresentTime;
            public long LastMouseUpdateTime;
            public uint AccumulatedFrames;
            public int RectsCoalesced;
            public int ProtectedContentMaskedOut;
            public int PointerX, PointerY, PointerVisible;
            public uint TotalMetadataBufferSize;
            public uint PointerShapeBufferSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3D11_TEXTURE2D_DESC
        {
            public uint Width, Height, MipLevels, ArraySize;
            public int Format;
            public uint SampleCount, SampleQuality;
            public int Usage;
            public uint BindFlags, CPUAccessFlags, MiscFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3D11_MAPPED_SUBRESOURCE
        {
            public IntPtr pData;
            public uint RowPitch;
            public uint DepthPitch;
        }

        // ---- vtable delegeleri ----
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumDel(IntPtr self, uint index, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int OutputGetDescDel(IntPtr self, out DXGI_OUTPUT_DESC desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int DuplicateOutputDel(IntPtr self, IntPtr device, out IntPtr dupl);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int AcquireNextFrameDel(IntPtr self, uint timeoutMs, out DXGI_OUTDUPL_FRAME_INFO info, out IntPtr resource);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ReleaseFrameDel(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CreateTexture2DDel(IntPtr self, ref D3D11_TEXTURE2D_DESC desc, IntPtr initData, out IntPtr tex);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int MapDel(IntPtr self, IntPtr resource, uint subresource, int mapType, uint flags, out D3D11_MAPPED_SUBRESOURCE mapped);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void UnmapDel(IntPtr self, IntPtr resource, uint subresource);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void CopyResourceDel(IntPtr self, IntPtr dst, IntPtr src);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void Tex2DGetDescDel(IntPtr self, out D3D11_TEXTURE2D_DESC desc);

        [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

        [DllImport("d3d11.dll")]
        private static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags,
            IntPtr featureLevels, uint numFeatureLevels, uint sdkVersion, out IntPtr device, out int featureLevel, out IntPtr context);

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void CopyMemory(IntPtr dest, IntPtr src, UIntPtr count);

        private static T VCall<T>(IntPtr comObj, int index) where T : class
        {
            IntPtr vtbl = Marshal.ReadIntPtr(comObj);
            IntPtr fn = Marshal.ReadIntPtr(vtbl, index * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        private static void SafeRelease(ref IntPtr p)
        {
            if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; }
        }

        // ---- Durum ----
        private readonly object _lock = new object();
        private IntPtr _adapter, _output1, _device, _context, _dupl, _staging;
        private int _stagingW, _stagingH;
        private bool _hasFrame;
        private bool _disposed;
        private bool _unsupported; // kalıcı olarak desteklenmiyor (ör. format) -> hep GDI
        private DateTime _nextReconnect = DateTime.MinValue;

        // Her kare çağrılanlar: bir kez çözülüp saklanır
        private AcquireNextFrameDel _acquire;
        private ReleaseFrameDel _releaseFrame;
        private MapDel _map;
        private UnmapDel _unmap;
        private CopyResourceDel _copyResource;

        /// <summary>Monitörün ekran koordinatları (DXGI DesktopCoordinates).</summary>
        public Rectangle OutputBounds { get; private set; }
        public string DeviceName { get; private set; }
        public long FramesFromGpu { get; private set; }

        private DxgiDesktopCapture() { }

        /// <summary>
        /// region'u tamamen içeren monitör için GPU yakalayıcı oluşturur. Desteklenmiyorsa null.
        /// </summary>
        public static DxgiDesktopCapture TryCreate(Rectangle region)
        {
            IntPtr factory = IntPtr.Zero;
            try
            {
                Guid iid = IID_IDXGIFactory1;
                if (CreateDXGIFactory1(ref iid, out factory) != S_OK || factory == IntPtr.Zero)
                    return null;

                EnumDel enumAdapters = VCall<EnumDel>(factory, VT_Factory1_EnumAdapters1);
                for (uint ai = 0; ; ai++)
                {
                    IntPtr adapter;
                    if (enumAdapters(factory, ai, out adapter) != S_OK) break;
                    try
                    {
                    EnumDel enumOutputs = VCall<EnumDel>(adapter, VT_Adapter_EnumOutputs);
                    for (uint oi = 0; ; oi++)
                    {
                        IntPtr output;
                        if (enumOutputs(adapter, oi, out output) != S_OK) break;
                        try
                        {
                            DXGI_OUTPUT_DESC desc;
                            if (VCall<OutputGetDescDel>(output, VT_Output_GetDesc)(output, out desc) != S_OK) continue;
                            Rectangle ob = Rectangle.FromLTRB(desc.DesktopCoordinates.Left, desc.DesktopCoordinates.Top,
                                desc.DesktopCoordinates.Right, desc.DesktopCoordinates.Bottom);
                            if (desc.AttachedToDesktop == 0 || !ob.Contains(region)) continue;

                            // Döndürülmüş ekranda masaüstü dokusu döndürülmemiş gelir -> GDI kullan
                            if (desc.Rotation != 0 && desc.Rotation != 1)
                            {
                                AppLog.Info("DXGI: " + desc.DeviceName + " döndürülmüş (rotation=" + desc.Rotation + "), GDI kullanılacak.");
                                return null;
                            }

                            // Karışık DPI'da WinForms koordinatları DXGI ile uyuşmayabilir: birebir eşleşme şart
                            if (!ScreenBoundsMatch(ob))
                            {
                                AppLog.Info("DXGI: " + desc.DeviceName + " sınırları (" + ob + ") WinForms ekranıyla eşleşmedi, GDI kullanılacak.");
                                return null;
                            }

                            DxgiDesktopCapture cap = new DxgiDesktopCapture();
                            cap._adapter = adapter;
                            Marshal.AddRef(adapter); // cap kendi referansını tutar
                            cap.OutputBounds = ob;
                            cap.DeviceName = desc.DeviceName;

                            Guid iidOut1 = IID_IDXGIOutput1;
                            if (Marshal.QueryInterface(output, ref iidOut1, out cap._output1) != S_OK)
                            {
                                cap.Dispose();
                                return null;
                            }
                            if (!cap.CreateDevice() || !cap.CreateDuplication(true))
                            {
                                cap.Dispose();
                                return null;
                            }
                            return cap;
                        }
                        finally
                        {
                            Marshal.Release(output);
                        }
                    }
                    }
                    finally
                    {
                        Marshal.Release(adapter);
                    }
                }
                return null;
            }
            catch (Exception ex)
            {
                AppLog.Error("DXGI başlatılamadı", ex);
                return null;
            }
            finally
            {
                SafeRelease(ref factory);
            }
        }

        private static bool ScreenBoundsMatch(Rectangle outputBounds)
        {
            foreach (Screen s in Screen.AllScreens)
                if (s.Bounds == outputBounds) return true;
            return false;
        }

        private bool CreateDevice()
        {
            IntPtr device, context;
            int fl;
            int hr = D3D11CreateDevice(_adapter, D3D_DRIVER_TYPE_UNKNOWN, IntPtr.Zero, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                IntPtr.Zero, 0, D3D11_SDK_VERSION, out device, out fl, out context);
            if (hr != S_OK)
            {
                AppLog.Info("DXGI: D3D11CreateDevice başarısız 0x" + hr.ToString("X8"));
                return false;
            }
            _device = device;
            _context = context;
            _map = VCall<MapDel>(_context, VT_Ctx_Map);
            _unmap = VCall<UnmapDel>(_context, VT_Ctx_Unmap);
            _copyResource = VCall<CopyResourceDel>(_context, VT_Ctx_CopyResource);
            return true;
        }

        private bool CreateDuplication(bool logFailure)
        {
            IntPtr dupl;
            int hr = VCall<DuplicateOutputDel>(_output1, VT_Output1_DuplicateOutput)(_output1, _device, out dupl);
            if (hr != S_OK)
            {
                // E_ACCESSDENIED: güvenli masaüstü (UAC/kilit ekranı). NOT_CURRENTLY_AVAILABLE: çok fazla yakalayıcı.
                if (logFailure) AppLog.Info("DXGI: DuplicateOutput başarısız 0x" + hr.ToString("X8"));
                return false;
            }
            _dupl = dupl;
            _acquire = VCall<AcquireNextFrameDel>(_dupl, VT_Dupl_AcquireNextFrame);
            _releaseFrame = VCall<ReleaseFrameDel>(_dupl, VT_Dupl_ReleaseFrame);
            _hasFrame = false;
            return true;
        }

        private void DropDuplication()
        {
            SafeRelease(ref _dupl);
            _acquire = null;
            _releaseFrame = null;
            _hasFrame = false;
        }

        private bool EnsureStaging(IntPtr srcTexture)
        {
            D3D11_TEXTURE2D_DESC d;
            VCall<Tex2DGetDescDel>(srcTexture, VT_Tex2D_GetDesc)(srcTexture, out d);
            if (d.Format != DXGI_FORMAT_B8G8R8A8_UNORM)
            {
                AppLog.Info("DXGI: beklenmeyen masaüstü formatı " + d.Format + ", GDI kullanılacak.");
                _unsupported = true;
                return false;
            }
            if (_staging != IntPtr.Zero && _stagingW == (int)d.Width && _stagingH == (int)d.Height)
                return true;

            SafeRelease(ref _staging);
            D3D11_TEXTURE2D_DESC sd = new D3D11_TEXTURE2D_DESC
            {
                Width = d.Width, Height = d.Height, MipLevels = 1, ArraySize = 1,
                Format = DXGI_FORMAT_B8G8R8A8_UNORM, SampleCount = 1, SampleQuality = 0,
                Usage = D3D11_USAGE_STAGING, BindFlags = 0, CPUAccessFlags = D3D11_CPU_ACCESS_READ, MiscFlags = 0
            };
            IntPtr tex;
            int hr = VCall<CreateTexture2DDel>(_device, VT_Device_CreateTexture2D)(_device, ref sd, IntPtr.Zero, out tex);
            if (hr != S_OK)
            {
                AppLog.Info("DXGI: staging doku oluşturulamadı 0x" + hr.ToString("X8"));
                return false;
            }
            _staging = tex;
            _stagingW = (int)d.Width;
            _stagingH = (int)d.Height;
            return true;
        }

        // Yeni kare varsa staging dokuya kopyalar. false = kullanılabilir kare yok (GDI'ya düş).
        private bool PumpFrame()
        {
            if (_dupl == IntPtr.Zero)
            {
                if (DateTime.UtcNow < _nextReconnect) return false;
                _nextReconnect = DateTime.UtcNow.AddMilliseconds(500);
                if (!CreateDuplication(false)) return false;
                AppLog.Info("DXGI: yakalama yeniden bağlandı (" + DeviceName + ")");
            }

            DXGI_OUTDUPL_FRAME_INFO info;
            IntPtr resource;
            int hr = _acquire(_dupl, 0, out info, out resource);

            if (hr == DXGI_ERROR_WAIT_TIMEOUT)
                return _hasFrame; // ekran değişmedi: staging'deki son kare geçerli

            if (hr != S_OK)
            {
                if (hr != DXGI_ERROR_ACCESS_LOST)
                    AppLog.Info("DXGI: AcquireNextFrame 0x" + hr.ToString("X8"));
                DropDuplication();
                return false;
            }

            bool ok = false;
            IntPtr tex = IntPtr.Zero;
            try
            {
                Guid iidTex = IID_ID3D11Texture2D;
                if (Marshal.QueryInterface(resource, ref iidTex, out tex) == S_OK && EnsureStaging(tex))
                {
                    _copyResource(_context, _staging, tex);
                    _hasFrame = true;
                    FramesFromGpu++;
                    ok = true;
                }
            }
            finally
            {
                SafeRelease(ref tex);
                SafeRelease(ref resource);
                _releaseFrame(_dupl);
            }
            return ok || _hasFrame;
        }

        /// <summary>
        /// srcScreenRect (ekran koordinatları, OutputBounds içinde olmalı) bölgesini target'ın (0,0)'ına kopyalar.
        /// target en az srcScreenRect boyutunda, 32bpp olmalı. false dönerse çağıran GDI ile yakalamalı.
        /// </summary>
        public bool Capture(Bitmap target, Rectangle srcScreenRect)
        {
            lock (_lock)
            {
                if (_disposed || _unsupported) return false;
                try
                {
                    if (!PumpFrame()) return false;

                    Rectangle r = srcScreenRect;
                    r.Offset(-OutputBounds.X, -OutputBounds.Y);
                    if (r.X < 0 || r.Y < 0 || r.Right > _stagingW || r.Bottom > _stagingH) return false;
                    int w = Math.Min(r.Width, target.Width);
                    int h = Math.Min(r.Height, target.Height);
                    if (w <= 0 || h <= 0) return false;

                    D3D11_MAPPED_SUBRESOURCE mapped;
                    int hr = _map(_context, _staging, 0, D3D11_MAP_READ, 0, out mapped);
                    if (hr != S_OK)
                    {
                        AppLog.Info("DXGI: Map 0x" + hr.ToString("X8"));
                        DropDuplication();
                        return false;
                    }
                    try
                    {
                        BitmapData bd = target.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, target.PixelFormat);
                        try
                        {
                            long pitch = mapped.RowPitch;
                            UIntPtr rowBytes = (UIntPtr)(uint)(w * 4);
                            for (int y = 0; y < h; y++)
                            {
                                IntPtr src = new IntPtr(mapped.pData.ToInt64() + (r.Y + y) * pitch + r.X * 4L);
                                IntPtr dst = new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride);
                                CopyMemory(dst, src, rowBytes);
                            }
                        }
                        finally
                        {
                            target.UnlockBits(bd);
                        }
                    }
                    finally
                    {
                        _unmap(_context, _staging, 0);
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    AppLog.Error("DXGI yakalama", ex);
                    DropDuplication();
                    return false;
                }
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed) return;
                _disposed = true;
                DropDuplication();
                SafeRelease(ref _staging);
                SafeRelease(ref _context);
                SafeRelease(ref _device);
                SafeRelease(ref _output1);
                SafeRelease(ref _adapter);
            }
        }
    }
}
