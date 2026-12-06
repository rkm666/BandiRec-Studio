using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BandiRec
{
    // =========================================================================
    // HARDWARE-ACCELERATED H.264 + AAC .MP4 WRITER (Windows Media Foundation)
    // Uses NVIDIA NVENC / AMD AMF / Intel QSV automatically via IMFSinkWriter!
    // Zero external DLLs, 60 FPS capable, tiny .MP4 files playable everywhere.
    // =========================================================================
    public class Mp4HardwareWriter : IDisposable
    {
        private const uint MF_VERSION = 0x00020070;
        private const int MFSTARTUP_NOSOCKET = 1;

        // Media Foundation GUIDs
        private static readonly Guid MF_MT_MAJOR_TYPE          = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        private static readonly Guid MF_MT_SUBTYPE             = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        private static readonly Guid MF_MT_AVG_BITRATE         = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        private static readonly Guid MF_MT_INTERLACE_MODE      = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        private static readonly Guid MF_MT_FRAME_SIZE          = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        private static readonly Guid MF_MT_FRAME_RATE          = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        private static readonly Guid MF_MT_PIXEL_ASPECT_RATIO  = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        private static readonly Guid MF_MT_DEFAULT_STRIDE      = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        private static readonly Guid MF_MT_ALL_SAMPLES_INDEP   = new Guid("c9173739-5e56-461c-b713-46fb995cb95f");
        private static readonly Guid MF_MT_AUDIO_NUM_CHANNELS  = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
        private static readonly Guid MF_MT_AUDIO_SAMPLES_PER_S = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        private static readonly Guid MF_MT_AUDIO_BITS_PER_SAMP = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
        private static readonly Guid MF_MT_AUDIO_AVG_BYTES_SEC = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731");
        private static readonly Guid MF_MT_AUDIO_BLOCK_ALIGNMENT = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d");

        private static readonly Guid MFMediaType_Video         = new Guid("73646976-0000-0010-8000-00aa00389b71");
        private static readonly Guid MFMediaType_Audio         = new Guid("73647561-0000-0010-8000-00aa00389b71");
        private static readonly Guid MFVideoFormat_H264        = new Guid("34363248-0000-0010-8000-00aa00389b71");
        private static readonly Guid MFVideoFormat_RGB32       = new Guid("00000016-0000-0010-8000-00aa00389b71");
        private static readonly Guid MFAudioFormat_AAC         = new Guid("00001610-0000-0010-8000-00aa00389b71");
        private static readonly Guid MFAudioFormat_PCM         = new Guid("00000001-0000-0010-8000-00aa00389b71");

        private static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");
        private static readonly Guid MF_SINK_WRITER_DISABLE_THROTTLING       = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f");

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFStartup(uint version, int dwFlags);

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFShutdown();

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFCreateAttributes(out IMFAttributes ppMFAttributes, uint cInitialSize);

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFCreateMediaType(out IMFMediaType ppMFType);

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFCreateMemoryBuffer(uint cbMaxLength, out IMFMediaBuffer ppBuffer);

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFCreateSample(out IMFSample ppSample);

        [DllImport("mfreadwrite.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int MFCreateSinkWriterFromURL(
            [MarshalAs(UnmanagedType.LPWStr)] string pwszOutputURL,
            IntPtr pByteStream,
            IMFAttributes pAttributes,
            out IMFSinkWriter ppSinkWriter);

        [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFAttributes
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare();
            void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID();
            void GetStringLength(); void GetString(); void GetAllocatedString();
            void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
            int SetItem(ref Guid guidKey, IntPtr value);
            void DeleteItem(); void DeleteAllItems();
            int SetUINT32(ref Guid guidKey, uint unValue);
            int SetUINT64(ref Guid guidKey, ulong unValue);
            int SetDouble(ref Guid guidKey, double fValue);
            int SetGUID(ref Guid guidKey, ref Guid guidValue);
            int SetString(ref Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
            void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore();
            void GetCount(); void GetItemByIndex(); void CopyAllItems();
        }

        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFMediaType : IMFAttributes
        {
            // Inherits all 30 IMFAttributes slots
            new void GetItem(); new void GetItemType(); new void CompareItem(); new void Compare();
            new void GetUINT32(); new void GetUINT64(); new void GetDouble(); new void GetGUID();
            new void GetStringLength(); new void GetString(); new void GetAllocatedString();
            new void GetBlobSize(); new void GetBlob(); new void GetAllocatedBlob(); new void GetUnknown();
            new int SetItem(ref Guid guidKey, IntPtr value);
            new void DeleteItem(); new void DeleteAllItems();
            new int SetUINT32(ref Guid guidKey, uint unValue);
            new int SetUINT64(ref Guid guidKey, ulong unValue);
            new int SetDouble(ref Guid guidKey, double fValue);
            new int SetGUID(ref Guid guidKey, ref Guid guidValue);
            new int SetString(ref Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
            new void SetBlob(); new void SetUnknown(); new void LockStore(); new void UnlockStore();
            new void GetCount(); new void GetItemByIndex(); new void CopyAllItems();
        }

        [ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFMediaBuffer
        {
            int Lock(out IntPtr ppbBuffer, out uint pcbMaxLength, out uint pcbCurrentLength);
            int Unlock();
            int GetCurrentLength(out uint pcbCurrentLength);
            int SetCurrentLength(uint cbCurrentLength);
            int GetMaxLength(out uint pcbMaxLength);
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSample : IMFAttributes
        {
            new void GetItem(); new void GetItemType(); new void CompareItem(); new void Compare();
            new void GetUINT32(); new void GetUINT64(); new void GetDouble(); new void GetGUID();
            new void GetStringLength(); new void GetString(); new void GetAllocatedString();
            new void GetBlobSize(); new void GetBlob(); new void GetAllocatedBlob(); new void GetUnknown();
            new int SetItem(ref Guid guidKey, IntPtr value);
            new void DeleteItem(); new void DeleteAllItems();
            new int SetUINT32(ref Guid guidKey, uint unValue);
            new int SetUINT64(ref Guid guidKey, ulong unValue);
            new int SetDouble(ref Guid guidKey, double fValue);
            new int SetGUID(ref Guid guidKey, ref Guid guidValue);
            new int SetString(ref Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
            new void SetBlob(); new void SetUnknown(); new void LockStore(); new void UnlockStore();
            new void GetCount(); new void GetItemByIndex(); new void CopyAllItems();

            int GetSampleFlags(out uint pdwSampleFlags);
            int SetSampleFlags(uint dwSampleFlags);
            int GetSampleTime(out long phnsSampleTime);
            int SetSampleTime(long hnsSampleTime);
            int GetSampleDuration(out long phnsSampleDuration);
            int SetSampleDuration(long hnsSampleDuration);
            int GetBufferCount(out uint pdwBufferCount);
            int GetBufferByIndex(uint dwIndex, out IMFMediaBuffer ppBuffer);
            int ConvertToContiguousBuffer(out IMFMediaBuffer ppBuffer);
            int AddBuffer(IMFMediaBuffer pBuffer);
        }

        [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSinkWriter
        {
            int AddStream(IMFMediaType pTargetMediaType, out uint pdwStreamIndex);
            int SetInputMediaType(uint dwStreamIndex, IMFMediaType pInputMediaType, IMFAttributes pEncodingParameters);
            int BeginWriting();
            int WriteSample(uint dwStreamIndex, IMFSample pSample);
            int SendStreamTick(uint dwStreamIndex, long llTimestamp);
            int PlaceMarker(int eMarkerType, uint dwStreamIndex, IntPtr pvContext);
            int NotifyEndOfSegment(uint dwStreamIndex);
            int Flush(uint dwStreamIndex);
            int Finalize_();
        }

        private static bool _mfGlobalInitialized = false;
        private static readonly object _mfInitLock = new object();

        private IMFSinkWriter _sinkWriter;
        private uint _videoStreamIdx;
        private uint _audioStreamIdx;
        private bool _hasAudio;
        private int _width;
        private int _height;
        private int _fps;
        private readonly object _writeLock = new object();
        private bool _closed = false;

        private static ulong Pack2UInt32(uint high, uint low)
        {
            return (((ulong)high) << 32) | low;
        }

        private static void CheckHr(int hr, string step)
        {
            if (hr < 0)
                throw new COMException("Media Foundation H.264 hatası (" + step + "): 0x" + hr.ToString("X8"), hr);
        }

        // Çözünürlük ve FPS'e göre ölçeklenen bitrate.
        // 1080p30 ≈ 7.5 / 11 / 17 Mbps (Düşük / Orta / Yüksek). FPS artışı doğrusal değil (60fps ≈ x1.6).
        public static uint ComputeBitrate(int width, int height, int fps, long qualityPercent)
        {
            double bitsPerPixel = qualityPercent >= 95 ? 0.28 : (qualityPercent >= 85 ? 0.18 : 0.12);
            double effectiveFps = 30.0 * Math.Pow(Math.Max(1, fps) / 30.0, 0.7);
            double bps = (double)width * height * effectiveFps * bitsPerPixel;
            bps = Math.Max(2000000.0, Math.Min(100000000.0, bps));
            return (uint)bps;
        }

        public Mp4HardwareWriter(string filePath, int width, int height, int fps, long qualityPercent, bool hasAudio)
        {
            // H.264 en/boy çift sayı ister. Tek sayıysa 1 piksel kırp (kopyalama döngüsü stride farkını zaten idare ediyor).
            _width = width & ~1;
            _height = height & ~1;
            if (_width < 32 || _height < 32)
                throw new ArgumentException("Kayıt alanı çok küçük (" + width + "x" + height + "). En az 32x32 olmalı.");
            _fps = fps;
            _hasAudio = hasAudio;

            // Initialize Media Foundation ONCE per process (calling MFShutdown after every recording resets NVENC/D3D and causes black screen flash!)
            lock (_mfInitLock)
            {
                if (!_mfGlobalInitialized)
                {
                    CheckHr(MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET), "MFStartup");
                    _mfGlobalInitialized = true;
                }
            }

            IMFAttributes attrs;
            CheckHr(MFCreateAttributes(out attrs, 2), "MFCreateAttributes");
            Guid hwKey = MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS;
            Guid thrKey = MF_SINK_WRITER_DISABLE_THROTTLING;
            attrs.SetUINT32(ref hwKey, 1);
            attrs.SetUINT32(ref thrKey, 1);

            CheckHr(MFCreateSinkWriterFromURL(filePath, IntPtr.Zero, attrs, out _sinkWriter), "MFCreateSinkWriterFromURL");

            // 1. Configure H.264 Output Video Stream
            uint bitrate = ComputeBitrate(_width, _height, fps, qualityPercent);

            IMFMediaType vidOut;
            CheckHr(MFCreateMediaType(out vidOut), "CreateVideoOut");
            Guid kMajor = MF_MT_MAJOR_TYPE, kSub = MF_MT_SUBTYPE, kBit = MF_MT_AVG_BITRATE, kInt = MF_MT_INTERLACE_MODE;
            Guid kSize = MF_MT_FRAME_SIZE, kRate = MF_MT_FRAME_RATE, kPar = MF_MT_PIXEL_ASPECT_RATIO;
            Guid vMajor = MFMediaType_Video, vH264 = MFVideoFormat_H264, vRgb32 = MFVideoFormat_RGB32;

            vidOut.SetGUID(ref kMajor, ref vMajor);
            vidOut.SetGUID(ref kSub, ref vH264);
            vidOut.SetUINT32(ref kBit, bitrate);
            vidOut.SetUINT32(ref kInt, 2); // Progressive
            vidOut.SetUINT64(ref kSize, Pack2UInt32((uint)_width, (uint)_height));
            vidOut.SetUINT64(ref kRate, Pack2UInt32((uint)_fps, 1));
            vidOut.SetUINT64(ref kPar, Pack2UInt32(1, 1));
            CheckHr(_sinkWriter.AddStream(vidOut, out _videoStreamIdx), "AddVideoStream");

            // 2. Configure RGB32 Input Video Stream (Top-Down stride = +width*4)
            IMFMediaType vidIn;
            CheckHr(MFCreateMediaType(out vidIn), "CreateVideoIn");
            vidIn.SetGUID(ref kMajor, ref vMajor);
            vidIn.SetGUID(ref kSub, ref vRgb32);
            vidIn.SetUINT32(ref kInt, 2);
            vidIn.SetUINT64(ref kSize, Pack2UInt32((uint)_width, (uint)_height));
            vidIn.SetUINT64(ref kRate, Pack2UInt32((uint)_fps, 1));
            vidIn.SetUINT64(ref kPar, Pack2UInt32(1, 1));
            Guid kStride = MF_MT_DEFAULT_STRIDE;
            vidIn.SetUINT32(ref kStride, (uint)(_width * 4)); // Positive stride = top-down Bitmap!
            CheckHr(_sinkWriter.SetInputMediaType(_videoStreamIdx, vidIn, null), "SetVideoInputType");

            // 3. Configure AAC Audio Stream (44.1kHz Stereo 192kbps)
            if (_hasAudio)
            {
                IMFMediaType audOut;
                CheckHr(MFCreateMediaType(out audOut), "CreateAudioOut");
                Guid aMajor = MFMediaType_Audio, aAac = MFAudioFormat_AAC, aPcm = MFAudioFormat_PCM;
                Guid kCh = MF_MT_AUDIO_NUM_CHANNELS, kSr = MF_MT_AUDIO_SAMPLES_PER_S, kBps = MF_MT_AUDIO_BITS_PER_SAMP;
                Guid kAvg = MF_MT_AUDIO_AVG_BYTES_SEC, kBlk = MF_MT_AUDIO_BLOCK_ALIGNMENT;

                audOut.SetGUID(ref kMajor, ref aMajor);
                audOut.SetGUID(ref kSub, ref aAac);
                audOut.SetUINT32(ref kCh, DualAudioEngine.TargetChannels);
                audOut.SetUINT32(ref kSr, DualAudioEngine.TargetSampleRate);
                audOut.SetUINT32(ref kBps, 16);
                audOut.SetUINT32(ref kAvg, 24000); // 192 kbps AAC
                CheckHr(_sinkWriter.AddStream(audOut, out _audioStreamIdx), "AddAudioStream");

                IMFMediaType audIn;
                CheckHr(MFCreateMediaType(out audIn), "CreateAudioIn");
                audIn.SetGUID(ref kMajor, ref aMajor);
                audIn.SetGUID(ref kSub, ref aPcm);
                audIn.SetUINT32(ref kCh, DualAudioEngine.TargetChannels);
                audIn.SetUINT32(ref kSr, DualAudioEngine.TargetSampleRate);
                audIn.SetUINT32(ref kBps, 16);
                audIn.SetUINT32(ref kBlk, DualAudioEngine.TargetChannels * 2);
                audIn.SetUINT32(ref kAvg, DualAudioEngine.TargetSampleRate * DualAudioEngine.TargetChannels * 2);
                CheckHr(_sinkWriter.SetInputMediaType(_audioStreamIdx, audIn, null), "SetAudioInputType");
            }

            CheckHr(_sinkWriter.BeginWriting(), "BeginWriting");
        }

        // Writes a 32-bit BGRA Bitmap directly to GPU H.264 encoder with exact 100ns timestamp!
        public void WriteVideoFrame(Bitmap bmp, long timestamp100ns, long duration100ns)
        {
            if (_closed || _sinkWriter == null) return;

            int byteCount = _width * _height * 4;
            IMFMediaBuffer buffer;
            CheckHr(MFCreateMemoryBuffer((uint)byteCount, out buffer), "CreateVideoBuf");

            IntPtr dstPtr;
            uint maxLen, curLen;
            CheckHr(buffer.Lock(out dstPtr, out maxLen, out curLen), "LockVideoBuf");
            try
            {
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, _width, _height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try
                {
                    // Copy top-down RGB32 directly into Media Foundation buffer
                    int rowBytes = _width * 4;
                    if (bd.Stride == rowBytes)
                    {
                        CopyMemory(dstPtr, bd.Scan0, (UIntPtr)byteCount);
                    }
                    else
                    {
                        for (int y = 0; y < _height; y++)
                        {
                            CopyMemory(IntPtr.Add(dstPtr, y * rowBytes), IntPtr.Add(bd.Scan0, y * bd.Stride), (UIntPtr)rowBytes);
                        }
                    }
                }
                finally
                {
                    bmp.UnlockBits(bd);
                }
            }
            finally
            {
                buffer.Unlock();
            }

            buffer.SetCurrentLength((uint)byteCount);

            IMFSample sample;
            CheckHr(MFCreateSample(out sample), "CreateVideoSample");
            sample.AddBuffer(buffer);
            sample.SetSampleTime(timestamp100ns);
            sample.SetSampleDuration(duration100ns);

            lock (_writeLock)
            {
                if (!_closed && _sinkWriter != null)
                    _sinkWriter.WriteSample(_videoStreamIdx, sample);
            }

            Marshal.ReleaseComObject(sample);
            Marshal.ReleaseComObject(buffer);
        }

        public void WriteAudioSample(byte[] pcmBytes, long timestamp100ns, long duration100ns)
        {
            if (_closed || !_hasAudio || _sinkWriter == null || pcmBytes == null || pcmBytes.Length == 0)
                return;

            IMFMediaBuffer buffer;
            CheckHr(MFCreateMemoryBuffer((uint)pcmBytes.Length, out buffer), "CreateAudioBuf");

            IntPtr dstPtr;
            uint maxLen, curLen;
            CheckHr(buffer.Lock(out dstPtr, out maxLen, out curLen), "LockAudioBuf");
            try
            {
                Marshal.Copy(pcmBytes, 0, dstPtr, pcmBytes.Length);
            }
            finally
            {
                buffer.Unlock();
            }
            buffer.SetCurrentLength((uint)pcmBytes.Length);

            IMFSample sample;
            CheckHr(MFCreateSample(out sample), "CreateAudioSample");
            sample.AddBuffer(buffer);
            sample.SetSampleTime(timestamp100ns);
            sample.SetSampleDuration(duration100ns);

            lock (_writeLock)
            {
                if (!_closed && _sinkWriter != null)
                    _sinkWriter.WriteSample(_audioStreamIdx, sample);
            }

            Marshal.ReleaseComObject(sample);
            Marshal.ReleaseComObject(buffer);
        }

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void CopyMemory(IntPtr dest, IntPtr src, UIntPtr count);

        // Normal bitişte çağrılır: MP4'ü sonlandırır, başarısızsa hata fırlatır (dosya bozuk demektir).
        public void Finish()
        {
            lock (_writeLock)
            {
                if (_closed) return;
                _closed = true;
                if (_sinkWriter == null) return;
                try
                {
                    // [PreserveSig] olmadığı için başarısızlık COMException olarak gelir.
                    _sinkWriter.Finalize_();
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("MP4 sonlandırılamadı, dosya bozuk olabilir: " + ex.Message, ex);
                }
                finally
                {
                    try { Marshal.ReleaseComObject(_sinkWriter); } catch (Exception ex) { AppLog.Error(ex); }
                    _sinkWriter = null;
                }
            }
        }

        // Hata yolunda temizlik: fırlatmaz, sadece loglar.
        public void Close()
        {
            try { Finish(); }
            catch (Exception ex) { AppLog.Error("MP4 kapatma", ex); }
        }

        public void Dispose()
        {
            Close();
        }
    }
}
