using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BandiRec
{
    public partial class MainForm : Form
    {
        // Hotkey IDs
        private const int HOTKEY_REC_STOP = 9001; // F12
        private const int HOTKEY_PAUSE    = 9002; // F10
        private const int HOTKEY_IMAGE    = 9003; // F11
        private const int HOTKEY_DRAW     = 9004; // F9
        private const int HOTKEY_ZOOM     = 9005; // F8
        private const int HOTKEY_KEYCAST  = 9006; // F7
        private const int WM_HOTKEY       = 0x0312;

        // Frameless Window Dragging
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        // Recording & Capture State
        private volatile bool _isRecording = false;
        private volatile bool _isPaused = false;
        private volatile bool _isRunning = true;
        private volatile bool _previewEnabled = true;
        private volatile bool _hideSelfFromCapture = true;
        private bool _isRegionMode = false;
        private RegionFrameForm _regionForm;
        private FloatingHudForm _hudForm;
        private ScreenDrawOverlayForm _drawOverlay;
        private Thread _recordThread;
        private volatile string _lastRecordError;

        // GPU (DXGI) ekran yakalama
        private volatile bool _gpuCapture = true;
        private readonly object _dxgiLock = new object();
        private DxgiDesktopCapture _dxgi;
        private DateTime _dxgiRetryAt = DateTime.MinValue;
        private Bitmap _previewGpuScratch;
        private Thread _previewThread;
        private DualAudioEngine _audioEngine;
        private string _outputFolder;
        private DateTime _recordStartTime;
        private TimeSpan _pausedAccumulated = TimeSpan.Zero;
        private DateTime _pauseStartTime;

        // Capture Mode: 0 = Full Screen (Selected Monitor), 1 = Region, 2 = Specific Window
        private int _captureMode = 0;
        private int _selectedMonitorIndex = 0;
        private IntPtr _targetWindowHandle = IntPtr.Zero;
        private string _targetWindowTitle = "";

        // Persistent Settings (v1.3)
        private string _settingsPath;
        private bool _darkMode = true;
        private int _targetFps = 24;
        private long _videoQuality = 85L;
        private bool _showCursor = true;
        private bool _cursorHighlight = false;
        private bool _cursorClickEffects = false;
        private bool _webcamOverlay = false;
        private int _webcamCorner = 0;
        private string _imageFormat = "PNG";
        private bool _savedMicEnabled = true;
        private bool _savedDesktopEnabled = true;
        private int _micVolumePct = 100;
        private int _desktopVolumePct = 100;
        private bool _countdownEnabled = true;
        private bool _floatingHudEnabled = true;
        private bool _watermarkEnabled = false;
        private string _watermarkText = "BandiRec Studio";
        private int _autoStopMinutes = 0;
        private bool _minimizeToTray = true;
        private Keys _keyRecStop = Keys.F12;
        private Keys _keyPause   = Keys.F10;
        private Keys _keySnap    = Keys.F11;
        private Keys _keyDraw    = Keys.F9;
        private Keys _keyZoom    = Keys.F8;
        private Keys _keyKeyCast = Keys.F7;

        // Dynamic Zoom (Loom / Camtasia Smooth Pan & Zoom)
        private volatile bool _zoomActive = false;
        private float _zoomLevelSetting = 1.0f;
        private float _currentZoom = 1.0f;
        private float _targetZoom = 1.0f;

        // Key Cast (Live Keystroke HUD)
        private bool _keyCastEnabled = true;
        private bool _keyCastOnScreen = true;
        private KeyCastOverlayForm _keyCastOverlay;

        // System Tray
        private NotifyIcon _trayIcon;
        private bool _forceExit = false;

        // Webcam State
        private VfwWebcam _webcam;
        private Panel _webcamHostPanel;
        private Bitmap _latestWebcamFrame;
        private readonly object _webcamLock = new object();

        // Click Ripples
        private struct ClickRipple
        {
            public Point ScreenPos;
            public bool IsRightClick;
            public DateTime Time;
        }
        private readonly List<ClickRipple> _ripples = new List<ClickRipple>();
        private readonly object _rippleLock = new object();
        private bool _prevLeftDown = false;
        private bool _prevRightDown = false;

        private System.Windows.Forms.Timer _uiTimer;
        private bool _countingDown;

        // Preview Double Buffers
        private Bitmap _previewBufferA;
        private Bitmap _previewBufferB;
        private bool _useBufferA = true;

        public MainForm()
        {
            _outputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "BandiRec");
            string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BandiRec Studio");
            if (!Directory.Exists(appDataDir)) Directory.CreateDirectory(appDataDir);
            _settingsPath = Path.Combine(appDataDir, "settings.ini");

            LoadSettings();
            ProTheme.SetTheme(_darkMode);

            if (!Directory.Exists(_outputFolder))
                Directory.CreateDirectory(_outputFolder);

            // Mikrofon kimlikleri cihaz takılıp çıkınca kayar: ada göre eşleştir
            _audioEngine = new DualAudioEngine(ResolveMicDeviceId(_micDeviceName));
            _audioEngine.MicEnabled = _savedMicEnabled;
            _audioEngine.DesktopEnabled = _savedDesktopEnabled;
            _audioEngine.MicGain = _micVolumePct / 100f;
            _audioEngine.DesktopGain = _desktopVolumePct / 100f;

            InitializeComponent();
            InitializeSystemTray();
            ApplyLoadedUiStates();
            RegisterGlobalHotkeys();
            ApplyCaptureVisibility();

            _regionForm = new RegionFrameForm();
            _regionForm.RegionChanged += (s, e) => UpdateResolutionDisplay();

            _audioEngine.StartMonitoringAndCapture();

            ScreenZoomEngine.ZoomLevelChanged += newLevel =>
            {
                if (this.IsDisposed || !this.IsHandleCreated) return;
                try
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        if (this.IsDisposed) return;
                        _targetZoom = newLevel;
                        if (newLevel <= 1.005f && !ScreenZoomEngine.IsZoomed)
                        {
                            _zoomActive = false;
                            if (_hudForm != null && !_hudForm.IsDisposed)
                                _hudForm.UpdateZoomState(false);
                        }
                        else
                        {
                            _zoomActive = true;
                            if (_hudForm != null && !_hudForm.IsDisposed)
                                _hudForm.UpdateZoomState(true);
                        }
                    });
                }
                catch (Exception logEx) { AppLog.Error(logEx); }
            };

            _uiTimer = new System.Windows.Forms.Timer();
            _uiTimer.Interval = 55;
            _uiTimer.Tick += OnUiTimerTick;
            _uiTimer.Start();

            StartBackgroundPreviewLoop();
            RefreshFileList();
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(_settingsPath)) return;
                foreach (string line in File.ReadAllLines(_settingsPath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    int intVal;
                    long longVal;
                    bool boolVal;

                    switch (key)
                    {
                        case "DarkMode": if (bool.TryParse(val, out boolVal)) _darkMode = boolVal; break;
                        case "Fps": if (int.TryParse(val, out intVal)) _targetFps = intVal; break;
                        case "Quality": if (long.TryParse(val, out longVal)) _videoQuality = longVal; break;
                        case "GpuCapture": if (bool.TryParse(val, out boolVal)) _gpuCapture = boolVal; break;
                        case "MicDevice": _micDeviceName = val; break;
                        case "ShowCursor": if (bool.TryParse(val, out boolVal)) _showCursor = boolVal; break;
                        case "CursorHighlight": if (bool.TryParse(val, out boolVal)) _cursorHighlight = boolVal; break;
                        case "CursorClicks": if (bool.TryParse(val, out boolVal)) _cursorClickEffects = boolVal; break;
                        case "HideSelf": if (bool.TryParse(val, out boolVal)) _hideSelfFromCapture = boolVal; break;
                        case "PreviewEnabled": if (bool.TryParse(val, out boolVal)) _previewEnabled = boolVal; break;
                        case "WebcamCorner": if (int.TryParse(val, out intVal)) _webcamCorner = Math.Max(0, Math.Min(3, intVal)); break;
                        case "ImageFormat": if (val == "PNG" || val == "JPG" || val == "BMP") _imageFormat = val; break;
                        case "MicEnabled": if (bool.TryParse(val, out boolVal)) _savedMicEnabled = boolVal; break;
                        case "DesktopEnabled": if (bool.TryParse(val, out boolVal)) _savedDesktopEnabled = boolVal; break;
                        case "OutputFolder": if (!string.IsNullOrEmpty(val)) _outputFolder = val; break;
                        case "Countdown": if (bool.TryParse(val, out boolVal)) _countdownEnabled = boolVal; break;
                        case "FloatingHud": if (bool.TryParse(val, out boolVal)) _floatingHudEnabled = boolVal; break;
                        case "Watermark": if (bool.TryParse(val, out boolVal)) _watermarkEnabled = boolVal; break;
                        case "WatermarkText": _watermarkText = val; break;
                        case "AutoStopMinutes": if (int.TryParse(val, out intVal)) _autoStopMinutes = intVal; break;
                        case "MinimizeToTray": if (bool.TryParse(val, out boolVal)) _minimizeToTray = boolVal; break;
                        case "MicVolume": if (int.TryParse(val, out intVal)) _micVolumePct = Math.Max(0, Math.Min(100, intVal)); break;
                        case "DesktopVolume": if (int.TryParse(val, out intVal)) _desktopVolumePct = Math.Max(0, Math.Min(100, intVal)); break;
                        case "KeyRec": Keys kr; if (Enum.TryParse(val, out kr)) _keyRecStop = kr; break;
                        case "KeyPause": Keys kp; if (Enum.TryParse(val, out kp)) _keyPause = kp; break;
                        case "KeySnap": Keys ks; if (Enum.TryParse(val, out ks)) _keySnap = ks; break;
                        case "KeyDraw": Keys kd; if (Enum.TryParse(val, out kd)) _keyDraw = kd; break;
                        case "KeyZoom": Keys kz; if (Enum.TryParse(val, out kz)) _keyZoom = kz; break;
                        case "KeyKeyCast": Keys kc; if (Enum.TryParse(val, out kc)) _keyKeyCast = kc; break;
                        case "KeyCastEnabled": if (bool.TryParse(val, out boolVal)) _keyCastEnabled = boolVal; break;
                        case "KeyCastOnScreen": if (bool.TryParse(val, out boolVal)) _keyCastOnScreen = boolVal; break;
                        case "ZoomLevel": float fv; if (float.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fv)) _zoomLevelSetting = fv; break;
                    }
                }
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        private void SaveSettings()
        {
            try
            {
                bool mic = _audioEngine != null ? _audioEngine.MicEnabled : _savedMicEnabled;
                bool desk = _audioEngine != null ? _audioEngine.DesktopEnabled : _savedDesktopEnabled;
                string[] lines = {
                    "DarkMode=" + _darkMode,
                    "Fps=" + _targetFps,
                    "Quality=" + _videoQuality,
                    "GpuCapture=" + _gpuCapture,
                    "MicDevice=" + _micDeviceName,
                    "ShowCursor=" + _showCursor,
                    "CursorHighlight=" + _cursorHighlight,
                    "CursorClicks=" + _cursorClickEffects,
                    "HideSelf=" + _hideSelfFromCapture,
                    "PreviewEnabled=" + _previewEnabled,
                    "WebcamCorner=" + _webcamCorner,
                    "ImageFormat=" + _imageFormat,
                    "MicEnabled=" + mic,
                    "DesktopEnabled=" + desk,
                    "OutputFolder=" + _outputFolder,
                    "Countdown=" + _countdownEnabled,
                    "FloatingHud=" + _floatingHudEnabled,
                    "Watermark=" + _watermarkEnabled,
                    "WatermarkText=" + _watermarkText,
                    "AutoStopMinutes=" + _autoStopMinutes,
                    "MinimizeToTray=" + _minimizeToTray,
                    "MicVolume=" + _micVolumePct,
                    "DesktopVolume=" + _desktopVolumePct,
                    "KeyRec=" + _keyRecStop,
                    "KeyPause=" + _keyPause,
                    "KeySnap=" + _keySnap,
                    "KeyDraw=" + _keyDraw,
                    "KeyZoom=" + _keyZoom,
                    "KeyKeyCast=" + _keyKeyCast,
                    "KeyCastEnabled=" + _keyCastEnabled,
                    "KeyCastOnScreen=" + _keyCastOnScreen,
                    "ZoomLevel=" + _zoomLevelSetting.ToString(System.Globalization.CultureInfo.InvariantCulture)
                };
                File.WriteAllLines(_settingsPath, lines);
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        // =====================================================================
        // SYSTEM TRAY (NOTIFY ICON)
        // =====================================================================
        private void InitializeSystemTray()
        {
            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("BandiRec Studio'yu Aç", null, (s, e) => RestoreFromTray());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Kayıt Başlat / Durdur (F12)", null, (s, e) => ToggleRecording());
            trayMenu.Items.Add("Ekran Görüntüsü Çek (F11)", null, (s, e) => TakeScreenshot());
            trayMenu.Items.Add("Ekrana Çizim Modu (F9)", null, (s, e) => ToggleScreenDraw());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Tamamen Çıkış", null, (s, e) => { _forceExit = true; this.Close(); });

            _trayIcon = new NotifyIcon
            {
                Text = "BandiRec Studio PRO v1.1",
                Icon = this.Icon ?? SystemIcons.Application,
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
        }

        private void RestoreFromTray()
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        private void ApplyCaptureVisibility()
        {
            try
            {
                NativeMethods.SetWindowDisplayAffinity(
                    this.Handle,
                    _hideSelfFromCapture ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE
                );
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(this.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        private void ToggleMicrophone()
        {
            _audioEngine.MicEnabled = !_audioEngine.MicEnabled;
            UpdateAudioToggleVisuals();
        }

        private void ToggleDesktopAudio()
        {
            _audioEngine.DesktopEnabled = !_audioEngine.DesktopEnabled;
            UpdateAudioToggleVisuals();
        }

        // =====================================================================
        // ULTRA-SMOOTH 30+ FPS STRETCHBLT LIVE PREVIEW ENGINE
        // =====================================================================
        private void StartBackgroundPreviewLoop()
        {
            _previewThread = new Thread(() =>
            {
                const int pw = 768;
                const int ph = 432;
                _previewBufferA = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
                _previewBufferB = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);

                Stopwatch sw = Stopwatch.StartNew();
                long nextFrameMs = 0;

                while (_isRunning)
                {
                    try
                    {
                        if (!_previewEnabled || this.IsDisposed || !this.IsHandleCreated || !this.Visible || _pageRecord == null || !_pageRecord.Visible || this.WindowState == FormWindowState.Minimized)
                        {
                            Thread.Sleep(150);
                            nextFrameMs = sw.ElapsedMilliseconds;
                            continue;
                        }

                        int intervalMs = _isRecording ? 40 : 30;
                        long now = sw.ElapsedMilliseconds;
                        if (now < nextFrameMs)
                        {
                            int sleep = (int)(nextFrameMs - now);
                            if (sleep > 1) Thread.Sleep(sleep - 1);
                            continue;
                        }
                        nextFrameMs = now + intervalMs;

                        Rectangle bounds = GetActiveCaptureBounds();
                        if (bounds.Width <= 0 || bounds.Height <= 0) { Thread.Sleep(100); continue; }

                        int cropX = bounds.X;
                        int cropY = bounds.Y;
                        int cropW = bounds.Width;
                        int cropH = bounds.Height;

                        if (_zoomActive || _currentZoom > 1.01f)
                        {
                            float z = _currentZoom > 1.01f ? _currentZoom : _zoomLevelSetting;
                            cropW = Math.Max(200, (int)(bounds.Width / z));
                            cropH = Math.Max(150, (int)(bounds.Height / z));
                            Point cur = Cursor.Position;
                            cropX = cur.X - cropW / 2;
                            cropY = cur.Y - cropH / 2;
                            if (cropX < bounds.X) cropX = bounds.X;
                            if (cropY < bounds.Y) cropY = bounds.Y;
                            if (cropX + cropW > bounds.Right) cropX = bounds.Right - cropW;
                            if (cropY + cropH > bounds.Bottom) cropY = bounds.Bottom - cropH;
                        }

                        Bitmap backBuf = _useBufferA ? _previewBufferA : _previewBufferB;

                        // GPU'dan al (ara bitmap monitör boyutunda: bölge sürüklenirken yeniden ayrılmaz)
                        bool previewGpu = false;
                        DxgiDesktopCapture pdx = GetDxgiFor(bounds);
                        if (pdx != null)
                        {
                            Size outSize = pdx.OutputBounds.Size;
                            if (_previewGpuScratch == null || _previewGpuScratch.Size != outSize)
                            {
                                if (_previewGpuScratch != null) _previewGpuScratch.Dispose();
                                _previewGpuScratch = new Bitmap(outSize.Width, outSize.Height, PixelFormat.Format32bppRgb);
                            }
                            previewGpu = pdx.Capture(_previewGpuScratch, bounds);
                        }

                        using (Graphics g = Graphics.FromImage(backBuf))
                        {
                            if (previewGpu)
                            {
                                g.CompositingMode = CompositingMode.SourceCopy;
                                g.InterpolationMode = InterpolationMode.Low;
                                g.DrawImage(_previewGpuScratch, new Rectangle(0, 0, pw, ph),
                                    new Rectangle(cropX - bounds.X, cropY - bounds.Y, cropW, cropH), GraphicsUnit.Pixel);
                                g.CompositingMode = CompositingMode.SourceOver;
                                g.InterpolationMode = InterpolationMode.Default;
                            }
                            else
                            {
                            IntPtr destHdc = g.GetHdc();
                            IntPtr srcHdc = NativeMethods.GetDC(IntPtr.Zero);
                            try
                            {
                                NativeMethods.SetStretchBltMode(destHdc, NativeMethods.COLORONCOLOR);
                                NativeMethods.StretchBlt(destHdc, 0, 0, pw, ph, srcHdc, cropX, cropY, cropW, cropH, NativeMethods.SRCCOPY);
                            }
                            finally
                            {
                                NativeMethods.ReleaseDC(IntPtr.Zero, srcHdc);
                                g.ReleaseHdc(destHdc);
                            }
                            }

                            if (_showCursor)
                            {
                                NativeMethods.CURSORINFO pci = new NativeMethods.CURSORINFO();
                                pci.cbSize = Marshal.SizeOf(typeof(NativeMethods.CURSORINFO));
                                if (NativeMethods.GetCursorInfo(out pci) && pci.flags == NativeMethods.CURSOR_SHOWING)
                                {
                                    float scaleX = (float)pw / cropW;
                                    float scaleY = (float)ph / cropH;
                                    int cx = (int)((pci.ptScreenPos.x - cropX) * scaleX);
                                    int cy = (int)((pci.ptScreenPos.y - cropY) * scaleY);
                                    if (cx >= 0 && cy >= 0 && cx < pw && cy < ph)
                                    {
                                        IntPtr hdc = g.GetHdc();
                                        NativeMethods.DrawIconEx(hdc, cx, cy, pci.hCursor, 16, 16, 0, IntPtr.Zero, NativeMethods.DI_NORMAL);
                                        g.ReleaseHdc(hdc);
                                    }
                                }
                            }
                        }

                        _useBufferA = !_useBufferA;
                        Bitmap readyFrame = backBuf;

                        if (!this.IsDisposed && _previewBox != null && _previewEnabled)
                        {
                            try
                            {
                                this.BeginInvoke((MethodInvoker)delegate
                                {
                                    if (!this.IsDisposed && _previewBox != null && _previewEnabled)
                                    {
                                        _previewBox.Image = readyFrame;
                                        _previewBox.Invalidate();
                                    }
                                });
                            }
                            catch (Exception logEx) { AppLog.Error(logEx); }
                        }
                    }
                    catch { Thread.Sleep(60); }
                }
            });
            _previewThread.IsBackground = true;
            _previewThread.Start();
        }

        // =====================================================================
        // CAPTURE & COMPOSITING (With Watermark, Hotspot Cursor, Webcam PiP)
        // =====================================================================
        private Rectangle GetActiveCaptureBounds()
        {
            if (_captureMode == 1 && _regionForm != null && !_regionForm.IsDisposed)
                return _regionForm.GetCaptureRegion();

            if (_captureMode == 2 && _targetWindowHandle != IntPtr.Zero)
            {
                Rectangle wb = NativeMethods.GetAccurateWindowBounds(_targetWindowHandle);
                if (!wb.IsEmpty) return wb;
            }

            Screen[] screens = Screen.AllScreens;
            int idx = Math.Max(0, Math.Min(_selectedMonitorIndex, screens.Length - 1));
            Rectangle screen = screens[idx].Bounds;
            if (screen.Width % 2 != 0) screen.Width--;
            if (screen.Height % 2 != 0) screen.Height--;
            return screen;
        }

        // Ultra-fast reusable frame capture (with Dynamic Zoom, Cursor, Key Cast, Watermark & PiP)
        // =====================================================================
        // GPU (DXGI) YAKALAMA: kayıt, önizleme ve ekran görüntüsü tek örneği paylaşır
        // =====================================================================
        private DxgiDesktopCapture GetDxgiFor(Rectangle bounds)
        {
            if (!_gpuCapture) { ReleaseDxgi(); return null; }
            lock (_dxgiLock)
            {
                if (_dxgi != null && _dxgi.OutputBounds.Contains(bounds)) return _dxgi;
                // Başarısız denemeden sonra 3 sn bekle (ör. alan iki monitöre taşarken her kare denemesin)
                if (DateTime.UtcNow < _dxgiRetryAt) return null;

                if (_dxgi != null) { _dxgi.Dispose(); _dxgi = null; }
                _dxgi = DxgiDesktopCapture.TryCreate(bounds);
                if (_dxgi == null)
                {
                    _dxgiRetryAt = DateTime.UtcNow.AddSeconds(3);
                    AppLog.Info("Yakalama: GDI (DXGI bu alan için kullanılamıyor: " + bounds + ")");
                }
                else
                {
                    AppLog.Info("Yakalama: DXGI GPU aktif -> " + _dxgi.DeviceName + " " + _dxgi.OutputBounds);
                }
                return _dxgi;
            }
        }

        private void ReleaseDxgi()
        {
            lock (_dxgiLock)
            {
                if (_dxgi != null) { _dxgi.Dispose(); _dxgi = null; }
                _dxgiRetryAt = DateTime.MinValue;
            }
        }

        // zoomScratch: zoom açıkken GPU karesinin tam boyutlu ara kopyası (bounds boyutunda). null ise gerekirse geçici oluşturulur.
        private void CaptureIntoBitmap(Bitmap targetBmp, Rectangle bounds, Bitmap zoomScratch = null)
        {
            // Dynamic Zoom Calculation (Smooth pan & zoom towards cursor)
            _targetZoom = _zoomActive ? ScreenZoomEngine.CurrentLevel : 1.0f;
            if (Math.Abs(_targetZoom - _currentZoom) > 0.003f)
            {
                _currentZoom += (_targetZoom - _currentZoom) * 0.07f;
            }
            else
            {
                _currentZoom = _targetZoom;
            }

            Point curPos = Cursor.Position;
            int cropX = bounds.X;
            int cropY = bounds.Y;
            int cropW = bounds.Width;
            int cropH = bounds.Height;

            if (_currentZoom > 1.01f)
            {
                cropW = Math.Max(200, (int)(bounds.Width / _currentZoom));
                cropH = Math.Max(150, (int)(bounds.Height / _currentZoom));
                if (cropW % 2 != 0) cropW--;
                if (cropH % 2 != 0) cropH--;

                float relX = curPos.X - bounds.X;
                float relY = curPos.Y - bounds.Y;
                if (relX < 0) relX = 0;
                if (relY < 0) relY = 0;
                if (relX > bounds.Width) relX = bounds.Width;
                if (relY > bounds.Height) relY = bounds.Height;

                float ratio = 1f - (1f / _currentZoom);
                cropX = bounds.X + (int)Math.Round(relX * ratio);
                cropY = bounds.Y + (int)Math.Round(relY * ratio);

                if (cropX < bounds.X) cropX = bounds.X;
                if (cropY < bounds.Y) cropY = bounds.Y;
                if (cropX + cropW > bounds.Right) cropX = bounds.Right - cropW;
                if (cropY + cropH > bounds.Bottom) cropY = bounds.Bottom - cropH;
            }

            // 1) Önce GPU'dan dene (Graphics/HDC açılmadan önce: LockBits ile çakışmasın)
            bool zoomed = _currentZoom > 1.01f;
            bool gotGpu = false;
            bool ownsScratch = false;
            DxgiDesktopCapture dxgi = GetDxgiFor(bounds);
            if (dxgi != null)
            {
                if (!zoomed)
                {
                    gotGpu = dxgi.Capture(targetBmp, bounds);
                }
                else
                {
                    if (zoomScratch == null || zoomScratch.Width < bounds.Width || zoomScratch.Height < bounds.Height)
                    {
                        zoomScratch = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
                        ownsScratch = true;
                    }
                    gotGpu = dxgi.Capture(zoomScratch, bounds);
                }
            }

            try
            {
            using (Graphics g = Graphics.FromImage(targetBmp))
            {
                if (gotGpu && zoomed)
                {
                    // GPU karesinden kırpılan bölgeyi tam boyuta büyüt.
                    // GDI+ DrawImage (bilinear) 1080p'de ~140 ms/kare; bellekten belleğe StretchBlt ~6 ms.
                    using (Graphics sg = Graphics.FromImage(zoomScratch))
                    {
                        IntPtr dHdc = g.GetHdc();
                        IntPtr sHdc = sg.GetHdc();
                        try
                        {
                            NativeMethods.SetStretchBltMode(dHdc, NativeMethods.COLORONCOLOR);
                            NativeMethods.StretchBlt(dHdc, 0, 0, bounds.Width, bounds.Height,
                                sHdc, cropX - bounds.X, cropY - bounds.Y, cropW, cropH, NativeMethods.SRCCOPY);
                        }
                        finally
                        {
                            sg.ReleaseHdc(sHdc);
                            g.ReleaseHdc(dHdc);
                        }
                    }
                }
                else if (!gotGpu)
                {
                // 2) Geri düşüş: klasik GDI yakalama
                IntPtr destHdc = g.GetHdc();
                IntPtr srcHdc = NativeMethods.GetDC(IntPtr.Zero);
                try
                {
                    if (!zoomed)
                    {
                        NativeMethods.BitBlt(destHdc, 0, 0, bounds.Width, bounds.Height, srcHdc, bounds.X, bounds.Y, NativeMethods.SRCCOPY);
                    }
                    else
                    {
                        NativeMethods.SetStretchBltMode(destHdc, NativeMethods.COLORONCOLOR);
                        NativeMethods.StretchBlt(destHdc, 0, 0, bounds.Width, bounds.Height, srcHdc, cropX, cropY, cropW, cropH, NativeMethods.SRCCOPY);
                    }
                }
                finally
                {
                    NativeMethods.ReleaseDC(IntPtr.Zero, srcHdc);
                    g.ReleaseHdc(destHdc);
                }
                }

                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scaleX = (float)bounds.Width / cropW;
                float scaleY = (float)bounds.Height / cropH;

                bool leftDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0;
                bool rightDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RBUTTON) & 0x8000) != 0;

                if (_cursorHighlight || _cursorClickEffects)
                {
                    lock (_rippleLock)
                    {
                        if (_cursorClickEffects)
                        {
                            if (leftDown && !_prevLeftDown)
                                _ripples.Add(new ClickRipple { ScreenPos = curPos, IsRightClick = false, Time = DateTime.UtcNow });
                            if (rightDown && !_prevRightDown)
                                _ripples.Add(new ClickRipple { ScreenPos = curPos, IsRightClick = true, Time = DateTime.UtcNow });
                        }
                        _prevLeftDown = leftDown;
                        _prevRightDown = rightDown;

                        int relX = _currentZoom > 1.01f ? (int)((curPos.X - cropX) * scaleX) : curPos.X - bounds.X;
                        int relY = _currentZoom > 1.01f ? (int)((curPos.Y - cropY) * scaleY) : curPos.Y - bounds.Y;

                        if (_cursorHighlight && relX >= -40 && relY >= -40 && relX <= bounds.Width + 40 && relY <= bounds.Height + 40)
                        {
                            using (GraphicsPath gp = new GraphicsPath())
                            {
                                gp.AddEllipse(relX - 22, relY - 22, 44, 44);
                                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                                {
                                    pgb.CenterColor = Color.FromArgb(100, 255, 220, 60);
                                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, 255, 220, 60) };
                                    g.FillEllipse(pgb, relX - 22, relY - 22, 44, 44);
                                }
                            }
                            using (Pen ringPen = new Pen(Color.FromArgb(145, 255, 225, 90), 1.6f))
                                g.DrawEllipse(ringPen, relX - 14, relY - 14, 28, 28);
                        }

                        for (int i = _ripples.Count - 1; i >= 0; i--)
                        {
                            double ageMs = (DateTime.UtcNow - _ripples[i].Time).TotalMilliseconds;
                            if (ageMs > 360) { _ripples.RemoveAt(i); continue; }
                            float progress = (float)(ageMs / 360.0);
                            float radius = 8f + progress * 24f;
                            int alpha = (int)((1f - progress) * 200);
                            Color baseCol = _ripples[i].IsRightClick
                                ? Color.FromArgb(alpha, 59, 130, 246)
                                : Color.FromArgb(alpha, 239, 68, 68);

                            int rx = _currentZoom > 1.01f ? (int)((_ripples[i].ScreenPos.X - cropX) * scaleX) : _ripples[i].ScreenPos.X - bounds.X;
                            int ry = _currentZoom > 1.01f ? (int)((_ripples[i].ScreenPos.Y - cropY) * scaleY) : _ripples[i].ScreenPos.Y - bounds.Y;
                            using (Pen ripplePen = new Pen(baseCol, 2.2f))
                                g.DrawEllipse(ripplePen, rx - radius, ry - radius, radius * 2, radius * 2);
                        }
                    }
                }

                if (_showCursor)
                {
                    NativeMethods.CURSORINFO pci = new NativeMethods.CURSORINFO();
                    pci.cbSize = Marshal.SizeOf(typeof(NativeMethods.CURSORINFO));
                    if (NativeMethods.GetCursorInfo(out pci) && pci.flags == NativeMethods.CURSOR_SHOWING)
                    {
                        int hotX = 0, hotY = 0;
                        NativeMethods.ICONINFO iconInfo;
                        if (NativeMethods.GetIconInfo(pci.hCursor, out iconInfo))
                        {
                            hotX = iconInfo.xHotspot;
                            hotY = iconInfo.yHotspot;
                            if (iconInfo.hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(iconInfo.hbmColor);
                            if (iconInfo.hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(iconInfo.hbmMask);
                        }

                        int curDrawX = _currentZoom > 1.01f ? (int)((pci.ptScreenPos.x - cropX) * scaleX) - hotX : pci.ptScreenPos.x - bounds.X - hotX;
                        int curDrawY = _currentZoom > 1.01f ? (int)((pci.ptScreenPos.y - cropY) * scaleY) - hotY : pci.ptScreenPos.y - bounds.Y - hotY;

                        IntPtr hdc = g.GetHdc();
                        NativeMethods.DrawIconEx(hdc, curDrawX, curDrawY, pci.hCursor, 0, 0, 0, IntPtr.Zero, NativeMethods.DI_NORMAL);
                        g.ReleaseHdc(hdc);
                    }
                }

                // Dynamic Zoom Indicator Badge (Top Right)
                if (_currentZoom > 1.05f)
                {
                    using (Font zf = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                    {
                        string zText = string.Format("🔍 {0:0.0}x ZOOM", _currentZoom);
                        SizeF zsz = g.MeasureString(zText, zf);
                        Rectangle zr = new Rectangle(bounds.Width - (int)zsz.Width - 28, 16, (int)zsz.Width + 16, (int)zsz.Height + 8);
                        using (GraphicsPath zp = ProTheme.CreateRoundedRect(zr, 6))
                        using (SolidBrush zbg = new SolidBrush(Color.FromArgb(190, 20, 24, 34)))
                        using (Pen zBorder = new Pen(ProTheme.AccentAmber, 1.4f))
                        using (SolidBrush zfg = new SolidBrush(ProTheme.AccentAmber))
                        {
                            g.FillPath(zbg, zp);
                            g.DrawPath(zBorder, zp);
                            g.DrawString(zText, zf, zfg, zr.X + 8, zr.Y + 4);
                        }
                    }
                }

                // Live Key Cast Badge (Bottom Center)
                if (_keyCastEnabled && !string.IsNullOrEmpty(KeyCastEngine.CurrentDisplayText))
                {
                    double ageMs = (DateTime.UtcNow - KeyCastEngine.LastPressTime).TotalMilliseconds;
                    if (ageMs < 2000)
                    {
                        float alpha = ageMs < 1400 ? 1.0f : (float)(1.0 - (ageMs - 1400) / 600.0);
                        DrawKeyCastBadge(g, bounds, KeyCastEngine.CurrentDisplayText, KeyCastEngine.IsCombo, alpha);
                    }
                }

                if (_watermarkEnabled && !string.IsNullOrWhiteSpace(_watermarkText))
                {
                    using (Font wf = new Font("Segoe UI", 12f, FontStyle.Bold))
                    {
                        SizeF sz = g.MeasureString(_watermarkText, wf);
                        Rectangle wmRect = new Rectangle(18, bounds.Height - (int)sz.Height - 28, (int)sz.Width + 24, (int)sz.Height + 10);
                        using (GraphicsPath wp = ProTheme.CreateRoundedRect(wmRect, 8))
                        using (SolidBrush bg = new SolidBrush(Color.FromArgb(145, 14, 16, 22)))
                        using (SolidBrush fg = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                        {
                            g.FillPath(bg, wp);
                            g.DrawString(_watermarkText, wf, fg, wmRect.X + 12, wmRect.Y + 5);
                        }
                    }
                }

                if (_webcamOverlay)
                {
                    Bitmap camBmp = null;
                    lock (_webcamLock)
                    {
                        if (_latestWebcamFrame != null) camBmp = (Bitmap)_latestWebcamFrame.Clone();
                    }

                    int pipW = Math.Max(140, bounds.Width / 5);
                    int pipH = (pipW * 3) / 4;
                    int margin = 18;
                    int px = bounds.Width - pipW - margin;
                    int py = bounds.Height - pipH - margin;

                    if (_webcamCorner == 1) { px = margin; py = bounds.Height - pipH - margin; }
                    else if (_webcamCorner == 2) { px = bounds.Width - pipW - margin; py = margin; }
                    else if (_webcamCorner == 3) { px = margin; py = margin; }

                    Rectangle pipRect = new Rectangle(px, py, pipW, pipH);
                    using (SolidBrush bgCam = new SolidBrush(Color.FromArgb(225, 18, 20, 28)))
                        g.FillRectangle(bgCam, pipRect);

                    if (camBmp != null) { g.DrawImage(camBmp, pipRect); camBmp.Dispose(); }
                    using (Pen camBorder = new Pen(ProTheme.AccentGreen, 2.5f))
                        g.DrawRectangle(camBorder, pipRect);
                }
            }
            }
            finally
            {
                if (ownsScratch && zoomScratch != null) zoomScratch.Dispose();
            }
        }

        private void DrawKeyCastBadge(Graphics g, Rectangle bounds, string text, bool isCombo, float alpha)
        {
            if (alpha <= 0.02f || string.IsNullOrEmpty(text)) return;
            using (Font f = new Font("Segoe UI", bounds.Height > 900 ? 14f : 12f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(text, f);
                int pillW = Math.Max(70, (int)sz.Width + 34);
                int pillH = (int)sz.Height + 14;
                int px = (bounds.Width - pillW) / 2;
                int py = bounds.Height - pillH - 45;

                Rectangle r = new Rectangle(px, py, pillW, pillH);
                using (GraphicsPath path = ProTheme.CreateRoundedRect(r, 9))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb((int)(alpha * 225), 18, 20, 28)))
                using (Pen border = new Pen(isCombo ? Color.FromArgb((int)(alpha * 230), 59, 130, 246) : Color.FromArgb((int)(alpha * 210), 245, 158, 11), 1.8f))
                using (SolidBrush fg = new SolidBrush(Color.FromArgb((int)(alpha * 255), 255, 255, 255)))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                    g.DrawString(text, f, fg, new RectangleF(px, py, pillW, pillH), sf);
                }
            }
        }

        private void ToggleZoom()
        {
            _zoomActive = !_zoomActive;
            _targetZoom = _zoomActive ? _zoomLevelSetting : 1.0f;

            if (_zoomActive)
                ScreenZoomEngine.ZoomIn(_zoomLevelSetting);
            else
                ScreenZoomEngine.ZoomOut();

            if (_hudForm != null && !_hudForm.IsDisposed)
            {
                _hudForm.UpdateZoomState(_zoomActive);
            }
        }

        private void ToggleKeyCast()
        {
            _keyCastEnabled = !_keyCastEnabled;
            KeyCastEngine.Enabled = _keyCastEnabled;
            if (_keyCastEnabled)
            {
                if (_isRecording)
                {
                    KeyCastEngine.Start();
                    if (_keyCastOnScreen)
                    {
                        if (_keyCastOverlay == null || _keyCastOverlay.IsDisposed)
                            _keyCastOverlay = new KeyCastOverlayForm();
                        _keyCastOverlay.ShowOverlay();
                    }
                }
            }
            else
            {
                if (_keyCastOverlay != null && !_keyCastOverlay.IsDisposed)
                    _keyCastOverlay.HideOverlay();
                KeyCastEngine.Stop();
            }
            SaveSettings();
        }

        private Bitmap CaptureCompositedFrame(Rectangle bounds)
        {
            Bitmap bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
            CaptureIntoBitmap(bmp, bounds);
            return bmp;
        }

        // =====================================================================
        // RECORDING CONTROLS (WITH 3-2-1 COUNTDOWN & FLOATING HUD)
        // =====================================================================
        private void ToggleRecording()
        {
            if (_countingDown || _isSaving) return; // geri sayım / kaydetme sürerken tekrar basma
            if (!_isRecording)
            {
                if (_countdownEnabled)
                {
                    _countingDown = true;
                    if (_btnRec != null) _btnRec.Enabled = false;
                    SetStatus("Geri sayım...", ProTheme.AccentAmber);
                    CountdownOverlayForm cd = new CountdownOverlayForm();
                    cd.Completed += () =>
                    {
                        _countingDown = false;
                        StartRecordingNow();
                    };
                    cd.Show();
                }
                else
                {
                    StartRecordingNow();
                }
            }
            else
            {
                StopRecording();
            }
        }

        private void StartRecordingNow()
        {
            Rectangle captureRect = GetActiveCaptureBounds();
            string fileName = string.Format("BandiRec_{0:yyyy-MM-dd_HH-mm-ss}.mp4", DateTime.Now);
            string fullPath = Path.Combine(_outputFolder, fileName);

            _isRecording = true;
            _isPaused = false;
            _pausedAccumulated = TimeSpan.Zero;
            _recordStartTime = DateTime.UtcNow;

            if (_regionForm != null && _isRegionMode)
            {
                _regionForm.IsRecordingState = true;
                _regionForm.Invalidate();
            }

            if (_floatingHudEnabled)
            {
                if (_hudForm == null || _hudForm.IsDisposed)
                {
                    _hudForm = new FloatingHudForm();
                    _hudForm.StopRequested += () => StopRecording();
                    _hudForm.PauseRequested += () => TogglePause();
                    _hudForm.SnapRequested += () => TakeScreenshot();
                    _hudForm.MicToggleRequested += () => { ToggleMicrophone(); SaveSettings(); };
                    _hudForm.DrawToggleRequested += () => ToggleScreenDraw();
                    _hudForm.ZoomToggleRequested += () => ToggleZoom();
                }
                _hudForm.ShowHud();
            }

            if (_keyCastEnabled)
            {
                KeyCastEngine.Start();
                if (_keyCastOnScreen)
                {
                    if (_keyCastOverlay == null || _keyCastOverlay.IsDisposed)
                        _keyCastOverlay = new KeyCastOverlayForm();
                    _keyCastOverlay.ShowOverlay();
                }
            }

            _lastRecordPath = fullPath;
            _flashUntil = DateTime.MinValue;
            OnRecordingStateChanged();

            int fps = _targetFps;
            long quality = _videoQuality;
            _lastRecordError = null;
            AppLog.Info(string.Format("Kayıt başladı: {0} | {1}x{2} @ {3}fps | kalite {4} | ~{5:0.0} Mbps",
                fullPath, captureRect.Width, captureRect.Height, fps, quality,
                Mp4HardwareWriter.ComputeBitrate(captureRect.Width & ~1, captureRect.Height & ~1, fps, quality) / 1000000.0));

            _recordThread = new Thread(() =>
            {
                try
                {
                    // HARDWARE-ACCELERATED H.264 + AAC .MP4 RECORDING (RTX/AMD/Intel GPU via Media Foundation)
                    using (Mp4HardwareWriter writer = new Mp4HardwareWriter(fullPath, captureRect.Width, captureRect.Height, fps, quality, true))
                    using (Bitmap reusableFrame = new Bitmap(captureRect.Width, captureRect.Height, PixelFormat.Format32bppRgb))
                    using (Bitmap zoomScratch = new Bitmap(captureRect.Width, captureRect.Height, PixelFormat.Format32bppRgb))
                    {
                        _audioEngine.OnAudioChunkReady = (pcm, ts, dur) => writer.WriteAudioSample(pcm, ts, dur);
                        _audioEngine.BeginRecordingBuffer();

                        double frameIntervalMs = 1000.0 / fps;
                        long frameDur100ns = 10000000L / fps;
                        Stopwatch sw = Stopwatch.StartNew();
                        double pausedTotalMs = 0;
                        double nextFrameMs = 0;

                        while (_isRecording)
                        {
                            if (_isPaused)
                            {
                                double pauseBegin = sw.Elapsed.TotalMilliseconds;
                                while (_isPaused && _isRecording) Thread.Sleep(20);
                                pausedTotalMs += (sw.Elapsed.TotalMilliseconds - pauseBegin);
                                nextFrameMs = sw.Elapsed.TotalMilliseconds - pausedTotalMs;
                                continue;
                            }

                            double activeMs = sw.Elapsed.TotalMilliseconds - pausedTotalMs;
                            if (activeMs < nextFrameMs)
                            {
                                int waitMs = (int)(nextFrameMs - activeMs);
                                if (waitMs > 1) Thread.Sleep(waitMs - 1);
                                continue;
                            }

                            long sampleTime100ns = (long)(activeMs * 10000.0);
                            nextFrameMs += frameIntervalMs;
                            if (activeMs - nextFrameMs > frameIntervalMs * 2)
                                nextFrameMs = activeMs + frameIntervalMs;

                            CaptureIntoBitmap(reusableFrame, captureRect, zoomScratch);
                            writer.WriteVideoFrame(reusableFrame, sampleTime100ns, frameDur100ns);
                        }

                        _audioEngine.EndRecordingAndGetPcm();
                        _audioEngine.OnAudioChunkReady = null;
                        writer.Finish(); // Sonlandırma hatası artık sessizce yutulmuyor
                    }
                    AppLog.Info("Kayıt tamamlandı: " + fullPath);
                }
                catch (Exception ex)
                {
                    _audioEngine.OnAudioChunkReady = null;
                    _lastRecordError = ex.Message;
                    AppLog.Error("Kayıt hatası (" + fullPath + ")", ex);
                    try
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            if (this.IsDisposed) return;
                            StopRecording(); // Döngü öldüyse arayüzü "KAYITTA" durumunda bırakma
                            MessageBox.Show("MP4 Kayıt hatası:\n" + ex.Message + "\n\nAyrıntılar: " + AppLog.LogPath,
                                "BandiRec Studio", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        });
                    }
                    catch (Exception uiEx) { AppLog.Error(uiEx); }
                }
            });

            // Ön planda çalışan thread: uygulama kapanırken MP4 yarıda kesilip bozulmasın
            _recordThread.IsBackground = false;
            _recordThread.Priority = ThreadPriority.AboveNormal;
            _recordThread.Start();
        }

        private void StopRecording()
        {
            if (!_isRecording) return;
            _isRecording = false;
            _isPaused = false;

            if (_zoomActive)
            {
                _zoomActive = false;
                _targetZoom = 1.0f;
                _currentZoom = 1.0f;
                ScreenZoomEngine.ZoomOut();
                if (_hudForm != null && !_hudForm.IsDisposed)
                    _hudForm.UpdateZoomState(false);
            }

            if (_keyCastOverlay != null && !_keyCastOverlay.IsDisposed)
            {
                _keyCastOverlay.HideOverlay();
                _keyCastOverlay.Dispose();
                _keyCastOverlay = null;
            }
            KeyCastEngine.Stop();

            if (_hudForm != null && !_hudForm.IsDisposed)
                _hudForm.HideHudSmoothly();

            if (_regionForm != null && !_regionForm.IsDisposed && _regionForm.Visible)
            {
                _regionForm.IsRecordingState = false;
                _regionForm.Invalidate();
            }

            _isSaving = true;
            OnRecordingStateChanged();

            // Finalize MP4 on background thread so UI never freezes or flashes!
            Thread t = _recordThread;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                // Süre sınırı yok: uzun kayıtların sonlandırılması 5 sn'den uzun sürebilir.
                // "KAYDEDİLDİ" ancak dosya gerçekten kapandıktan sonra gösterilir.
                try { if (t != null && t.IsAlive) t.Join(); } catch (Exception ex) { AppLog.Error(ex); }
                try
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        if (this.IsDisposed) return;
                        _isSaving = false;
                        _isPaused = false;
                        bool failed = _lastRecordError != null;
                        if (failed) Flash("Kayıt başarısız  ·  ayrıntılar Ayarlar > Genel > Günlük", ProTheme.AccentRed, 12);
                        else Flash("Kaydedildi: " + Path.GetFileName(_lastRecordPath ?? ""), ProTheme.AccentGreen, 8);
                        OnRecordingStateChanged();
                        RefreshFileList();
                    });
                }
                catch (Exception ex) { AppLog.Error(ex); }
            });
        }

        private void TogglePause()
        {
            if (!_isRecording) return;

            if (!_isPaused)
            {
                _isPaused = true;
                _pauseStartTime = DateTime.UtcNow;
                _audioEngine.IsPaused = true;
            }
            else
            {
                _pausedAccumulated += (DateTime.UtcNow - _pauseStartTime);
                _isPaused = false;
                _audioEngine.IsPaused = false;
            }
            OnRecordingStateChanged();
        }

        private void ToggleScreenDraw()
        {
            if (_drawOverlay == null || _drawOverlay.IsDisposed)
                _drawOverlay = new ScreenDrawOverlayForm();

            if (_drawOverlay.Visible) _drawOverlay.Hide();
            else { _drawOverlay.Show(); _drawOverlay.Activate(); }
        }

        private void TakeScreenshot()
        {
            try
            {
                Rectangle bounds = GetActiveCaptureBounds();
                string ext = _imageFormat.ToLower();
                string fileName = string.Format("Screenshot_{0:yyyy-MM-dd_HH-mm-ss}.{1}", DateTime.Now, ext);
                string fullPath = Path.Combine(_outputFolder, fileName);

                using (Bitmap snap = CaptureCompositedFrame(bounds))
                {
                    ImageFormat fmt = ImageFormat.Png;
                    if (_imageFormat == "JPG") fmt = ImageFormat.Jpeg;
                    else if (_imageFormat == "BMP") fmt = ImageFormat.Bmp;
                    snap.Save(fullPath, fmt);
                }

                if (!_isRecording) Flash("Ekran görüntüsü kaydedildi: " + fileName, ProTheme.AccentAmber, 5);
                RefreshFileList();
            }
            catch (Exception ex)
            {
                AppLog.Error("Ekran görüntüsü", ex);
                MessageBox.Show("Ekran görüntüsü alınamadı: " + ex.Message, "BandiRec Studio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ToggleWebcam(bool enable)
        {
            if (enable)
            {
                if (_webcam == null)
                {
                    // Kare callback'i ile bellekten alınır; pano (kopyala-yapıştır) artık kullanılmıyor
                    _webcam = VfwWebcam.TryOpen(_webcamHostPanel.Handle);
                    if (_webcam == null)
                    {
                        _webcamOverlay = false; // çip / ayar anahtarı bir sonraki tikte kapanır
                        Flash("Webcam açılamadı  ·  kamera bağlı mı, başka uygulama kullanıyor mu?", ProTheme.AccentRed, 8);
                        return;
                    }
                    _webcam.FrameReady = bmp =>
                    {
                        lock (_webcamLock)
                        {
                            if (_latestWebcamFrame != null) _latestWebcamFrame.Dispose();
                            _latestWebcamFrame = bmp;
                        }
                    };
                }
                _webcamOverlay = true;
            }
            else
            {
                _webcamOverlay = false;
                if (_webcam != null) { _webcam.Dispose(); _webcam = null; }
                lock (_webcamLock)
                {
                    if (_latestWebcamFrame != null) { _latestWebcamFrame.Dispose(); _latestWebcamFrame = null; }
                }
            }
        }

        private void OnUiTimerTick(object sender, EventArgs e)
        {
            if (_micVu != null && _audioEngine != null)
                _micVu.Level = _audioEngine.MicLevel;

            if (_desktopVu != null && _audioEngine != null)
                _desktopVu.Level = _audioEngine.DesktopLevel;

            if (_isRecording)
            {
                TimeSpan elapsed = (_isPaused ? _pauseStartTime : DateTime.UtcNow) - _recordStartTime - _pausedAccumulated;
                string timeStr = string.Format("{0:D2}:{1:D2}:{2:D2}", (int)elapsed.TotalHours, elapsed.Minutes, elapsed.Seconds);
                if (_lblTimer != null) _lblTimer.Text = timeStr;

                if (_hudForm != null && !_hudForm.IsDisposed && _hudForm.Visible)
                    _hudForm.UpdateState(timeStr, _isPaused, _audioEngine.MicEnabled);

                // Auto-Stop Timer Check
                if (_autoStopMinutes > 0 && !_isPaused && elapsed.TotalMinutes >= _autoStopMinutes)
                {
                    StopRecording();
                    _trayIcon.ShowBalloonTip(2500, "BandiRec Studio", "Zamanlayıcı süresi doldu, video otomatik kaydedildi!", ToolTipIcon.Info);
                }
            }

            if (_webcamOverlay && _webcam != null)
            {
                try { _webcam.Grab(); } // kare FrameReady ile eşzamanlı gelir
                catch (Exception logEx) { AppLog.Error(logEx); }
            }

            UpdateLiveUi();
        }

        private void RegisterGlobalHotkeys()
        {
            NativeMethods.RegisterHotKey(this.Handle, HOTKEY_REC_STOP, 0, (uint)_keyRecStop);
            NativeMethods.RegisterHotKey(this.Handle, HOTKEY_PAUSE,    0, (uint)_keyPause);
            NativeMethods.RegisterHotKey(this.Handle, HOTKEY_IMAGE,    0, (uint)_keySnap);
            NativeMethods.RegisterHotKey(this.Handle, HOTKEY_DRAW,     0, (uint)_keyDraw);
            NativeMethods.RegisterHotKey(this.Handle, HOTKEY_ZOOM,     0, (uint)_keyZoom);
            NativeMethods.RegisterHotKey(this.Handle, HOTKEY_KEYCAST,  0, (uint)_keyKeyCast);
        }

        private void UnregisterGlobalHotkeys()
        {
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_REC_STOP);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_PAUSE);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_IMAGE);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_DRAW);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_ZOOM);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_KEYCAST);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (m.Result == (IntPtr)HTCLIENT) HandleNcHitTest(ref m); // kenarlar = boyutlandır, başlık = sürükle
                return;
            }

            if (m.Msg == NativeMethods.WM_SHOWME)
            {
                this.Show();
                if (this.WindowState == FormWindowState.Minimized)
                    this.WindowState = FormWindowState.Normal;
                this.Activate();
                this.BringToFront();
                return;
            }

            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_REC_STOP) ToggleRecording();
                else if (id == HOTKEY_PAUSE) TogglePause();
                else if (id == HOTKEY_IMAGE) TakeScreenshot();
                else if (id == HOTKEY_DRAW) ToggleScreenDraw();
                else if (id == HOTKEY_ZOOM) ToggleZoom();
                else if (id == HOTKEY_KEYCAST) ToggleKeyCast();
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceExit && _minimizeToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                return;
            }

            SaveSettings();
            _isRunning = false;
            if (_isRecording) StopRecording();
            // MP4 tamamen sonlanmadan ses motorunu kapatma / çıkma (yoksa dosya bozulur)
            Thread rt = _recordThread;
            if (rt != null && rt.IsAlive)
            {
                this.Cursor = Cursors.WaitCursor;
                if (!rt.Join(60000))
                    AppLog.Info("Kapanışta kayıt thread'i 60 sn içinde bitmedi.");
            }
            ToggleWebcam(false);
            ReleaseDxgi();
            if (_audioEngine != null) _audioEngine.Dispose();
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }

            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_REC_STOP);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_PAUSE);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_IMAGE);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_DRAW);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_ZOOM);
            NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_KEYCAST);

            KeyCastEngine.Stop();
            if (_keyCastOverlay != null && !_keyCastOverlay.IsDisposed) _keyCastOverlay.Close();
            ScreenZoomEngine.Shutdown();

            if (_regionForm != null && !_regionForm.IsDisposed) _regionForm.Close();
            if (_hudForm != null && !_hudForm.IsDisposed) _hudForm.Close();
            if (_drawOverlay != null && !_drawOverlay.IsDisposed) _drawOverlay.Close();
            base.OnFormClosing(e);
        }
    }

    public static class Program
    {
        private static Mutex _appMutex;

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            _appMutex = new Mutex(true, "BandiRec_Studio_PRO_SingleInstance_Mutex_2026", out createdNew);
            if (!createdNew)
            {
                // Another instance is already running! Broadcast message to bring it to front
                try
                {
                    NativeMethods.PostMessage((IntPtr)NativeMethods.HWND_BROADCAST, NativeMethods.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
                }
                catch (Exception logEx) { AppLog.Error(logEx); }
                return;
            }

            try
            {
                NativeMethods.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "bandirec_crash.txt"), ex.ToString());
                MessageBox.Show("Başlatma hatası:\n" + ex.Message, "BandiRec Studio", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (_appMutex != null)
                {
                    try { _appMutex.ReleaseMutex(); } catch (Exception logEx) { AppLog.Error(logEx); }
                    _appMutex.Dispose();
                }
            }
        }
    }
}
