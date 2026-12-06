using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace BandiRec
{
    // =========================================================================
    // ARAYÜZ KATMANI (v1.4 yeniden tasarım)
    // Sol gezinme çubuğu | Kayıt / Galeri / Ayarlar sayfaları | Durum çubuğu.
    // Tema değişince arayüz baştan kurulur (BuildUi); kayıt motoru etkilenmez.
    // =========================================================================
    public partial class MainForm
    {
        // ---- Kabuk ----
        private Panel _titleBar, _navRail, _statusBar, _contentArea;
        private Panel _pageRecord, _pageGallery, _pageSettings;
        private ProNavItem _navRecord, _navGallery, _navSettings;
        private ProIconButton _btnMaxRestore, _btnThemeToggle;
        private ToolTip _tips;
        private int _activePage;

        // ---- Kayıt sayfası ----
        private ProSegmented _segSource;
        private ProDropdown _ddSource;
        private readonly List<IntPtr> _windowChoices = new List<IntPtr>();
        private Label _lblResolutionBadge;
        private ProIconButton _btnPreviewToggle;
        private PictureBox _previewBox;
        private ProChip _chipWebcam, _chipCursor, _chipKeyCast, _chipCountdown, _chipHud, _chipZoom;

        // ---- Sağ panel ----
        private ProDropdown _ddMic;
        private ProIconButton _btnMicMute, _btnDeskMute;
        private StudioVuMeter _micVu, _desktopVu;
        private ProSlider _micSlider, _desktopSlider;
        private Label _lblMicVol, _lblDesktopVol;
        private ProDropdown _ddQualityQuick, _ddFpsQuick;
        private Label _lblEstimate;
        private Label _lblTimer;
        private ProButton _btnRec, _btnPause, _btnSnap, _btnDrawToggle;

        // ---- Durum çubuğu ----
        private string _sbStatusText = "Hazır";
        private Color _sbStatusColor = Color.Empty;
        private string _sbCaptureText = "";
        private string _sbDiskText = "";
        private Rectangle _sbFolderRect;
        private DateTime _flashUntil = DateTime.MinValue;
        private int _uiTick;
        private bool _isSaving;
        private string _lastRecordPath;

        // ---- Galeri ----
        private FlowLayoutPanel _galleryFlow;
        private Control _galleryEmpty;
        private Panel _galleryHeader;
        private ProSegmented _segGalleryFilter;
        private ProTextField _txtGallerySearch;
        private string _galleryCountText = "";

        // ---- Ayarlar ----
        private readonly List<ProListItem> _settingsNav = new List<ProListItem>();
        private readonly List<Control> _settingsSections = new List<Control>();
        private int _settingsIdx;
        private bool _syncing;
        private ProDropdown _ddFpsSettings, _ddQualitySettings, _ddMicSettings;
        private ProToggleSwitch _swMicSettings, _swDeskSettings;
        private ProTextField _txtFolder;

        // ---- Mikrofon cihazları ----
        private string _micDeviceName = "";
        private List<string> _micDevices = new List<string>();

        private static readonly int[] FpsVals = { 15, 24, 30, 60 };
        private static readonly string[] FpsNames = { "15 FPS  ·  küçük dosya", "24 FPS  ·  önerilen", "30 FPS  ·  akıcı", "60 FPS  ·  oyun" };
        private static readonly long[] QualityVals = { 70L, 85L, 95L };
        private static readonly string[] QualityNames = { "Standart", "Yüksek", "Ultra" };
        private static readonly float[] ZoomVals = { 1.0f, 1.25f, 1.5f, 2.0f, 2.5f };
        private static readonly string[] ZoomNames = { "1.0x  ·  fare tekerleği", "1.25x", "1.5x", "2.0x", "2.5x" };
        private static readonly int[] AutoStopVals = { 0, 1, 5, 10, 30, 60 };
        private static readonly string[] AutoStopNames = { "Kapalı", "1 dakika", "5 dakika", "10 dakika", "30 dakika", "60 dakika" };
        private static readonly Keys[] HotkeyChoices = { Keys.F1, Keys.F2, Keys.F3, Keys.F4, Keys.F5, Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F10, Keys.F11, Keys.F12, Keys.Insert, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown, Keys.Pause, Keys.Scroll };

        private const int WM_NCHITTEST = 0x84;
        private const int HTCLIENT = 1, HTCAPTION = 2, HTTRANSPARENT = -1;

        // =====================================================================
        // KURULUM
        // =====================================================================
        private void InitializeComponent()
        {
            Text = "BandiRec Studio";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception logEx) { AppLog.Error(logEx); }
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(Ui.D(1180), Ui.D(740));
            MinimumSize = new Size(Ui.D(980), Ui.D(640));
            StartPosition = FormStartPosition.CenterScreen;
            Font = Ui.Font(9f);
            DoubleBuffered = true;
            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();
            for (int i = Controls.Count - 1; i >= 0; i--)
            {
                Control c = Controls[i];
                if (c == _webcamHostPanel) continue;
                Controls.RemoveAt(i);
                c.Dispose();
            }
            if (_webcamHostPanel == null)
            {
                _webcamHostPanel = new Panel { Size = new Size(320, 240), Visible = false };
                Controls.Add(_webcamHostPanel);
            }
            if (_tips != null) _tips.Dispose();
            _tips = new ToolTip { InitialDelay = 400, ReshowDelay = 100 };

            BackColor = ProTheme.BgWindow;
            ForeColor = ProTheme.TextPrimary;
            ApplyFramePadding();

            _titleBar = BuildTitleBar();
            _statusBar = BuildStatusBar();
            _navRail = BuildNavRail();
            _contentArea = new Panel { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow };
            _pageRecord = BuildRecordPage();
            _pageGallery = BuildGalleryPage();
            _pageSettings = BuildSettingsPage();
            _contentArea.Controls.AddRange(new Control[] { _pageRecord, _pageGallery, _pageSettings });

            // Dock sırası: son eklenen önce yerleşir -> başlık ve durum çubuğu tam genişlik
            Controls.Add(_contentArea);
            Controls.Add(_navRail);
            Controls.Add(_statusBar);
            Controls.Add(_titleBar);

            ShowPage(_activePage);
            ResumeLayout(true);

            OnRecordingStateChanged();
            UpdateAudioToggleVisuals();
            UpdateResolutionDisplay();
            UpdateStatusBar();
            RefreshFileList();
        }

        private void ApplyLoadedUiStates()
        {
            UpdateResolutionDisplay();
            UpdateAudioToggleVisuals();
            if (_trayIcon != null && _trayIcon.ContextMenuStrip != null)
                _trayIcon.ContextMenuStrip.Renderer = new ProMenuRenderer();
        }

        private void ToggleTheme()
        {
            _darkMode = !_darkMode;
            ProTheme.SetTheme(_darkMode);
            SaveSettings();
            BuildUi();
            Invalidate(true);
        }

        // =====================================================================
        // ÇERÇEVESİZ PENCERE: sürükleme, boyutlandırma, büyütme
        // =====================================================================
        private sealed class CaptionPanel : Panel
        {
            public CaptionPanel() { DoubleBuffered = true; }
            protected override void WndProc(ref Message m)
            {
                // Boş alana tıklama form'a geçsin -> form HTCAPTION döner (sürükle, çift tık, Aero Snap)
                if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
                base.WndProc(ref m);
            }
        }

        private int FrameGrip { get { return WindowState == FormWindowState.Maximized ? 0 : Ui.D(4); } }

        private void ApplyFramePadding()
        {
            int p = FrameGrip;
            Padding = new Padding(p);
        }

        private bool HandleNcHitTest(ref Message m)
        {
            if (m.Msg != WM_NCHITTEST) return false;
            long lp = m.LParam.ToInt64();
            Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            int g = FrameGrip;
            if (g > 0)
            {
                bool l = p.X < g, r = p.X >= Width - g, t = p.Y < g, b = p.Y >= Height - g;
                if (t && l) { m.Result = (IntPtr)13; return true; }
                if (t && r) { m.Result = (IntPtr)14; return true; }
                if (b && l) { m.Result = (IntPtr)16; return true; }
                if (b && r) { m.Result = (IntPtr)17; return true; }
                if (l) { m.Result = (IntPtr)10; return true; }
                if (r) { m.Result = (IntPtr)11; return true; }
                if (t) { m.Result = (IntPtr)12; return true; }
                if (b) { m.Result = (IntPtr)15; return true; }
            }
            if (_titleBar != null && p.Y < _titleBar.Bottom) { m.Result = (IntPtr)HTCAPTION; return true; }
            return false;
        }

        private void UpdateMaximizedBounds()
        {
            Screen s = Screen.FromHandle(Handle);
            Rectangle wa = s.WorkingArea;
            MaximizedBounds = new Rectangle(wa.X - s.Bounds.X, wa.Y - s.Bounds.Y, wa.Width, wa.Height);
        }

        protected override void OnMove(EventArgs e) { base.OnMove(e); if (IsHandleCreated) UpdateMaximizedBounds(); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_btnMaxRestore != null)
            {
                _btnMaxRestore.Icon = WindowState == FormWindowState.Maximized ? ProIconType.Restore : ProIconType.Maximize;
                _btnMaxRestore.Invalidate();
            }
            if (Padding.All != FrameGrip) ApplyFramePadding();
            Invalidate();
        }

        private void ToggleMaximize()
        {
            UpdateMaximizedBounds();
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            int p = FrameGrip;
            if (p > 0 && _titleBar != null)
            {
                // Boyutlandırma payını komşu yüzeyin rengine boya (görünmez olsun)
                using (SolidBrush side = new SolidBrush(ProTheme.BgSidebar))
                {
                    g.FillRectangle(side, 0, _titleBar.Bottom, p, Height);
                    g.FillRectangle(side, 0, Height - p, Width, p);
                    if (_activePage == 0) g.FillRectangle(side, Width - p, _titleBar.Bottom, p, Height);
                }
            }
            using (Pen border = new Pen(ProTheme.BorderLight))
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        // =====================================================================
        // BAŞLIK ÇUBUĞU
        // =====================================================================
        private Panel BuildTitleBar()
        {
            CaptionPanel t = new CaptionPanel { Dock = DockStyle.Top, Height = Ui.D(42), BackColor = ProTheme.BgTitleBar };
            t.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                Ui.Prep(g);
                int cx = Ui.D(18), cy = t.Height / 2;
                using (SolidBrush red = new SolidBrush(ProTheme.AccentRed)) g.FillEllipse(red, cx - Ui.D(9), cy - Ui.D(9), Ui.D(18), Ui.D(18));
                using (SolidBrush w = new SolidBrush(Color.White)) g.FillEllipse(w, cx - Ui.D(3), cy - Ui.D(3), Ui.D(6), Ui.D(6));
                using (Font f = Ui.Semi(10f))
                {
                    int x = Ui.D(36);
                    Ui.Text(g, "BandiRec Studio", f, ProTheme.TextPrimary, new Rectangle(x, 0, Ui.D(200), t.Height), ContentAlignment.MiddleLeft);
                    int tw = Ui.MeasureWidth("BandiRec Studio", f);
                    using (Font bf = Ui.Semi(7.4f))
                    {
                        Rectangle badge = new Rectangle(x + tw + Ui.D(8), cy - Ui.D(9), Ui.D(34), Ui.D(18));
                        Ui.FillRound(g, badge, Ui.D(4), ProTheme.AccentBlueSoft);
                        Ui.Text(g, "PRO", bf, ProTheme.IsDarkMode ? Color.FromArgb(150, 190, 255) : ProTheme.AccentBlue, badge, ContentAlignment.MiddleCenter);
                    }
                }
            };

            ProIconButton close = new ProIconButton { Icon = ProIconType.Close, Dock = DockStyle.Right, Width = Ui.D(46), DangerHover = true, IconSize = Ui.D(11) };
            close.Click += (s, e) =>
            {
                if (_minimizeToTray && !_forceExit)
                {
                    Hide();
                    _trayIcon.ShowBalloonTip(1800, "BandiRec Studio", "Arka planda çalışıyor. Kısayollar (" + _keyRecStop + " / " + _keySnap + ") aktif.", ToolTipIcon.Info);
                }
                else { _forceExit = true; Close(); }
            };
            _btnMaxRestore = new ProIconButton { Icon = WindowState == FormWindowState.Maximized ? ProIconType.Restore : ProIconType.Maximize, Dock = DockStyle.Right, Width = Ui.D(46), IconSize = Ui.D(11) };
            _btnMaxRestore.Click += (s, e) => ToggleMaximize();
            ProIconButton min = new ProIconButton { Icon = ProIconType.Minimize, Dock = DockStyle.Right, Width = Ui.D(46), IconSize = Ui.D(11) };
            min.Click += (s, e) => WindowState = FormWindowState.Minimized;
            Panel gap = new Panel { Dock = DockStyle.Right, Width = Ui.D(8), BackColor = Color.Transparent };
            _btnThemeToggle = new ProIconButton { Icon = _darkMode ? ProIconType.Sun : ProIconType.Moon, Dock = DockStyle.Right, Width = Ui.D(40), IconSize = Ui.D(15) };
            _btnThemeToggle.Click += (s, e) => ToggleTheme();
            _tips.SetToolTip(_btnThemeToggle, _darkMode ? "Açık temaya geç" : "Koyu temaya geç");
            _tips.SetToolTip(close, _minimizeToTray ? "Tepsiye gizle" : "Kapat");

            // Sağa yaslananlar: son eklenen en sağda
            t.Controls.Add(_btnThemeToggle);
            t.Controls.Add(gap);
            t.Controls.Add(min);
            t.Controls.Add(_btnMaxRestore);
            t.Controls.Add(close);
            return t;
        }

        // =====================================================================
        // SOL GEZİNME ÇUBUĞU
        // =====================================================================
        private Panel BuildNavRail()
        {
            Panel rail = new Panel { Dock = DockStyle.Left, Width = Ui.D(76), BackColor = ProTheme.BgSidebar };
            rail.Paint += (s, e) => { using (Pen p = new Pen(ProTheme.BorderSubtle)) e.Graphics.DrawLine(p, rail.Width - 1, 0, rail.Width - 1, rail.Height); };

            _navRecord = new ProNavItem { Text = "Kayıt", Icon = ProIconType.Video };
            _navGallery = new ProNavItem { Text = "Galeri", Icon = ProIconType.Grid };
            _navSettings = new ProNavItem { Text = "Ayarlar", Icon = ProIconType.Settings };
            ProNavItem[] top = { _navRecord, _navGallery, _navSettings };
            for (int i = 0; i < top.Length; i++)
            {
                int idx = i;
                top[i].Location = new Point(Ui.D(8), Ui.D(10) + i * Ui.D(62));
                top[i].Click += (s, e) => ShowPage(idx);
                rail.Controls.Add(top[i]);
            }

            ProNavItem folder = new ProNavItem { Text = "Klasör", Icon = ProIconType.Folder };
            folder.Click += (s, e) => OpenOutputFolder();
            ProNavItem keys = new ProNavItem { Text = "Kısayol", Icon = ProIconType.Keyboard };
            keys.Click += (s, e) => ShowHotkeysMenu(keys);
            _tips.SetToolTip(folder, "Kayıt klasörünü aç");
            _tips.SetToolTip(keys, "Kısayol tuşları");
            rail.Controls.Add(folder);
            rail.Controls.Add(keys);
            rail.Resize += (s, e) =>
            {
                keys.Location = new Point(Ui.D(8), rail.Height - Ui.D(66));
                folder.Location = new Point(Ui.D(8), rail.Height - Ui.D(128));
            };
            return rail;
        }

        private void ShowPage(int idx)
        {
            _activePage = idx;
            if (_pageRecord == null) return;
            _pageRecord.Visible = idx == 0;
            _pageGallery.Visible = idx == 1;
            _pageSettings.Visible = idx == 2;
            _navRecord.Selected = idx == 0;
            _navGallery.Selected = idx == 1;
            _navSettings.Selected = idx == 2;
            if (idx == 1) RefreshFileList();
            if (idx == 2) SyncSettingsPage();
            Invalidate(false);
        }

        private void ShowHotkeysMenu(Control anchor)
        {
            ContextMenuStrip m = Ui.NewMenu(Ui.Font(9.2f));
            m.ShowCheckMargin = false;
            string[,] rows = {
                { _keyRecStop.ToString(), "Kaydı başlat / durdur" },
                { _keyPause.ToString(), "Duraklat / devam et" },
                { _keySnap.ToString(), "Ekran görüntüsü" },
                { _keyDraw.ToString(), "Ekrana çizim" },
                { _keyZoom.ToString(), "Büyüteç" },
                { _keyKeyCast.ToString(), "Tuş gösterimi" }
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                ToolStripMenuItem it = new ToolStripMenuItem(rows[i, 1]) { ShortcutKeyDisplayString = rows[i, 0], Enabled = true };
                it.Click += (s, e) => { };
                m.Items.Add(it);
            }
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem edit = new ToolStripMenuItem("Kısayolları değiştir...");
            edit.Click += (s, e) => { ShowPage(2); ShowSettingsSection(5); };
            m.Items.Add(edit);
            m.Closed += (s, e) => BeginInvoke((MethodInvoker)delegate { m.Dispose(); });
            m.Show(anchor, new Point(anchor.Width + Ui.D(6), anchor.Height - Ui.D(200)));
        }

        private void OpenOutputFolder()
        {
            try
            {
                if (!Directory.Exists(_outputFolder)) Directory.CreateDirectory(_outputFolder);
                Process.Start("explorer.exe", _outputFolder);
            }
            catch (Exception ex) { AppLog.Error(ex); }
        }

        // =====================================================================
        // DURUM ÇUBUĞU
        // =====================================================================
        private Panel BuildStatusBar()
        {
            Panel bar = new CaptionPanelNoDrag { Dock = DockStyle.Bottom, Height = Ui.D(28), BackColor = ProTheme.BgSidebar };
            bar.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                Ui.Prep(g);
                using (Pen p = new Pen(ProTheme.BorderSubtle)) g.DrawLine(p, 0, 0, bar.Width, 0);
                using (Font f = Ui.Font(8.6f))
                {
                    int x = Ui.D(14), h = bar.Height;
                    Color dot = _sbStatusColor == Color.Empty ? ProTheme.AccentGreen : _sbStatusColor;
                    using (SolidBrush b = new SolidBrush(dot)) g.FillEllipse(b, x, h / 2 - Ui.D(4), Ui.D(8), Ui.D(8));
                    x += Ui.D(16);
                    int w = Ui.MeasureWidth(_sbStatusText, f) + Ui.D(4);
                    Ui.Text(g, _sbStatusText, f, ProTheme.TextPrimary, new Rectangle(x, 0, w, h), ContentAlignment.MiddleLeft);
                    x += w + Ui.D(18);

                    x = DrawStatusItem(g, f, ProIconType.Chip, _sbCaptureText, x, h);
                    x = DrawStatusItem(g, f, ProIconType.Disk, _sbDiskText, x, h);

                    string folder = _outputFolder ?? "";
                    int fw = Math.Min(Ui.MeasureWidth(folder, f) + Ui.D(24), Math.Max(Ui.D(80), bar.Width - x - Ui.D(20)));
                    _sbFolderRect = new Rectangle(bar.Width - fw - Ui.D(12), 0, fw, h);
                    int isz = Ui.D(13);
                    ProTheme.DrawVectorIcon(g, ProIconType.Folder, new Rectangle(_sbFolderRect.X, (h - isz) / 2, isz, isz), ProTheme.TextSecondary);
                    Ui.Text(g, folder, f, ProTheme.TextSecondary, new Rectangle(_sbFolderRect.X + Ui.D(20), 0, fw - Ui.D(20), h), ContentAlignment.MiddleLeft);
                }
            };
            bar.MouseClick += (s, e) => { if (_sbFolderRect.Contains(e.Location)) OpenOutputFolder(); };
            bar.MouseMove += (s, e) => { bar.Cursor = _sbFolderRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default; };
            return bar;
        }

        private sealed class CaptionPanelNoDrag : Panel
        {
            public CaptionPanelNoDrag() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        private int DrawStatusItem(Graphics g, Font f, ProIconType icon, string text, int x, int h)
        {
            if (string.IsNullOrEmpty(text)) return x;
            int isz = Ui.D(13);
            ProTheme.DrawVectorIcon(g, icon, new Rectangle(x, (h - isz) / 2, isz, isz), ProTheme.TextSecondary);
            x += isz + Ui.D(6);
            int w = Ui.MeasureWidth(text, f) + Ui.D(4);
            Ui.Text(g, text, f, ProTheme.TextSecondary, new Rectangle(x, 0, w, h), ContentAlignment.MiddleLeft);
            return x + w + Ui.D(18);
        }

        private void SetStatus(string text, Color color)
        {
            _sbStatusText = text;
            _sbStatusColor = color;
            if (_statusBar != null) _statusBar.Invalidate();
        }

        private void Flash(string text, Color color, int seconds)
        {
            SetStatus(text, color);
            _flashUntil = DateTime.UtcNow.AddSeconds(seconds);
        }

        private uint CurrentVideoBitrate()
        {
            Rectangle r = GetActiveCaptureBounds();
            return Mp4HardwareWriter.ComputeBitrate(Math.Max(32, r.Width & ~1), Math.Max(32, r.Height & ~1), _targetFps, _videoQuality);
        }

        private void UpdateStatusBar()
        {
            if (!_gpuCapture) _sbCaptureText = "Yakalama: GDI";
            else if (_dxgi != null) _sbCaptureText = "Yakalama: GPU (DXGI)";
            else if (_isRecording || _previewEnabled) _sbCaptureText = "Yakalama: GDI (DXGI kullanılamadı)";
            else _sbCaptureText = "Yakalama: GPU (DXGI)";

            try
            {
                string root = Path.GetPathRoot(_outputFolder);
                DriveInfo di = new DriveInfo(root);
                double freeGb = di.AvailableFreeSpace / (1024.0 * 1024 * 1024);
                double bytesPerSec = (CurrentVideoBitrate() + 192000) / 8.0;
                double hours = di.AvailableFreeSpace / bytesPerSec / 3600.0;
                _sbDiskText = string.Format("Boş alan: {0:0} GB  ·  ~{1} kayıt", freeGb, hours >= 1 ? string.Format("{0:0} saat", hours) : string.Format("{0:0} dk", hours * 60));
            }
            catch { _sbDiskText = ""; }
            if (_statusBar != null) _statusBar.Invalidate();
        }

        // =====================================================================
        // KAYIT SAYFASI
        // =====================================================================
        private Panel BuildRecordPage()
        {
            Panel page = new Panel { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow };
            Panel inspector = BuildInspector();
            Panel center = new Panel { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow, Padding = new Padding(Ui.D(18), Ui.D(14), Ui.D(18), Ui.D(14)) };

            // --- Üst: kaynak seçimi ---
            Panel header = new Panel { Dock = DockStyle.Top, Height = Ui.D(46), BackColor = Color.Transparent };
            _segSource = new ProSegmented { Location = new Point(0, Ui.D(2)), Size = new Size(Ui.D(300), Ui.D(36)), Font = Ui.Font(9.2f) };
            _segSource.Add("Ekran", ProIconType.Monitor);
            _segSource.Add("Bölge", ProIconType.Region);
            _segSource.Add("Pencere", ProIconType.Window);
            _segSource.SetSilently(_captureMode);
            _segSource.SegmentClicked += OnSourceSegmentClicked;

            _ddSource = new ProDropdown { Location = new Point(Ui.D(312), Ui.D(2)), Size = new Size(Ui.D(270), Ui.D(36)), Font = Ui.Font(9.2f) };
            _ddSource.DropDownOpening += (s, e) => PopulateSourceDropdown(true);
            _ddSource.SelectedIndexChanged += OnSourceDropdownChanged;

            _btnPreviewToggle = new ProIconButton { Size = new Size(Ui.D(36), Ui.D(36)), IconSize = Ui.D(16) };
            _btnPreviewToggle.Click += (s, e) => TogglePreview();
            _lblResolutionBadge = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleRight, Font = Ui.Font(9f), ForeColor = ProTheme.TextSecondary, BackColor = Color.Transparent, Size = new Size(Ui.D(170), Ui.D(36)) };
            header.Controls.AddRange(new Control[] { _segSource, _ddSource, _btnPreviewToggle, _lblResolutionBadge });
            header.Resize += (s, e) =>
            {
                _btnPreviewToggle.Location = new Point(header.Width - _btnPreviewToggle.Width, Ui.D(2));
                _lblResolutionBadge.Location = new Point(_btnPreviewToggle.Left - _lblResolutionBadge.Width - Ui.D(6), Ui.D(2));
                _lblResolutionBadge.Visible = _lblResolutionBadge.Left > _ddSource.Right + Ui.D(10);
            };

            // --- Alt: efekt çipleri ---
            FlowLayoutPanel chips = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Ui.D(46), WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(0, Ui.D(12), 0, 0) };
            _chipCursor = MakeChip("Fare vurgusu", ProIconType.Cursor, ProTheme.AccentAmber, _cursorHighlight, null);
            _chipCursor.CheckedChanged += (s, e) => { _cursorHighlight = _chipCursor.Checked; _cursorClickEffects = _chipCursor.Checked; SaveSettings(); };
            _chipWebcam = MakeChip("Webcam", ProIconType.Webcam, ProTheme.AccentGreen, _webcamOverlay, null);
            _chipWebcam.CheckedChanged += (s, e) => ToggleWebcam(_chipWebcam.Checked);
            _chipKeyCast = MakeChip("Tuş gösterimi", ProIconType.Keyboard, ProTheme.AccentBlue, _keyCastEnabled, _keyKeyCast.ToString());
            _chipKeyCast.CheckedChanged += (s, e) => { if (_chipKeyCast.Checked != _keyCastEnabled) ToggleKeyCast(); };
            _chipZoom = MakeChip("Büyüteç", ProIconType.Zoom, ProTheme.AccentAmber, _zoomActive, _keyZoom.ToString());
            _chipZoom.CheckedChanged += (s, e) => { if (_chipZoom.Checked != _zoomActive) ToggleZoom(); };
            _chipCountdown = MakeChip("3-2-1", ProIconType.Clock, ProTheme.AccentRed, _countdownEnabled, null);
            _chipCountdown.CheckedChanged += (s, e) => { _countdownEnabled = _chipCountdown.Checked; SaveSettings(); };
            _chipHud = MakeChip("Kayıt paneli", ProIconType.Sliders, ProTheme.AccentBlue, _floatingHudEnabled, null);
            _chipHud.CheckedChanged += (s, e) => { _floatingHudEnabled = _chipHud.Checked; SaveSettings(); };
            _tips.SetToolTip(_chipCursor, "İmleç etrafında vurgu ve tıklama dalgası");
            _tips.SetToolTip(_chipCountdown, "Kayıttan önce 3 saniye geri sayım");
            _tips.SetToolTip(_chipHud, "Kayıt sırasında ekranda küçük kontrol paneli");
            _tips.SetToolTip(_chipWebcam, "Kamerayı videonun köşesine ekle");
            chips.Controls.AddRange(new Control[] { _chipCursor, _chipWebcam, _chipKeyCast, _chipZoom, _chipCountdown, _chipHud });

            // --- Orta: önizleme ---
            Panel previewFrame = new CaptionPanelNoDrag { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow, Padding = new Padding(Ui.D(1)) };
            previewFrame.Paint += (s, e) =>
            {
                Ui.Prep(e.Graphics);
                Rectangle r = new Rectangle(0, 0, previewFrame.Width - 1, previewFrame.Height - 1);
                Ui.FillRound(e.Graphics, r, Ui.D(10), ProTheme.PreviewBg);
                Ui.StrokeRound(e.Graphics, r, Ui.D(10), ProTheme.BorderSubtle);
            };
            Panel previewInner = new Panel { Dock = DockStyle.Fill, BackColor = ProTheme.PreviewBg, Padding = new Padding(Ui.D(8)) };
            _previewBox = new PictureBox { Dock = DockStyle.Fill, BackColor = ProTheme.PreviewBg, SizeMode = PictureBoxSizeMode.Zoom };
            _previewBox.Paint += (s, e) =>
            {
                if (_previewBox.Image != null) return;
                Ui.Prep(e.Graphics);
                int isz = Ui.D(30);
                Rectangle area = _previewBox.ClientRectangle;
                Color c = Color.FromArgb(120, 128, 145);
                ProTheme.DrawVectorIcon(e.Graphics, _previewEnabled ? ProIconType.Eye : ProIconType.EyeOff,
                    new Rectangle((area.Width - isz) / 2, area.Height / 2 - isz - Ui.D(6), isz, isz), c);
                using (Font f = Ui.Font(10f))
                    Ui.Text(e.Graphics, _previewEnabled ? "Önizleme hazırlanıyor" : "Önizleme kapalı  ·  kayıt yine de çalışır", f, c,
                        new Rectangle(0, area.Height / 2 + Ui.D(4), area.Width, Ui.D(24)), ContentAlignment.MiddleCenter);
            };
            previewInner.Controls.Add(_previewBox);
            previewFrame.Controls.Add(previewInner);
            previewFrame.Resize += (s, e) => { previewInner.Bounds = new Rectangle(Ui.D(2), Ui.D(2), previewFrame.Width - Ui.D(4), previewFrame.Height - Ui.D(4)); };
            previewInner.Dock = DockStyle.None;

            Panel spacer = new Panel { Dock = DockStyle.Top, Height = Ui.D(6), BackColor = Color.Transparent };
            center.Controls.Add(previewFrame);
            center.Controls.Add(spacer);
            center.Controls.Add(chips);
            center.Controls.Add(header);

            page.Controls.Add(center);
            page.Controls.Add(inspector);
            UpdatePreviewToggleVisual();
            return page;
        }

        private ProChip MakeChip(string text, ProIconType icon, Color color, bool initial, string hint)
        {
            ProChip c = new ProChip { Text = text, Icon = icon, ActiveColor = color, Hint = hint, Font = Ui.Font(9f), Margin = new Padding(0, 0, Ui.D(8), 0) };
            c.SetSilently(initial);
            c.AutoFit();
            return c;
        }

        private void TogglePreview()
        {
            _previewEnabled = !_previewEnabled;
            if (!_previewEnabled && _previewBox != null) _previewBox.Image = null;
            UpdatePreviewToggleVisual();
            if (_previewBox != null) _previewBox.Invalidate();
            SaveSettings();
        }

        private void UpdatePreviewToggleVisual()
        {
            if (_btnPreviewToggle == null) return;
            _btnPreviewToggle.Icon = _previewEnabled ? ProIconType.Eye : ProIconType.EyeOff;
            _btnPreviewToggle.IconColor = _previewEnabled ? ProTheme.TextSecondary : ProTheme.TextDim;
            _tips.SetToolTip(_btnPreviewToggle, _previewEnabled ? "Önizlemeyi kapat (işlemciyi rahatlatır)" : "Önizlemeyi aç");
            _btnPreviewToggle.Invalidate();
        }

        // ---- Kaynak seçimi ----
        private void OnSourceSegmentClicked(int i)
        {
            if (_isRecording) return;
            if (i == 2) ShowWindowPickerMenu();
            else SetCaptureMode(i);
        }

        private void PopulateSourceDropdown(bool forMenu)
        {
            if (_ddSource == null) return;
            _ddSource.Items.Clear();
            _windowChoices.Clear();
            if (_captureMode == 0)
            {
                Screen[] screens = Screen.AllScreens;
                for (int i = 0; i < screens.Length; i++)
                    _ddSource.Items.Add(string.Format("Monitör {0}  ·  {1}×{2}{3}", i + 1, screens[i].Bounds.Width, screens[i].Bounds.Height, screens[i].Primary ? "  (ana)" : ""));
                _ddSource.Icon = ProIconType.Monitor;
                _ddSource.SetSilently(Math.Max(0, Math.Min(_selectedMonitorIndex, screens.Length - 1)));
            }
            else if (_captureMode == 1)
            {
                Rectangle r = GetActiveCaptureBounds();
                _ddSource.Icon = ProIconType.Region;
                _ddSource.EmptyText = string.Format("Bölge {0}×{1}  ·  çerçeveyi sürükle", r.Width, r.Height);
                _ddSource.SetSilently(-1);
                if (forMenu && _regionForm != null && !_regionForm.IsDisposed) { _regionForm.Show(); _regionForm.Activate(); }
            }
            else
            {
                _ddSource.Icon = ProIconType.Window;
                if (forMenu)
                {
                    foreach (KeyValuePair<IntPtr, string> w in NativeMethods.GetCapturableWindows(Handle))
                    {
                        _windowChoices.Add(w.Key);
                        _ddSource.Items.Add(w.Value.Length > 60 ? w.Value.Substring(0, 57) + "..." : w.Value);
                    }
                    _ddSource.SetSilently(_windowChoices.IndexOf(_targetWindowHandle));
                }
                else
                {
                    _ddSource.EmptyText = string.IsNullOrEmpty(_targetWindowTitle) ? "Pencere seçin" : _targetWindowTitle;
                    _ddSource.SetSilently(-1);
                }
            }
            _ddSource.Invalidate();
        }

        private void OnSourceDropdownChanged(object sender, EventArgs e)
        {
            int idx = _ddSource.SelectedIndex;
            if (idx < 0) return;
            if (_captureMode == 0)
            {
                _selectedMonitorIndex = idx;
                SetCaptureMode(0);
            }
            else if (_captureMode == 2 && idx < _windowChoices.Count)
            {
                _targetWindowHandle = _windowChoices[idx];
                _targetWindowTitle = _ddSource.Items[idx];
                SetCaptureMode(2);
            }
        }

        private void ShowWindowPickerMenu()
        {
            List<KeyValuePair<IntPtr, string>> windows = NativeMethods.GetCapturableWindows(Handle);
            ContextMenuStrip menu = Ui.NewMenu(Ui.Font(9.2f));
            if (windows.Count == 0)
            {
                menu.Items.Add(new ToolStripMenuItem("Kaydedilebilir pencere bulunamadı") { Enabled = false });
            }
            else
            {
                foreach (KeyValuePair<IntPtr, string> w in windows)
                {
                    IntPtr hwnd = w.Key;
                    string title = w.Value.Length > 60 ? w.Value.Substring(0, 57) + "..." : w.Value;
                    ToolStripMenuItem item = new ToolStripMenuItem(title);
                    item.Checked = _captureMode == 2 && _targetWindowHandle == hwnd;
                    item.Click += (s, e) => { _targetWindowHandle = hwnd; _targetWindowTitle = title; SetCaptureMode(2); };
                    menu.Items.Add(item);
                }
            }
            menu.Closed += (s, e) => BeginInvoke((MethodInvoker)delegate { menu.Dispose(); });
            menu.Show(_segSource, new Point(0, _segSource.Height + Ui.D(4)));
        }

        private void SetCaptureMode(int mode)
        {
            _captureMode = mode;
            _isRegionMode = mode == 1;
            if (mode == 1)
            {
                if (_regionForm == null || _regionForm.IsDisposed) _regionForm = new RegionFrameForm();
                _regionForm.Show();
            }
            else if (_regionForm != null && !_regionForm.IsDisposed)
            {
                _regionForm.Hide();
            }
            SetCaptureModeVisuals();
            UpdateResolutionDisplay();
        }

        private void SetCaptureModeVisuals()
        {
            if (_segSource != null) _segSource.SetSilently(_captureMode);
        }

        private void UpdateResolutionDisplay()
        {
            if (_lblResolutionBadge == null) return;
            Rectangle r = GetActiveCaptureBounds();
            _lblResolutionBadge.Text = string.Format("{0} × {1}  ·  {2} FPS", r.Width, r.Height, _targetFps);
            PopulateSourceDropdown(false);
            UpdateEstimate();
        }

        // =====================================================================
        // SAĞ PANEL (ses, video, kayıt kontrolleri)
        // =====================================================================
        private Panel BuildInspector()
        {
            Panel insp = new Panel { Dock = DockStyle.Right, Width = Ui.D(312), BackColor = ProTheme.BgSidebar, Padding = new Padding(Ui.D(18), Ui.D(10), Ui.D(18), Ui.D(16)) };
            insp.Paint += (s, e) => { using (Pen p = new Pen(ProTheme.BorderSubtle)) e.Graphics.DrawLine(p, 0, 0, 0, insp.Height); };

            ProStack stack = new ProStack { Dock = DockStyle.Fill, AutoScroll = false };

            // --- Ses ---
            stack.Controls.Add(new ProCaption("Ses"));

            _btnMicMute = new ProIconButton { Size = new Size(Ui.D(34), Ui.D(34)), IconSize = Ui.D(16) };
            _btnMicMute.Click += (s, e) => { ToggleMicrophone(); SaveSettings(); };
            _ddMic = new ProDropdown { Font = Ui.Font(9f), Height = Ui.D(34) };
            _ddMic.DropDownOpening += (s, e) => PopulateMicDropdown(_ddMic);
            _ddMic.SelectedIndexChanged += (s, e) => { if (!_syncing) SelectMicDevice(_ddMic.SelectedIndex); };
            PopulateMicDropdown(_ddMic);
            stack.Controls.Add(Row(Ui.D(38), _btnMicMute, _ddMic));
            _micVu = new StudioVuMeter { Height = Ui.D(6) };
            _micSlider = new ProSlider { Value = _micVolumePct, FillColor = ProTheme.AccentGreen, Height = Ui.D(22) };
            _lblMicVol = VolLabel(_micVolumePct);
            _micSlider.ValueChanged += (s, e) =>
            {
                _micVolumePct = _micSlider.Value;
                _lblMicVol.Text = _micVolumePct + "%";
                if (_audioEngine != null) _audioEngine.MicGain = _micVolumePct / 100f;
                SaveSettings();
            };
            stack.Controls.Add(MeterBlock(_micVu, _micSlider, _lblMicVol));

            stack.Controls.Add(new Panel { Height = Ui.D(8), BackColor = Color.Transparent });

            _btnDeskMute = new ProIconButton { Size = new Size(Ui.D(34), Ui.D(34)), IconSize = Ui.D(16) };
            _btnDeskMute.Click += (s, e) => { ToggleDesktopAudio(); SaveSettings(); };
            Label deskName = new Label { Text = "Sistem sesi  ·  varsayılan çıkış", Font = Ui.Font(9f), ForeColor = ProTheme.TextPrimary, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Height = Ui.D(34) };
            stack.Controls.Add(Row(Ui.D(38), _btnDeskMute, deskName));
            _desktopVu = new StudioVuMeter { Height = Ui.D(6) };
            _desktopSlider = new ProSlider { Value = _desktopVolumePct, FillColor = ProTheme.AccentBlue, Height = Ui.D(22) };
            _lblDesktopVol = VolLabel(_desktopVolumePct);
            _desktopSlider.ValueChanged += (s, e) =>
            {
                _desktopVolumePct = _desktopSlider.Value;
                _lblDesktopVol.Text = _desktopVolumePct + "%";
                if (_audioEngine != null) _audioEngine.DesktopGain = _desktopVolumePct / 100f;
                SaveSettings();
            };
            stack.Controls.Add(MeterBlock(_desktopVu, _desktopSlider, _lblDesktopVol));
            _tips.SetToolTip(_btnMicMute, "Mikrofonu aç / kapat");
            _tips.SetToolTip(_btnDeskMute, "Sistem sesini aç / kapat");

            // --- Video ---
            stack.Controls.Add(new Panel { Height = Ui.D(10), BackColor = Color.Transparent });
            stack.Controls.Add(new ProCaption("Video"));
            _ddQualityQuick = Dropdown(Ui.D(150), QualityNames, Array.IndexOf(QualityVals, _videoQuality), SetQualityIndex);
            _ddFpsQuick = Dropdown(Ui.D(150), FpsNames, Array.IndexOf(FpsVals, _targetFps), SetFpsIndex);
            stack.Controls.Add(LabeledRow("Kalite", _ddQualityQuick));
            stack.Controls.Add(LabeledRow("Kare hızı", _ddFpsQuick));
            _lblEstimate = new Label { Height = Ui.D(26), Font = Ui.Font(8.6f), ForeColor = ProTheme.TextSecondary, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            stack.Controls.Add(_lblEstimate);

            // --- Alt: süre ve kayıt düğmeleri ---
            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = Ui.D(176), BackColor = Color.Transparent };
            _lblTimer = new Label { Text = "00:00:00", Font = new Font("Consolas", 22f, FontStyle.Regular), ForeColor = ProTheme.TextPrimary, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleCenter };
            _btnRec = new ProButton { NormalColor = ProTheme.AccentRed, HoverColor = ProTheme.AccentRedHover, ForeColor = Color.White, IconColor = Color.White, CornerRadius = Ui.D(10), Font = Ui.Semi(10f), Icon = ProIconType.Record };
            _btnRec.Click += (s, e) => ToggleRecording();
            _btnPause = SmallAction("Duraklat", ProIconType.Pause);
            _btnPause.Click += (s, e) => TogglePause();
            _btnSnap = SmallAction("Fotoğraf", ProIconType.Camera);
            _btnSnap.Click += (s, e) => TakeScreenshot();
            _btnDrawToggle = SmallAction("Çiz", ProIconType.Pen);
            _btnDrawToggle.Click += (s, e) => ToggleScreenDraw();
            bottom.Controls.AddRange(new Control[] { _lblTimer, _btnRec, _btnPause, _btnSnap, _btnDrawToggle });
            bottom.Resize += (s, e) =>
            {
                int w = bottom.Width;
                _lblTimer.Bounds = new Rectangle(0, 0, w, Ui.D(56));
                _btnRec.Bounds = new Rectangle(0, Ui.D(62), w, Ui.D(50));
                int gap = Ui.D(8), bw = (w - gap * 2) / 3, y = Ui.D(122);
                _btnPause.Bounds = new Rectangle(0, y, bw, Ui.D(40));
                _btnSnap.Bounds = new Rectangle(bw + gap, y, bw, Ui.D(40));
                _btnDrawToggle.Bounds = new Rectangle((bw + gap) * 2, y, w - (bw + gap) * 2, Ui.D(40));
            };
            UpdateHotkeyTooltips();

            insp.Controls.Add(stack);
            insp.Controls.Add(bottom);
            return insp;
        }

        private ProButton SmallAction(string text, ProIconType icon)
        {
            return new ProButton { Text = text, Icon = icon, NormalColor = ProTheme.BgCard, HoverColor = ProTheme.BgCardHover, ForeColor = ProTheme.TextPrimary, IconColor = ProTheme.TextSecondary, CornerRadius = Ui.D(8), Font = Ui.Font(8.8f) };
        }

        private Label VolLabel(int pct)
        {
            return new Label { Text = pct + "%", Font = Ui.Mono(8.6f), ForeColor = ProTheme.TextSecondary, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight, Width = Ui.D(44), Height = Ui.D(22) };
        }

        // [ikon][doldur] satırı
        private Panel Row(int height, Control left, Control fill)
        {
            Panel p = new Panel { Height = height, BackColor = Color.Transparent };
            p.Controls.Add(left);
            p.Controls.Add(fill);
            p.Resize += (s, e) =>
            {
                left.Location = new Point(0, (p.Height - left.Height) / 2);
                fill.Bounds = new Rectangle(left.Width + Ui.D(8), (p.Height - fill.Height) / 2, p.Width - left.Width - Ui.D(8), fill.Height);
            };
            return p;
        }

        // VU göstergesi + ses kaydırıcısı + yüzde
        private Panel MeterBlock(StudioVuMeter vu, ProSlider slider, Label pct)
        {
            Panel p = new Panel { Height = Ui.D(36), BackColor = Color.Transparent };
            p.Controls.Add(vu);
            p.Controls.Add(slider);
            p.Controls.Add(pct);
            p.Resize += (s, e) =>
            {
                int left = Ui.D(42);
                vu.Bounds = new Rectangle(left, Ui.D(2), p.Width - left, Ui.D(6));
                slider.Bounds = new Rectangle(left - Ui.D(7), Ui.D(12), p.Width - left - pct.Width + Ui.D(7), Ui.D(22));
                pct.Location = new Point(p.Width - pct.Width, Ui.D(12));
            };
            return p;
        }

        // Solda etiket, sağda kontrol (sağ panel için sıkı satır)
        private Panel LabeledRow(string label, Control editor)
        {
            Panel p = new Panel { Height = Ui.D(42), BackColor = Color.Transparent };
            p.Paint += (s, e) => { using (Font f = Ui.Font(9f)) Ui.Text(e.Graphics, label, f, ProTheme.TextSecondary, new Rectangle(0, 0, p.Width, p.Height), ContentAlignment.MiddleLeft); };
            p.Controls.Add(editor);
            p.Resize += (s, e) => { editor.Location = new Point(p.Width - editor.Width, (p.Height - editor.Height) / 2); };
            return p;
        }

        private ProDropdown Dropdown(int width, string[] items, int selected, Action<int> onChange)
        {
            ProDropdown dd = new ProDropdown { Width = width, Height = Ui.D(32), Font = Ui.Font(9f) };
            dd.Items.AddRange(items);
            dd.SetSilently(selected);
            dd.SelectedIndexChanged += (s, e) => { if (!_syncing && dd.SelectedIndex >= 0) onChange(dd.SelectedIndex); };
            return dd;
        }

        private ProToggleSwitch Toggle(bool initial, Action<bool> onChange)
        {
            ProToggleSwitch sw = new ProToggleSwitch { Size = new Size(Ui.D(44), Ui.D(24)), ActiveColor = ProTheme.AccentBlue, Checked = initial };
            sw.CheckedChanged += (s, e) => { if (!_syncing) onChange(sw.Checked); };
            return sw;
        }

        private void SetFpsIndex(int i)
        {
            _targetFps = FpsVals[i];
            SyncVideoDropdowns();
            UpdateResolutionDisplay();
            UpdateStatusBar();
            SaveSettings();
        }

        private void SetQualityIndex(int i)
        {
            _videoQuality = QualityVals[i];
            SyncVideoDropdowns();
            UpdateEstimate();
            UpdateStatusBar();
            SaveSettings();
        }

        private void SyncVideoDropdowns()
        {
            int fi = Array.IndexOf(FpsVals, _targetFps), qi = Array.IndexOf(QualityVals, _videoQuality);
            if (_ddFpsQuick != null) _ddFpsQuick.SetSilently(fi);
            if (_ddFpsSettings != null) _ddFpsSettings.SetSilently(fi);
            if (_ddQualityQuick != null) _ddQualityQuick.SetSilently(qi);
            if (_ddQualitySettings != null) _ddQualitySettings.SetSilently(qi);
        }

        private void UpdateEstimate()
        {
            if (_lblEstimate == null) return;
            double mbPerMin = (CurrentVideoBitrate() + 192000) / 8.0 * 60 / 1000000.0;
            _lblEstimate.Text = string.Format("MP4  ·  H.264 (GPU)  ·  ~{0:0} MB / dakika", mbPerMin);
        }

        // ---- Mikrofon cihazları ----
        private int ResolveMicDeviceId(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            List<string> names = DualAudioEngine.GetMicDeviceNames();
            return names.IndexOf(name);
        }

        private void PopulateMicDropdown(ProDropdown dd)
        {
            _micDevices = DualAudioEngine.GetMicDeviceNames();
            dd.Items.Clear();
            dd.Items.Add("Windows varsayılanı");
            dd.Items.AddRange(_micDevices);
            dd.Icon = ProIconType.None;
            int id = _audioEngine != null ? _audioEngine.MicDeviceId : -1;
            dd.SetSilently(id < 0 || id >= _micDevices.Count ? 0 : id + 1);
            if (_micDevices.Count == 0) dd.EmptyText = "Mikrofon bulunamadı";
        }

        private void SelectMicDevice(int ddIndex)
        {
            if (ddIndex < 0 || _audioEngine == null) return;
            int id = ddIndex - 1;
            _micDeviceName = id >= 0 && id < _micDevices.Count ? _micDevices[id] : "";
            _audioEngine.SetMicDevice(id);
            _syncing = true;
            try
            {
                if (_ddMic != null && _ddMic.Items.Count > ddIndex) _ddMic.SetSilently(ddIndex);
                if (_ddMicSettings != null && _ddMicSettings.Items.Count > ddIndex) _ddMicSettings.SetSilently(ddIndex);
            }
            finally { _syncing = false; }
            SaveSettings();
        }

        private void UpdateAudioToggleVisuals()
        {
            if (_btnMicMute == null || _audioEngine == null) return;
            bool mic = _audioEngine.MicEnabled, desk = _audioEngine.DesktopEnabled;
            _btnMicMute.Icon = mic ? ProIconType.Mic : ProIconType.MicOff;
            _btnMicMute.IconColor = mic ? ProTheme.AccentGreen : ProTheme.TextDim;
            _btnDeskMute.Icon = desk ? ProIconType.Speaker : ProIconType.SpeakerOff;
            _btnDeskMute.IconColor = desk ? ProTheme.AccentBlue : ProTheme.TextDim;
            _micVu.IsMuted = !mic; if (!mic) _micVu.Level = 0;
            _desktopVu.IsMuted = !desk; if (!desk) _desktopVu.Level = 0;
            _micSlider.Enabled = mic;
            _desktopSlider.Enabled = desk;
            _btnMicMute.Invalidate(); _btnDeskMute.Invalidate(); _micVu.Invalidate(); _desktopVu.Invalidate();
        }

        // =====================================================================
        // KAYIT DURUMU -> ARAYÜZ
        // =====================================================================
        private void OnRecordingStateChanged()
        {
            if (_btnRec == null) return;
            bool rec = _isRecording;
            if (_isSaving)
            {
                _btnRec.Text = "Kaydediliyor...";
                _btnRec.Icon = ProIconType.Clock;
                _btnRec.Enabled = false;
            }
            else if (rec)
            {
                _btnRec.Text = "Kaydı durdur    " + _keyRecStop;
                _btnRec.Icon = ProIconType.Stop;
                _btnRec.NormalColor = ProTheme.Blend(ProTheme.AccentRed, Color.Black, 0.18f);
                _btnRec.HoverColor = ProTheme.AccentRed;
                _btnRec.Enabled = true;
            }
            else
            {
                _btnRec.Text = "Kaydı başlat    " + _keyRecStop;
                _btnRec.Icon = ProIconType.Record;
                _btnRec.NormalColor = ProTheme.AccentRed;
                _btnRec.HoverColor = ProTheme.AccentRedHover;
                _btnRec.Enabled = true;
            }
            _btnPause.Enabled = rec && !_isSaving;
            _btnPause.Text = _isPaused ? "Devam" : "Duraklat";
            _btnPause.Icon = _isPaused ? ProIconType.Play : ProIconType.Pause;
            _segSource.Enabled = !rec && !_isSaving;
            _ddSource.Enabled = !rec && !_isSaving;
            _ddQualityQuick.Enabled = !rec;
            _ddFpsQuick.Enabled = !rec;

            if (_isSaving) SetStatus("Video kaydediliyor...", ProTheme.AccentAmber);
            else if (rec) SetStatus(_isPaused ? "Duraklatıldı" : "Kayıtta", _isPaused ? ProTheme.AccentAmber : ProTheme.AccentRed);
            else if (DateTime.UtcNow >= _flashUntil) SetStatus("Hazır", ProTheme.AccentGreen);

            _lblTimer.ForeColor = rec ? (_isPaused ? ProTheme.AccentAmber : ProTheme.AccentRed) : ProTheme.TextPrimary;
            _btnRec.Invalidate(); _btnPause.Invalidate();
        }

        private void UpdateHotkeyTooltips()
        {
            if (_tips == null || _btnRec == null) return;
            _tips.SetToolTip(_btnRec, "Kaydı başlat / durdur (" + _keyRecStop + ")");
            _tips.SetToolTip(_btnPause, "Duraklat / devam et (" + _keyPause + ")");
            _tips.SetToolTip(_btnSnap, "Ekran görüntüsü al (" + _keySnap + ")");
            _tips.SetToolTip(_btnDrawToggle, "Ekrana çizim (" + _keyDraw + ")");
        }

        private void ReRegisterHotkeysAndLabels()
        {
            UnregisterGlobalHotkeys();
            RegisterGlobalHotkeys();
            OnRecordingStateChanged();
            UpdateHotkeyTooltips();
            if (_chipKeyCast != null) { _chipKeyCast.Hint = _keyKeyCast.ToString(); _chipKeyCast.AutoFit(); }
            if (_chipZoom != null) { _chipZoom.Hint = _keyZoom.ToString(); _chipZoom.AutoFit(); }
        }

        // Her UI zamanlayıcı adımında (55 ms)
        private void UpdateLiveUi()
        {
            _uiTick++;
            if (_chipZoom != null) _chipZoom.SetSilently(_zoomActive);
            if (_chipKeyCast != null) _chipKeyCast.SetSilently(_keyCastEnabled);
            if (_chipWebcam != null) _chipWebcam.SetSilently(_webcamOverlay);

            if (!_isRecording && !_isSaving && _flashUntil != DateTime.MinValue && DateTime.UtcNow >= _flashUntil)
            {
                _flashUntil = DateTime.MinValue;
                SetStatus("Hazır", ProTheme.AccentGreen);
            }

            // Kayıtta süre yanıp sönen kırmızı
            if (_isRecording && !_isPaused && _lblTimer != null)
            {
                bool on = (_uiTick / 9) % 2 == 0;
                _lblTimer.ForeColor = on ? ProTheme.AccentRed : ProTheme.Blend(ProTheme.AccentRed, ProTheme.BgSidebar, 0.45f);
            }

            if (_uiTick % 18 == 0) UpdateStatusBar();
        }

        // =====================================================================
        // GALERİ
        // =====================================================================
        private Panel BuildGalleryPage()
        {
            Panel page = new Panel { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow, Padding = new Padding(Ui.D(22), Ui.D(14), Ui.D(10), Ui.D(8)) };

            Panel header = new CaptionPanelNoDrag { Dock = DockStyle.Top, Height = Ui.D(52), BackColor = ProTheme.BgWindow };
            _galleryHeader = header;
            header.Paint += (s, e) =>
            {
                Ui.Prep(e.Graphics);
                using (Font f = Ui.Semi(14f))
                {
                    Ui.Text(e.Graphics, "Galeri", f, ProTheme.TextPrimary, new Rectangle(0, 0, Ui.D(120), Ui.D(40)), ContentAlignment.MiddleLeft);
                    int w = Ui.MeasureWidth("Galeri", f);
                    using (Font fs = Ui.Font(9f))
                        Ui.Text(e.Graphics, _galleryCountText, fs, ProTheme.TextSecondary, new Rectangle(w + Ui.D(10), Ui.D(4), Ui.D(200), Ui.D(36)), ContentAlignment.MiddleLeft);
                }
            };

            ProIconButton btnFolder = new ProIconButton { Icon = ProIconType.Folder, Size = new Size(Ui.D(36), Ui.D(34)), IconSize = Ui.D(16) };
            btnFolder.Click += (s, e) => OpenOutputFolder();
            ProIconButton btnRefresh = new ProIconButton { Icon = ProIconType.Refresh, Size = new Size(Ui.D(36), Ui.D(34)), IconSize = Ui.D(15) };
            btnRefresh.Click += (s, e) => RefreshFileList();
            _tips.SetToolTip(btnFolder, "Klasörde aç");
            _tips.SetToolTip(btnRefresh, "Yenile");

            _segGalleryFilter = new ProSegmented { Size = new Size(Ui.D(250), Ui.D(34)), Font = Ui.Font(9f) };
            _segGalleryFilter.Add("Tümü", ProIconType.None);
            _segGalleryFilter.Add("Videolar", ProIconType.None);
            _segGalleryFilter.Add("Fotoğraflar", ProIconType.None);
            _segGalleryFilter.SegmentClicked += i => { _segGalleryFilter.SelectedIndex = i; RefreshFileList(); };

            _txtGallerySearch = new ProTextField { Size = new Size(Ui.D(220), Ui.D(34)) };
            _txtGallerySearch.Placeholder = "Dosya ara";
            _txtGallerySearch.Box.TextChanged += (s, e) => RefreshFileList();

            header.Controls.AddRange(new Control[] { btnFolder, btnRefresh, _segGalleryFilter, _txtGallerySearch });
            header.Resize += (s, e) =>
            {
                int x = header.Width - Ui.D(12);
                x -= btnFolder.Width; btnFolder.Location = new Point(x, Ui.D(3));
                x -= btnRefresh.Width + Ui.D(4); btnRefresh.Location = new Point(x, Ui.D(3));
                x -= _segGalleryFilter.Width + Ui.D(10); _segGalleryFilter.Location = new Point(x, Ui.D(3));
                x -= _txtGallerySearch.Width + Ui.D(10); _txtGallerySearch.Location = new Point(x, Ui.D(3));
            };

            _galleryFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ProTheme.BgWindow, Padding = new Padding(0, Ui.D(4), 0, Ui.D(8)) };

            Control empty = new CaptionPanelNoDrag { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow, Visible = false };
            empty.Paint += (s, e) =>
            {
                Ui.Prep(e.Graphics);
                Rectangle a = empty.ClientRectangle;
                int isz = Ui.D(40);
                ProTheme.DrawVectorIcon(e.Graphics, ProIconType.Film, new Rectangle((a.Width - isz) / 2, a.Height / 2 - Ui.D(70), isz, isz), ProTheme.TextDim);
                bool filtered = _txtGallerySearch != null && _txtGallerySearch.Text.Length > 0;
                using (Font f = Ui.Semi(12f))
                    Ui.Text(e.Graphics, filtered ? "Eşleşen dosya yok" : "İlk kaydını başlat", f, ProTheme.TextPrimary, new Rectangle(0, a.Height / 2 - Ui.D(20), a.Width, Ui.D(28)), ContentAlignment.MiddleCenter);
                using (Font f = Ui.Font(9.4f))
                    Ui.Text(e.Graphics, filtered ? "Aramayı veya filtreyi değiştir." : "Kayıtların ve ekran görüntülerin burada görünecek. Başlamak için " + _keyRecStop + " tuşuna bas.",
                        f, ProTheme.TextSecondary, new Rectangle(0, a.Height / 2 + Ui.D(12), a.Width, Ui.D(24)), ContentAlignment.MiddleCenter);
            };
            _galleryEmpty = empty;

            page.Controls.Add(_galleryFlow);
            page.Controls.Add(empty);
            page.Controls.Add(header);
            return page;
        }

        private void RefreshFileList()
        {
            if (_galleryFlow == null) return;
            List<FileInfo> files = new List<FileInfo>();
            try
            {
                if (Directory.Exists(_outputFolder))
                {
                    string q = _txtGallerySearch != null ? _txtGallerySearch.Text.Trim() : "";
                    int filter = _segGalleryFilter != null ? _segGalleryFilter.SelectedIndex : 0;
                    foreach (FileInfo fi in new DirectoryInfo(_outputFolder).GetFiles())
                    {
                        string ext = fi.Extension.ToUpperInvariant();
                        bool video = ext == ".MP4" || ext == ".AVI";
                        bool image = ext == ".PNG" || ext == ".JPG" || ext == ".BMP";
                        if (!video && !image) continue;
                        if (filter == 1 && !video) continue;
                        if (filter == 2 && !image) continue;
                        if (q.Length > 0 && fi.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        files.Add(fi);
                    }
                }
            }
            catch (Exception ex) { AppLog.Error(ex); }
            files.Sort((a, b) => b.CreationTime.CompareTo(a.CreationTime));

            long total = 0;
            foreach (FileInfo f in files) total += f.Length;
            _galleryCountText = files.Count == 0 ? "" : string.Format("{0} dosya  ·  {1}", files.Count, FormatSize(total));

            _galleryFlow.SuspendLayout();
            for (int i = _galleryFlow.Controls.Count - 1; i >= 0; i--)
            {
                Control c = _galleryFlow.Controls[i];
                _galleryFlow.Controls.RemoveAt(i);
                c.Dispose();
            }
            int shown = 0;
            foreach (FileInfo fi in files)
            {
                if (++shown > 300) break;
                _galleryFlow.Controls.Add(MakeGalleryCard(fi));
            }
            _galleryFlow.ResumeLayout(true);

            bool none = files.Count == 0;
            _galleryFlow.Visible = !none;
            _galleryEmpty.Visible = none;
            _galleryEmpty.Invalidate();
            if (_galleryHeader != null) _galleryHeader.Invalidate();
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024) return string.Format("{0:0.0} GB", bytes / (1024.0 * 1024 * 1024));
            if (bytes >= 1024L * 1024) return string.Format("{0:0.0} MB", bytes / (1024.0 * 1024));
            return string.Format("{0:0} KB", bytes / 1024.0);
        }

        private ProGalleryCard MakeGalleryCard(FileInfo fi)
        {
            string ext = fi.Extension.ToUpperInvariant();
            ProGalleryCard card = new ProGalleryCard
            {
                FilePath = fi.FullName,
                IsVideo = ext == ".MP4" || ext == ".AVI",
                Title = Path.GetFileNameWithoutExtension(fi.Name),
                Meta = FormatSize(fi.Length) + "  ·  " + fi.CreationTime.ToString("dd.MM.yyyy HH:mm") + "  ·  " + ext.TrimStart('.')
            };
            _tips.SetToolTip(card, fi.Name);
            card.OpenRequested += (s, e) => OpenFile(card.FilePath);
            card.RevealRequested += (s, e) => { try { Process.Start("explorer.exe", "/select,\"" + card.FilePath + "\""); } catch (Exception ex) { AppLog.Error(ex); } };
            card.DeleteRequested += (s, e) => DeleteFileToRecycleBin(card.FilePath);

            ShellThumbs.Result r = ShellThumbs.Request(fi.FullName, res =>
            {
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke((MethodInvoker)delegate { if (!card.IsDisposed) ApplyThumb(card, res); });
                }
                catch (Exception ex) { AppLog.Error(ex); }
            });
            if (r != null) ApplyThumb(card, r);
            return card;
        }

        private static void ApplyThumb(ProGalleryCard card, ShellThumbs.Result r)
        {
            if (r == null) return;
            card.Thumbnail = r.Thumbnail;
            if (r.Duration.HasValue)
            {
                TimeSpan d = r.Duration.Value;
                card.Duration = d.TotalHours >= 1 ? string.Format("{0}:{1:D2}:{2:D2}", (int)d.TotalHours, d.Minutes, d.Seconds) : string.Format("{0}:{1:D2}", d.Minutes, d.Seconds);
            }
        }

        private void OpenFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { AppLog.Error(ex); MessageBox.Show("Dosya açılamadı: " + ex.Message, "BandiRec Studio", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void DeleteFileToRecycleBin(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            DialogResult ok = MessageBox.Show(Path.GetFileName(path) + "\n\nBu dosya Geri Dönüşüm Kutusu'na taşınsın mı?",
                "Dosyayı sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (ok != DialogResult.Yes) return;
            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                Flash("Geri Dönüşüm Kutusu'na taşındı", ProTheme.AccentAmber, 4);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { AppLog.Error(ex); MessageBox.Show("Silinemedi: " + ex.Message, "BandiRec Studio", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            RefreshFileList();
        }

        // =====================================================================
        // AYARLAR
        // =====================================================================
        private Panel BuildSettingsPage()
        {
            _settingsNav.Clear();
            _settingsSections.Clear();
            Panel page = new Panel { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow };

            Panel nav = new Panel { Dock = DockStyle.Left, Width = Ui.D(222), BackColor = ProTheme.BgWindow, Padding = new Padding(Ui.D(14), Ui.D(18), Ui.D(14), Ui.D(14)) };
            nav.Paint += (s, e) =>
            {
                using (Pen p = new Pen(ProTheme.BorderSubtle)) e.Graphics.DrawLine(p, nav.Width - 1, 0, nav.Width - 1, nav.Height);
                Ui.Prep(e.Graphics);
                using (Font f = Ui.Semi(14f))
                    Ui.Text(e.Graphics, "Ayarlar", f, ProTheme.TextPrimary, new Rectangle(Ui.D(16), Ui.D(10), nav.Width, Ui.D(34)), ContentAlignment.MiddleLeft);
            };
            Panel host = new Panel { Dock = DockStyle.Fill, BackColor = ProTheme.BgWindow };

            string[] names = { "Video", "Ses", "İmleç ve efektler", "Filigran ve webcam", "Ekran görüntüsü", "Kısayollar", "Genel" };
            ProIconType[] icons = { ProIconType.Film, ProIconType.Speaker, ProIconType.Cursor, ProIconType.Webcam, ProIconType.Camera, ProIconType.Keyboard, ProIconType.Settings };
            Control[] sections = { BuildVideoSection(), BuildAudioSection(), BuildEffectsSection(), BuildOverlaySection(), BuildScreenshotSection(), BuildHotkeySection(), BuildGeneralSection() };
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                ProListItem item = new ProListItem { Text = names[i], Icon = icons[i], Location = new Point(Ui.D(14), Ui.D(60) + i * Ui.D(42)), Width = Ui.D(192) };
                item.Click += (s, e) => ShowSettingsSection(idx);
                nav.Controls.Add(item);
                _settingsNav.Add(item);
                sections[i].Dock = DockStyle.Fill;
                sections[i].Visible = false;
                host.Controls.Add(sections[i]);
                _settingsSections.Add(sections[i]);
            }

            page.Controls.Add(host);
            page.Controls.Add(nav);
            ShowSettingsSection(_settingsIdx);
            return page;
        }

        private void ShowSettingsSection(int idx)
        {
            _settingsIdx = idx;
            for (int i = 0; i < _settingsSections.Count; i++)
            {
                _settingsSections[i].Visible = i == idx;
                _settingsNav[i].Selected = i == idx;
            }
        }

        private ProStack NewSection(string title, string subtitle)
        {
            ProStack s = new ProStack { BackColor = ProTheme.BgWindow, Padding = new Padding(Ui.D(32), Ui.D(22), Ui.D(36), Ui.D(24)) };
            s.Controls.Add(new ProSectionTitle(title, subtitle));
            s.Controls.Add(new Panel { Height = Ui.D(6), BackColor = Color.Transparent });
            return s;
        }

        private ProSettingRow SRow(string title, string desc, Control editor)
        {
            return new ProSettingRow(title, desc, editor);
        }

        private Control BuildVideoSection()
        {
            ProStack s = NewSection("Video", "Kayıt kalitesi ve performans");
            _ddFpsSettings = Dropdown(Ui.D(210), FpsNames, Array.IndexOf(FpsVals, _targetFps), SetFpsIndex);
            _ddQualitySettings = Dropdown(Ui.D(210), QualityNames, Array.IndexOf(QualityVals, _videoQuality), SetQualityIndex);
            s.Controls.Add(SRow("Kare hızı", "Yüksek kare hızı daha akıcı ama daha büyük dosya demek. Oyunlar için 60 önerilir.", _ddFpsSettings));
            s.Controls.Add(SRow("Kalite", "Bitrate çözünürlüğe göre otomatik ayarlanır.", _ddQualitySettings));
            s.Controls.Add(SRow("GPU ekran yakalama (DXGI)", "Daha az işlemci kullanır ve oyunlarda siyah ekranı önler. Sorun yaşarsan kapat.",
                Toggle(_gpuCapture, v => { _gpuCapture = v; if (!v) ReleaseDxgi(); AppLog.Info("GPU yakalama " + (v ? "açıldı" : "kapatıldı")); UpdateStatusBar(); SaveSettings(); })));
            int asIdx = Array.IndexOf(AutoStopVals, _autoStopMinutes);
            s.Controls.Add(SRow("Otomatik durdur", "Süre dolunca kayıt kendiliğinden bitip kaydedilir.",
                Dropdown(Ui.D(210), AutoStopNames, asIdx < 0 ? 0 : asIdx, i => { _autoStopMinutes = AutoStopVals[i]; SaveSettings(); })));
            int zi = 0;
            for (int i = 0; i < ZoomVals.Length; i++) if (Math.Abs(ZoomVals[i] - _zoomLevelSetting) < 0.05f) { zi = i; break; }
            s.Controls.Add(SRow("Büyüteç oranı", _keyZoom + " ile açılan yakınlaştırmanın gücü.",
                Dropdown(Ui.D(210), ZoomNames, zi, i => { _zoomLevelSetting = ZoomVals[i]; SaveSettings(); })));
            return s;
        }

        private Control BuildAudioSection()
        {
            ProStack s = NewSection("Ses", "Mikrofon ve sistem sesi");
            _ddMicSettings = new ProDropdown { Width = Ui.D(260), Height = Ui.D(32), Font = Ui.Font(9f) };
            PopulateMicDropdown(_ddMicSettings);
            _ddMicSettings.DropDownOpening += (a, b) => PopulateMicDropdown(_ddMicSettings);
            _ddMicSettings.SelectedIndexChanged += (a, b) => { if (!_syncing) SelectMicDevice(_ddMicSettings.SelectedIndex); };
            s.Controls.Add(SRow("Mikrofon", "Kayıtta kullanılacak giriş cihazı.", _ddMicSettings));
            _swMicSettings = Toggle(_audioEngine == null || _audioEngine.MicEnabled, v => { if (_audioEngine.MicEnabled != v) { ToggleMicrophone(); SaveSettings(); } });
            s.Controls.Add(SRow("Mikrofonu kaydet", "Kapalıyken sesin videoya girmez.", _swMicSettings));
            _swDeskSettings = Toggle(_audioEngine == null || _audioEngine.DesktopEnabled, v => { if (_audioEngine.DesktopEnabled != v) { ToggleDesktopAudio(); SaveSettings(); } });
            s.Controls.Add(SRow("Sistem sesini kaydet", "Oyun, video ve uygulama sesleri (varsayılan çıkış cihazından).", _swDeskSettings));
            return s;
        }

        private Control BuildEffectsSection()
        {
            ProStack s = NewSection("İmleç ve efektler", "Videoya eklenen görsel yardımcılar");
            s.Controls.Add(SRow("Fare imlecini göster", null, Toggle(_showCursor, v => { _showCursor = v; SaveSettings(); })));
            s.Controls.Add(SRow("İmleç vurgusu", "İmlecin etrafında sarı bir halka.", Toggle(_cursorHighlight, v => { _cursorHighlight = v; if (_chipCursor != null) _chipCursor.SetSilently(v); SaveSettings(); })));
            s.Controls.Add(SRow("Tıklama dalgası", "Sol ve sağ tıklamalarda halka efekti.", Toggle(_cursorClickEffects, v => { _cursorClickEffects = v; SaveSettings(); })));
            s.Controls.Add(SRow("Tuş gösterimi", "Basılan tuşları videonun altında gösterir (" + _keyKeyCast + ").", Toggle(_keyCastEnabled, v => { if (v != _keyCastEnabled) ToggleKeyCast(); })));
            s.Controls.Add(SRow("Tuşları masaüstünde de göster", "Kayıt sırasında tuşlar ekranda da belirir.", Toggle(_keyCastOnScreen, v => { _keyCastOnScreen = v; SaveSettings(); })));
            s.Controls.Add(SRow("Geri sayım", "Kayıt başlamadan önce 3-2-1.", Toggle(_countdownEnabled, v => { _countdownEnabled = v; if (_chipCountdown != null) _chipCountdown.SetSilently(v); SaveSettings(); })));
            s.Controls.Add(SRow("Kayıt paneli", "Kayıt sırasında ekranda süre ve kontrolleri gösteren küçük panel.", Toggle(_floatingHudEnabled, v => { _floatingHudEnabled = v; if (_chipHud != null) _chipHud.SetSilently(v); SaveSettings(); })));
            return s;
        }

        private Control BuildOverlaySection()
        {
            ProStack s = NewSection("Filigran ve webcam", "Videonun köşesine eklenenler");
            s.Controls.Add(SRow("Filigran", "Videonun sol alt köşesine kanal adı veya yazı ekler.", Toggle(_watermarkEnabled, v => { _watermarkEnabled = v; SaveSettings(); })));
            ProTextField wm = new ProTextField { Width = Ui.D(260) };
            wm.Text = _watermarkText;
            wm.Placeholder = "Kanal adın";
            wm.Box.TextChanged += (a, b) => { _watermarkText = wm.Text; SaveSettings(); };
            s.Controls.Add(SRow("Filigran metni", null, wm));
            s.Controls.Add(SRow("Webcam", "Kamera görüntüsünü videoya ekler.", Toggle(_webcamOverlay, v => { ToggleWebcam(v); if (_chipWebcam != null) _chipWebcam.SetSilently(v); })));
            s.Controls.Add(SRow("Webcam konumu", null, Dropdown(Ui.D(210), new[] { "Sağ alt", "Sol alt", "Sağ üst", "Sol üst" }, _webcamCorner, i => { _webcamCorner = i; SaveSettings(); })));
            return s;
        }

        private Control BuildScreenshotSection()
        {
            ProStack s = NewSection("Ekran görüntüsü", _keySnap + " ile arka planda bile anında alınır");
            string[] fmts = { "PNG", "JPG", "BMP" };
            s.Controls.Add(SRow("Dosya biçimi", "PNG kayıpsız, JPG küçük, BMP sıkıştırılmamış.",
                Dropdown(Ui.D(210), new[] { "PNG  ·  kayıpsız", "JPG  ·  küçük dosya", "BMP  ·  ham" }, Math.Max(0, Array.IndexOf(fmts, _imageFormat)), i => { _imageFormat = fmts[i]; SaveSettings(); })));
            ProButton snap = new ProButton { Text = "Şimdi al", Icon = ProIconType.Camera, Size = new Size(Ui.D(140), Ui.D(34)), NormalColor = ProTheme.BgCard, HoverColor = ProTheme.BgCardHover, ForeColor = ProTheme.TextPrimary, IconColor = ProTheme.TextSecondary, Font = Ui.Font(9f), CornerRadius = Ui.D(7) };
            snap.Click += (a, b) => TakeScreenshot();
            s.Controls.Add(SRow("Ekran görüntüsü al", "Seçili kaynağı (ekran, bölge veya pencere) yakalar.", snap));
            return s;
        }

        private Control BuildHotkeySection()
        {
            ProStack s = NewSection("Kısayollar", "Uygulama arka plandayken de çalışır");
            string[] keyNames = Array.ConvertAll(HotkeyChoices, k => k.ToString());
            s.Controls.Add(SRow("Kaydı başlat / durdur", null, Dropdown(Ui.D(140), keyNames, Array.IndexOf(HotkeyChoices, _keyRecStop), i => { _keyRecStop = HotkeyChoices[i]; ReRegisterHotkeysAndLabels(); SaveSettings(); })));
            s.Controls.Add(SRow("Duraklat / devam et", null, Dropdown(Ui.D(140), keyNames, Array.IndexOf(HotkeyChoices, _keyPause), i => { _keyPause = HotkeyChoices[i]; ReRegisterHotkeysAndLabels(); SaveSettings(); })));
            s.Controls.Add(SRow("Ekran görüntüsü", null, Dropdown(Ui.D(140), keyNames, Array.IndexOf(HotkeyChoices, _keySnap), i => { _keySnap = HotkeyChoices[i]; ReRegisterHotkeysAndLabels(); SaveSettings(); })));
            s.Controls.Add(SRow("Ekrana çizim", null, Dropdown(Ui.D(140), keyNames, Array.IndexOf(HotkeyChoices, _keyDraw), i => { _keyDraw = HotkeyChoices[i]; ReRegisterHotkeysAndLabels(); SaveSettings(); })));
            s.Controls.Add(SRow("Büyüteç", null, Dropdown(Ui.D(140), keyNames, Array.IndexOf(HotkeyChoices, _keyZoom), i => { _keyZoom = HotkeyChoices[i]; ReRegisterHotkeysAndLabels(); SaveSettings(); })));
            s.Controls.Add(SRow("Tuş gösterimi", null, Dropdown(Ui.D(140), keyNames, Array.IndexOf(HotkeyChoices, _keyKeyCast), i => { _keyKeyCast = HotkeyChoices[i]; ReRegisterHotkeysAndLabels(); SaveSettings(); })));
            return s;
        }

        private Control BuildGeneralSection()
        {
            ProStack s = NewSection("Genel", null);

            Panel folderEditor = new Panel { Size = new Size(Ui.D(460), Ui.D(34)), BackColor = Color.Transparent };
            _txtFolder = new ProTextField { Bounds = new Rectangle(0, 0, Ui.D(340), Ui.D(34)) };
            _txtFolder.Text = _outputFolder;
            _txtFolder.Box.ReadOnly = true;
            ProButton browse = new ProButton { Text = "Değiştir", Bounds = new Rectangle(Ui.D(350), 0, Ui.D(110), Ui.D(34)), NormalColor = ProTheme.BgCard, HoverColor = ProTheme.BgCardHover, ForeColor = ProTheme.TextPrimary, Font = Ui.Font(9f), CornerRadius = Ui.D(7) };
            browse.Click += (a, b) =>
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = _outputFolder;
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                    {
                        _outputFolder = fbd.SelectedPath;
                        _txtFolder.Text = _outputFolder;
                        SaveSettings();
                        RefreshFileList();
                        UpdateStatusBar();
                    }
                }
            };
            folderEditor.Controls.Add(_txtFolder);
            folderEditor.Controls.Add(browse);
            s.Controls.Add(SRow("Kayıt klasörü", "Videolar ve ekran görüntüleri buraya kaydedilir.", folderEditor));

            ProSegmented theme = new ProSegmented { Size = new Size(Ui.D(210), Ui.D(34)), Font = Ui.Font(9f) };
            theme.Add("Koyu", ProIconType.Moon);
            theme.Add("Açık", ProIconType.Sun);
            theme.SetSilently(_darkMode ? 0 : 1);
            theme.SegmentClicked += i => { if ((i == 0) != _darkMode) BeginInvoke((MethodInvoker)ToggleTheme); };
            s.Controls.Add(SRow("Tema", null, theme));

            s.Controls.Add(SRow("Kapatınca tepsiye gizle", "Pencere kapansa da kısayollar çalışmaya devam eder.", Toggle(_minimizeToTray, v => { _minimizeToTray = v; SaveSettings(); })));
            s.Controls.Add(SRow("Bu pencereyi kayıtta gizle", "BandiRec penceresi videolarda ve ekran görüntülerinde görünmez.", Toggle(_hideSelfFromCapture, v => { _hideSelfFromCapture = v; ApplyCaptureVisibility(); SaveSettings(); })));

            ProButton logs = new ProButton { Text = "Günlüğü aç", Icon = ProIconType.Info, Size = new Size(Ui.D(140), Ui.D(34)), NormalColor = ProTheme.BgCard, HoverColor = ProTheme.BgCardHover, ForeColor = ProTheme.TextPrimary, IconColor = ProTheme.TextSecondary, Font = Ui.Font(9f), CornerRadius = Ui.D(7) };
            logs.Click += (a, b) =>
            {
                try
                {
                    if (File.Exists(AppLog.LogPath)) Process.Start("notepad.exe", "\"" + AppLog.LogPath + "\"");
                    else MessageBox.Show("Henüz günlük kaydı yok.", "BandiRec Studio");
                }
                catch (Exception ex) { AppLog.Error(ex); }
            };
            s.Controls.Add(SRow("Sorun giderme", "Kayıt hatalarının ayrıntıları günlük dosyasında tutulur.", logs));
            ProSettingRow ver = SRow("BandiRec Studio PRO", "Sürüm 1.4  ·  GPU yakalama (DXGI)  ·  H.264 donanım kodlama", null);
            ver.ShowDivider = false;
            s.Controls.Add(ver);
            return s;
        }

        // Ayarlar sayfası her açılışta güncel değerlerle yeniden kurulur
        // (kayıt ekranındaki çiplerden / kısayollardan yapılan değişiklikler yansısın)
        private void SyncSettingsPage()
        {
            if (_contentArea == null || _pageSettings == null) return;
            Panel old = _pageSettings;
            _contentArea.SuspendLayout();
            _pageSettings = BuildSettingsPage();
            _pageSettings.Visible = true;
            _contentArea.Controls.Add(_pageSettings);
            _contentArea.Controls.Remove(old);
            old.Dispose();
            _contentArea.ResumeLayout(true);
        }
    }
}
