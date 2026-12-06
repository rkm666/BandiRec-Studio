using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BandiRec
{
    // =========================================================================
    // VFW (avicap32) webcam yakalayıcı - PANO KULLANMAZ.
    // Eski yöntem her kareyi WM_CAP_EDIT_COPY ile panoya kopyalıyordu; webcam
    // açıkken kullanıcının kopyala-yapıştır yapması imkânsızdı. Artık kare
    // callback'i ile ham kare bellekte alınıp Bitmap'e çevriliyor.
    // Biçim sırası: RGB24/32 (doğrudan) -> YUY2 (elle çevrilir) -> diğerleri
    // (ICImageDecompress, Windows'taki VCM çözücüleri).
    // Tüm çağrılar UI thread'inde: Grab() içinde callback eşzamanlı çalışır.
    // =========================================================================
    public sealed class VfwWebcam : IDisposable
    {
        private const int WM_CAP_START = 0x0400;
        private const int WM_CAP_SET_CALLBACK_FRAME = WM_CAP_START + 5;
        private const int WM_CAP_DRIVER_CONNECT = WM_CAP_START + 10;
        private const int WM_CAP_DRIVER_DISCONNECT = WM_CAP_START + 11;
        private const int WM_CAP_GET_VIDEOFORMAT = WM_CAP_START + 44;
        private const int WM_CAP_SET_VIDEOFORMAT = WM_CAP_START + 45;
        private const int WM_CAP_SET_PREVIEW = WM_CAP_START + 50;
        private const int WM_CAP_GRAB_FRAME_NOSTOP = WM_CAP_START + 61;
        private const uint BI_RGB = 0;
        private const uint FOURCC_YUY2 = 0x32595559; // 'Y','U','Y','2'
        private const uint FOURCC_YUYV = 0x56595559; // 'Y','U','Y','V'

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr FrameCallback(IntPtr hWnd, IntPtr lpVHdr);

        [DllImport("avicap32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr capCreateCaptureWindowW(string lpszWindowName, int dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hwndParent, int nID);

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("msvfw32.dll")] private static extern IntPtr ICImageDecompress(IntPtr hic, uint uiFlags, IntPtr lpbiIn, IntPtr lpBits, IntPtr lpbiOut);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr hMem);
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] private static extern void CopyMemory(IntPtr dest, IntPtr src, UIntPtr count);

        private IntPtr _hwnd;
        private IntPtr _format;      // BITMAPINFO (cihazın kare biçimi)
        private int _formatSize;
        private BITMAPINFOHEADER _bih;
        private readonly FrameCallback _callback; // GC toplamasın diye alan olarak tutulur
        private bool _warnedUnsupported;

        /// <summary>Her yeni kare için (UI thread). Bitmap'in sahipliği alıcıya geçer.</summary>
        public Action<Bitmap> FrameReady;

        public int Width { get { return _bih.biWidth; } }
        public int Height { get { return Math.Abs(_bih.biHeight); } }
        public string FormatName { get; private set; }

        private VfwWebcam() { _callback = OnFrame; }

        public static VfwWebcam TryOpen(IntPtr parent)
        {
            VfwWebcam cam = new VfwWebcam();
            try
            {
                cam._hwnd = capCreateCaptureWindowW("BandiRecCam", 0, 0, 0, 320, 240, parent, 0);
                if (cam._hwnd == IntPtr.Zero) { AppLog.Info("Webcam: yakalama penceresi oluşturulamadı."); return null; }
                if (SendMessage(cam._hwnd, WM_CAP_DRIVER_CONNECT, IntPtr.Zero, IntPtr.Zero) == IntPtr.Zero)
                {
                    AppLog.Info("Webcam: kamera sürücüsüne bağlanılamadı (kamera yok ya da başka uygulama kullanıyor).");
                    cam.Dispose();
                    return null;
                }
                SendMessage(cam._hwnd, WM_CAP_SET_PREVIEW, IntPtr.Zero, IntPtr.Zero); // önizleme yok: kareyi biz isteriz
                if (!cam.ReadFormat()) { cam.Dispose(); return null; }
                cam.TryRequestRgb24();
                SendMessage(cam._hwnd, WM_CAP_SET_CALLBACK_FRAME, IntPtr.Zero, Marshal.GetFunctionPointerForDelegate(cam._callback));
                AppLog.Info(string.Format("Webcam açıldı: {0}x{1} {2}", cam.Width, cam.Height, cam.FormatName));
                return cam;
            }
            catch (Exception ex)
            {
                AppLog.Error("Webcam açılamadı", ex);
                cam.Dispose();
                return null;
            }
        }

        private bool ReadFormat()
        {
            int size = SendMessage(_hwnd, WM_CAP_GET_VIDEOFORMAT, IntPtr.Zero, IntPtr.Zero).ToInt32();
            if (size < Marshal.SizeOf(typeof(BITMAPINFOHEADER))) { AppLog.Info("Webcam: görüntü biçimi okunamadı."); return false; }
            if (_format != IntPtr.Zero) Marshal.FreeHGlobal(_format);
            _format = Marshal.AllocHGlobal(size);
            _formatSize = size;
            SendMessage(_hwnd, WM_CAP_GET_VIDEOFORMAT, (IntPtr)size, _format);
            _bih = (BITMAPINFOHEADER)Marshal.PtrToStructure(_format, typeof(BITMAPINFOHEADER));
            FormatName = DescribeFormat(_bih);
            return _bih.biWidth > 0 && _bih.biHeight != 0;
        }

        // Sıkıştırılmamış biçim iste (en hızlı yol). Sıra: aynı boyutta RGB24, YUY2; sonra 640x480.
        // Webcam videonun köşesinde ~1/5 genişlikte durduğu için 640x480 fazlasıyla yeterli.
        private void TryRequestRgb24()
        {
            if (IsDirect(_bih)) return;
            int w = _bih.biWidth, h = Math.Abs(_bih.biHeight);
            int[,] tries = { { w, h, 24 }, { w, h, 16 }, { 640, 480, 24 }, { 640, 480, 16 } };
            for (int i = 0; i < tries.GetLength(0); i++)
            {
                if (SetFormat(tries[i, 0], tries[i, 1], tries[i, 2]) && ReadFormat() && IsDirect(_bih)) return;
            }
            ReadFormat(); // hiçbiri olmadı: cihazın kendi biçimiyle devam (ör. MJPG)
        }

        private static bool IsDirect(BITMAPINFOHEADER b)
        {
            return (b.biCompression == BI_RGB && (b.biBitCount == 24 || b.biBitCount == 32)) ||
                   b.biCompression == FOURCC_YUY2 || b.biCompression == FOURCC_YUYV;
        }

        private bool SetFormat(int w, int h, int bpp)
        {
            BITMAPINFOHEADER want = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)),
                biWidth = w,
                biHeight = h,
                biPlanes = 1,
                biBitCount = (ushort)bpp,
                biCompression = bpp == 16 ? FOURCC_YUY2 : BI_RGB,
                biSizeImage = (uint)(bpp == 16 ? w * h * 2 : Stride(w, bpp) * h)
            };
            IntPtr p = Marshal.AllocHGlobal((int)want.biSize);
            try
            {
                Marshal.StructureToPtr(want, p, false);
                return SendMessage(_hwnd, WM_CAP_SET_VIDEOFORMAT, (IntPtr)want.biSize, p) != IntPtr.Zero;
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// <summary>Bir kare ister; FrameReady eşzamanlı çağrılır. UI thread'inden çağırın.</summary>
        public void Grab()
        {
            if (_hwnd != IntPtr.Zero) SendMessage(_hwnd, WM_CAP_GRAB_FRAME_NOSTOP, IntPtr.Zero, IntPtr.Zero);
        }

        private IntPtr OnFrame(IntPtr hwnd, IntPtr lpVHdr)
        {
            try
            {
                if (lpVHdr == IntPtr.Zero) return (IntPtr)1;
                IntPtr data = Marshal.ReadIntPtr(lpVHdr, 0);
                int bytesUsed = Marshal.ReadInt32(lpVHdr, IntPtr.Size + 4);
                if (data == IntPtr.Zero || bytesUsed <= 0) return (IntPtr)1;

                Bitmap bmp = Convert(data, bytesUsed);
                if (bmp != null)
                {
                    Action<Bitmap> cb = FrameReady;
                    if (cb != null) cb(bmp); else bmp.Dispose();
                }
            }
            catch (Exception ex) { AppLog.Error("Webcam karesi", ex); }
            return (IntPtr)1;
        }

        private Bitmap Convert(IntPtr data, int bytesUsed)
        {
            int w = _bih.biWidth, h = Math.Abs(_bih.biHeight);
            if (_bih.biCompression == BI_RGB && (_bih.biBitCount == 24 || _bih.biBitCount == 32))
            {
                if (bytesUsed < Stride(w, _bih.biBitCount) * h) return null;
                return FromDib(data, w, _bih.biHeight, _bih.biBitCount);
            }
            if (_bih.biCompression == FOURCC_YUY2 || _bih.biCompression == FOURCC_YUYV)
            {
                if (bytesUsed < w * h * 2) return null;
                return FromYuy2(data, w, h);
            }
            if (_bih.biCompression == FOURCC_MJPG)
                return FromMjpg(data, bytesUsed);
            return Decompress(data, bytesUsed);
        }

        private const uint FOURCC_MJPG = 0x47504A4D; // 'M','J','P','G'

        // MJPG karesi = JPEG resmi. Kameralar çoğu zaman Huffman tablolarını (DHT) atlar;
        // eksikse JPEG standardındaki (Annex K) tabloları ekleyip GDI+ ile çözeriz.
        private Bitmap FromMjpg(IntPtr data, int bytesUsed)
        {
            byte[] jpg = new byte[bytesUsed];
            Marshal.Copy(data, jpg, 0, bytesUsed);
            if (jpg.Length < 4 || jpg[0] != 0xFF || jpg[1] != 0xD8) return null;
            if (!HasHuffmanTables(jpg))
            {
                byte[] fixedJpg = new byte[jpg.Length + StandardDht.Length];
                fixedJpg[0] = 0xFF; fixedJpg[1] = 0xD8;
                Buffer.BlockCopy(StandardDht, 0, fixedJpg, 2, StandardDht.Length);
                Buffer.BlockCopy(jpg, 2, fixedJpg, 2 + StandardDht.Length, jpg.Length - 2);
                jpg = fixedJpg;
            }
            try
            {
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream(jpg))
                using (Image img = Image.FromStream(ms, false, false))
                {
                    // Köşedeki küçük pencere için 640 genişlik yeter; her kayıt karesinde kopyalandığı için küçük tut
                    int tw = Math.Min(640, img.Width);
                    int th = Math.Max(1, img.Height * tw / img.Width);
                    return new Bitmap(img, tw, th);
                }
            }
            catch (Exception ex)
            {
                if (!_warnedUnsupported) { _warnedUnsupported = true; AppLog.Error("Webcam MJPG çözülemedi", ex); }
                return null;
            }
        }

        private static bool HasHuffmanTables(byte[] j)
        {
            int i = 2;
            while (i + 3 < j.Length)
            {
                if (j[i] != 0xFF) { i++; continue; }
                byte m = j[i + 1];
                if (m == 0xC4) return true;          // DHT
                if (m == 0xDA) return false;         // SOS: tablo görmeden veriye geldik
                if (m == 0xD8 || m == 0x01 || (m >= 0xD0 && m <= 0xD7) || m == 0xFF) { i += 2; continue; }
                int len = (j[i + 2] << 8) | j[i + 3];
                i += 2 + len;
            }
            return false;
        }

        private static readonly byte[] StandardDht = BuildStandardDht();

        private static byte[] BuildStandardDht()
        {
            byte[] dcLumBits = { 0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0 };
            byte[] dcChrBits = { 0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0 };
            byte[] dcVals = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
            byte[] acLumBits = { 0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 0x7d };
            byte[] acLumVals = {
                0x01,0x02,0x03,0x00,0x04,0x11,0x05,0x12,0x21,0x31,0x41,0x06,0x13,0x51,0x61,0x07,
                0x22,0x71,0x14,0x32,0x81,0x91,0xa1,0x08,0x23,0x42,0xb1,0xc1,0x15,0x52,0xd1,0xf0,
                0x24,0x33,0x62,0x72,0x82,0x09,0x0a,0x16,0x17,0x18,0x19,0x1a,0x25,0x26,0x27,0x28,
                0x29,0x2a,0x34,0x35,0x36,0x37,0x38,0x39,0x3a,0x43,0x44,0x45,0x46,0x47,0x48,0x49,
                0x4a,0x53,0x54,0x55,0x56,0x57,0x58,0x59,0x5a,0x63,0x64,0x65,0x66,0x67,0x68,0x69,
                0x6a,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7a,0x83,0x84,0x85,0x86,0x87,0x88,0x89,
                0x8a,0x92,0x93,0x94,0x95,0x96,0x97,0x98,0x99,0x9a,0xa2,0xa3,0xa4,0xa5,0xa6,0xa7,
                0xa8,0xa9,0xaa,0xb2,0xb3,0xb4,0xb5,0xb6,0xb7,0xb8,0xb9,0xba,0xc2,0xc3,0xc4,0xc5,
                0xc6,0xc7,0xc8,0xc9,0xca,0xd2,0xd3,0xd4,0xd5,0xd6,0xd7,0xd8,0xd9,0xda,0xe1,0xe2,
                0xe3,0xe4,0xe5,0xe6,0xe7,0xe8,0xe9,0xea,0xf1,0xf2,0xf3,0xf4,0xf5,0xf6,0xf7,0xf8,
                0xf9,0xfa };
            byte[] acChrBits = { 0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 0x77 };
            byte[] acChrVals = {
                0x00,0x01,0x02,0x03,0x11,0x04,0x05,0x21,0x31,0x06,0x12,0x41,0x51,0x07,0x61,0x71,
                0x13,0x22,0x32,0x81,0x08,0x14,0x42,0x91,0xa1,0xb1,0xc1,0x09,0x23,0x33,0x52,0xf0,
                0x15,0x62,0x72,0xd1,0x0a,0x16,0x24,0x34,0xe1,0x25,0xf1,0x17,0x18,0x19,0x1a,0x26,
                0x27,0x28,0x29,0x2a,0x35,0x36,0x37,0x38,0x39,0x3a,0x43,0x44,0x45,0x46,0x47,0x48,
                0x49,0x4a,0x53,0x54,0x55,0x56,0x57,0x58,0x59,0x5a,0x63,0x64,0x65,0x66,0x67,0x68,
                0x69,0x6a,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7a,0x82,0x83,0x84,0x85,0x86,0x87,
                0x88,0x89,0x8a,0x92,0x93,0x94,0x95,0x96,0x97,0x98,0x99,0x9a,0xa2,0xa3,0xa4,0xa5,
                0xa6,0xa7,0xa8,0xa9,0xaa,0xb2,0xb3,0xb4,0xb5,0xb6,0xb7,0xb8,0xb9,0xba,0xc2,0xc3,
                0xc4,0xc5,0xc6,0xc7,0xc8,0xc9,0xca,0xd2,0xd3,0xd4,0xd5,0xd6,0xd7,0xd8,0xd9,0xda,
                0xe2,0xe3,0xe4,0xe5,0xe6,0xe7,0xe8,0xe9,0xea,0xf2,0xf3,0xf4,0xf5,0xf6,0xf7,0xf8,
                0xf9,0xfa };

            System.IO.MemoryStream s = new System.IO.MemoryStream();
            int len = 2 + (17 + dcVals.Length) * 2 + (17 + acLumVals.Length) + (17 + acChrVals.Length);
            s.WriteByte(0xFF); s.WriteByte(0xC4); s.WriteByte((byte)(len >> 8)); s.WriteByte((byte)(len & 0xFF));
            WriteTable(s, 0x00, dcLumBits, dcVals);
            WriteTable(s, 0x10, acLumBits, acLumVals);
            WriteTable(s, 0x01, dcChrBits, dcVals);
            WriteTable(s, 0x11, acChrBits, acChrVals);
            return s.ToArray();
        }

        private static void WriteTable(System.IO.MemoryStream s, byte classId, byte[] bits, byte[] vals)
        {
            s.WriteByte(classId);
            s.Write(bits, 0, bits.Length);
            s.Write(vals, 0, vals.Length);
        }

        private static int Stride(int width, int bpp) { return ((width * bpp + 31) / 32) * 4; }

        // Paketli DIB (alttan üste ya da üstten alta) -> Bitmap
        private static Bitmap FromDib(IntPtr bits, int w, int biHeight, int bpp)
        {
            int h = Math.Abs(biHeight);
            bool bottomUp = biHeight > 0;
            int srcStride = Stride(w, bpp);
            Bitmap bmp = new Bitmap(w, h, bpp == 32 ? PixelFormat.Format32bppRgb : PixelFormat.Format24bppRgb);
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
            try
            {
                UIntPtr rowBytes = (UIntPtr)(uint)(w * bpp / 8);
                for (int y = 0; y < h; y++)
                {
                    int sy = bottomUp ? (h - 1 - y) : y;
                    CopyMemory(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), new IntPtr(bits.ToInt64() + (long)sy * srcStride), rowBytes);
                }
            }
            finally { bmp.UnlockBits(bd); }
            return bmp;
        }

        // YUY2 (Y0 U Y1 V) -> BGR24, BT.601
        private static Bitmap FromYuy2(IntPtr data, int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte[] src = new byte[w * 2];
                byte[] dst = new byte[w * 3];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(data.ToInt64() + (long)y * w * 2), src, 0, src.Length);
                    for (int x = 0, si = 0, di = 0; x + 1 < w; x += 2, si += 4, di += 6)
                    {
                        int d = src[si + 1] - 128, e = src[si + 3] - 128;
                        int rv = 409 * e + 128, gv = -100 * d - 208 * e + 128, bv = 516 * d + 128;
                        int c0 = 298 * (src[si] - 16), c1 = 298 * (src[si + 2] - 16);
                        dst[di] = Clip((c0 + bv) >> 8); dst[di + 1] = Clip((c0 + gv) >> 8); dst[di + 2] = Clip((c0 + rv) >> 8);
                        dst[di + 3] = Clip((c1 + bv) >> 8); dst[di + 4] = Clip((c1 + gv) >> 8); dst[di + 5] = Clip((c1 + rv) >> 8);
                    }
                    Marshal.Copy(dst, 0, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), dst.Length);
                }
            }
            finally { bmp.UnlockBits(bd); }
            return bmp;
        }

        private static byte Clip(int v) { return (byte)(v < 0 ? 0 : (v > 255 ? 255 : v)); }

        // MJPG vb.: Windows'taki VCM çözücüsü ile varsayılan RGB'ye çöz
        private Bitmap Decompress(IntPtr data, int bytesUsed)
        {
            IntPtr fmt = Marshal.AllocHGlobal(_formatSize);
            IntPtr hDib = IntPtr.Zero;
            try
            {
                CopyMemory(fmt, _format, (UIntPtr)(uint)_formatSize);
                Marshal.WriteInt32(fmt, 20, bytesUsed); // biSizeImage = bu karenin boyutu
                hDib = ICImageDecompress(IntPtr.Zero, 0, fmt, data, IntPtr.Zero);
                if (hDib == IntPtr.Zero)
                {
                    if (!_warnedUnsupported)
                    {
                        _warnedUnsupported = true;
                        AppLog.Info("Webcam: " + FormatName + " biçimi için Windows'ta çözücü bulunamadı; webcam görüntüsü eklenemiyor.");
                    }
                    return null;
                }
                IntPtr p = GlobalLock(hDib);
                try
                {
                    BITMAPINFOHEADER o = (BITMAPINFOHEADER)Marshal.PtrToStructure(p, typeof(BITMAPINFOHEADER));
                    if (o.biCompression != BI_RGB || (o.biBitCount != 24 && o.biBitCount != 32)) return null;
                    IntPtr bits = new IntPtr(p.ToInt64() + o.biSize + o.biClrUsed * 4);
                    return FromDib(bits, o.biWidth, o.biHeight, o.biBitCount);
                }
                finally { GlobalUnlock(hDib); }
            }
            finally
            {
                if (hDib != IntPtr.Zero) GlobalFree(hDib);
                Marshal.FreeHGlobal(fmt);
            }
        }

        private static string DescribeFormat(BITMAPINFOHEADER b)
        {
            if (b.biCompression == BI_RGB) return "RGB" + b.biBitCount;
            uint c = b.biCompression;
            char[] cc = { (char)(c & 0xFF), (char)((c >> 8) & 0xFF), (char)((c >> 16) & 0xFF), (char)((c >> 24) & 0xFF) };
            return new string(cc);
        }

        public void Dispose()
        {
            FrameReady = null;
            if (_hwnd != IntPtr.Zero)
            {
                try
                {
                    SendMessage(_hwnd, WM_CAP_SET_CALLBACK_FRAME, IntPtr.Zero, IntPtr.Zero);
                    SendMessage(_hwnd, WM_CAP_DRIVER_DISCONNECT, IntPtr.Zero, IntPtr.Zero);
                    DestroyWindow(_hwnd);
                }
                catch (Exception ex) { AppLog.Error(ex); }
                _hwnd = IntPtr.Zero;
            }
            if (_format != IntPtr.Zero) { Marshal.FreeHGlobal(_format); _format = IntPtr.Zero; }
        }
    }
}
