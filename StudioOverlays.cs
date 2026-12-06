using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BandiRec
{
    // =========================================================================
    // 1. 3-2-1 RECORDING COUNTDOWN OVERLAY (Excluded from capture)
    // =========================================================================
    public class CountdownOverlayForm : Form
    {
        private int _count = 3;
        private System.Windows.Forms.Timer _timer;
        public event Action Completed;

        public CountdownOverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Size = new Size(180, 180);
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.BackColor = Color.FromArgb(18, 20, 28);
            this.DoubleBuffered = true;
            this.Opacity = 0.92;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(0, 0, 180, 180);
                this.Region = new Region(gp);
            }

            _timer = new System.Windows.Forms.Timer { Interval = 850 };
            _timer.Tick += (s, e) =>
            {
                _count--;
                if (_count <= 0)
                {
                    _timer.Stop();
                    this.Close();
                    if (Completed != null) Completed();
                }
                else
                {
                    this.Invalidate();
                }
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE (never steals focus or flashes desktop!)
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { NativeMethods.SetWindowDisplayAffinity(this.Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE); } catch (Exception logEx) { AppLog.Error(logEx); }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(18, 20, 28));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            using (Pen ring = new Pen(ProTheme.AccentRed, 6f))
            {
                g.DrawEllipse(ring, 4, 4, this.Width - 9, this.Height - 9);
            }

            using (Font f = new Font("Segoe UI", 68f, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(Color.White))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(_count.ToString(), f, tb, new RectangleF(0, 0, this.Width, this.Height), sf);
            }
        }
    }

    // =========================================================================
    // 2. FLOATING MINI CONTROL HUD DURING RECORDING (Excluded from video!)
    // =========================================================================
    public class FloatingHudForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        public event Action StopRequested;
        public event Action PauseRequested;
        public event Action SnapRequested;
        public event Action MicToggleRequested;
        public event Action DrawToggleRequested;
        public event Action ZoomToggleRequested;

        private Label _lblTime;
        private ProButton _btnPause;
        private ProButton _btnMic;
        private ProButton _btnDraw;
        private ProButton _btnZoom;
        private bool _isPaused = false;
        private bool _micOn = true;
        private bool _isZoomed = false;

        public FloatingHudForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            Rectangle scr = Screen.PrimaryScreen.WorkingArea;
            this.Size = new Size(388, 48);
            this.Location = new Point((scr.Width - this.Width) / 2, 14);
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.BackColor = Color.FromArgb(20, 22, 30);
            this.DoubleBuffered = true;
            this.Opacity = 0.94;

            this.MouseDown += DragHud;

            Panel dot = new Panel { Location = new Point(14, 19), Size = new Size(10, 10), BackColor = ProTheme.AccentRed };
            dot.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(this.BackColor);
                using (SolidBrush b = new SolidBrush(_isPaused ? ProTheme.AccentAmber : ProTheme.AccentRed))
                    e.Graphics.FillEllipse(b, 0, 0, 9, 9);
            };
            dot.MouseDown += DragHud;

            _lblTime = new Label
            {
                Text = "00:00:00",
                Font = new Font("Consolas", 11.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(30, 14),
                AutoSize = true
            };
            _lblTime.MouseDown += DragHud;

            ProButton btnStop = CreateMiniBtn(ProIconType.Stop, 122, ProTheme.AccentRed, Color.White);
            btnStop.Click += (s, e) => { if (StopRequested != null) StopRequested(); };

            _btnPause = CreateMiniBtn(ProIconType.Pause, 164, Color.FromArgb(36, 40, 54), Color.White);
            _btnPause.Click += (s, e) => { if (PauseRequested != null) PauseRequested(); };

            ProButton btnSnap = CreateMiniBtn(ProIconType.Camera, 206, Color.FromArgb(36, 40, 54), ProTheme.AccentAmber);
            btnSnap.Click += (s, e) => { if (SnapRequested != null) SnapRequested(); };

            _btnMic = CreateMiniBtn(ProIconType.Mic, 248, Color.FromArgb(24, 48, 38), ProTheme.AccentGreen);
            _btnMic.Click += (s, e) => { if (MicToggleRequested != null) MicToggleRequested(); };

            _btnDraw = CreateMiniBtn(ProIconType.Pen, 290, Color.FromArgb(36, 40, 54), ProTheme.AccentBlue);
            _btnDraw.Click += (s, e) => { if (DrawToggleRequested != null) DrawToggleRequested(); };

            _btnZoom = CreateMiniBtn(ProIconType.Zoom, 332, Color.FromArgb(36, 40, 54), Color.FromArgb(200, 204, 216));
            _btnZoom.Click += (s, e) => { if (ZoomToggleRequested != null) ZoomToggleRequested(); };

            this.Controls.AddRange(new Control[] { dot, _lblTime, btnStop, _btnPause, btnSnap, _btnMic, _btnDraw, _btnZoom });
        }

        private ProButton CreateMiniBtn(ProIconType icon, int x, Color bg, Color iconCol)
        {
            return new ProButton
            {
                Text = "",
                Icon = icon,
                Location = new Point(x, 7),
                Size = new Size(36, 34),
                NormalColor = bg,
                HoverColor = ControlPaint.Light(bg, 0.12f),
                IconColor = iconCol,
                CornerRadius = 7
            };
        }

        private void DragHud(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(this.Handle, 0xA1, 0x2, 0);
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE (never steals focus or flashes desktop!)
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { NativeMethods.SetWindowDisplayAffinity(this.Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE); } catch (Exception logEx) { AppLog.Error(logEx); }
        }

        public void ShowHud()
        {
            Rectangle scr = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point((scr.Width - this.Width) / 2, 14);
            this.Opacity = 0.94;
            if (!this.Visible) this.Show();
        }

        public void HideHudSmoothly()
        {
            // Move off-screen with 0 opacity instead of Hide() so Windows 11 DWM never flashes/refreshes the desktop!
            this.Opacity = 0;
            this.Location = new Point(-3000, -3000);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Color.FromArgb(62, 68, 90), 1f))
                e.Graphics.DrawRectangle(p, 0, 0, this.Width - 1, this.Height - 1);
        }

        public void UpdateState(string timeText, bool paused, bool micEnabled)
        {
            _lblTime.Text = timeText;
            if (_isPaused != paused)
            {
                _isPaused = paused;
                _btnPause.Icon = paused ? ProIconType.Play : ProIconType.Pause;
                _btnPause.Invalidate();
                this.Invalidate(true);
            }
            if (_micOn != micEnabled)
            {
                _micOn = micEnabled;
                _btnMic.Icon = micEnabled ? ProIconType.Mic : ProIconType.MicOff;
                _btnMic.IconColor = micEnabled ? ProTheme.AccentGreen : Color.FromArgb(140, 146, 165);
                _btnMic.NormalColor = micEnabled ? Color.FromArgb(24, 48, 38) : Color.FromArgb(36, 40, 54);
                _btnMic.Invalidate();
            }
        }

        public void UpdateZoomState(bool isZoomed)
        {
            _isZoomed = isZoomed;
            _btnZoom.NormalColor = isZoomed ? Color.FromArgb(56, 44, 20) : Color.FromArgb(36, 40, 54);
            _btnZoom.IconColor = isZoomed ? ProTheme.AccentAmber : Color.FromArgb(200, 204, 216);
            _btnZoom.Invalidate();
        }
    }

    // =========================================================================
    // 3. LIVE SCREEN DRAWING / ANNOTATION OVERLAY (Visible in Video! Toggle F9)
    // =========================================================================
    public class ScreenDrawOverlayForm : Form
    {
        private class Stroke
        {
            public List<Point> Points = new List<Point>();
            public Color Color;
            public float Width;
        }

        private readonly List<Stroke> _strokes = new List<Stroke>();
        private Stroke _currentStroke;
        private Color _activeColor = Color.FromArgb(239, 68, 68);
        private float _penWidth = 4f;
        private Panel _toolBar;

        public ScreenDrawOverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.Bounds = Screen.PrimaryScreen.Bounds;
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.DoubleBuffered = true;
            this.BackColor = Color.FromArgb(1, 2, 3);
            this.TransparencyKey = Color.FromArgb(1, 2, 3);
            this.Cursor = Cursors.Cross;
            this.KeyPreview = true;

            BuildDrawToolbar();
        }

        private void BuildDrawToolbar()
        {
            _toolBar = new Panel
            {
                Size = new Size(340, 44),
                Location = new Point((this.Width - 340) / 2, this.Height - 92),
                BackColor = Color.FromArgb(22, 24, 34),
                Cursor = Cursors.Default
            };

            AddColorDot(14, Color.FromArgb(239, 68, 68));   // Red
            AddColorDot(48, Color.FromArgb(250, 204, 21));  // Yellow
            AddColorDot(82, Color.FromArgb(59, 130, 246));  // Blue
            AddColorDot(116, Color.FromArgb(34, 197, 94));  // Green
            AddColorDot(150, Color.White);                  // White

            Button btnClear = new Button
            {
                Text = "Temizle",
                Location = new Point(192, 8),
                Size = new Size(68, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(38, 42, 58),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClear.FlatAppearance.BorderSize = 0;
            btnClear.Click += (s, e) => { _strokes.Clear(); this.Invalidate(); };

            Button btnDone = new Button
            {
                Text = "Çık (ESC)",
                Location = new Point(266, 8),
                Size = new Size(64, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = ProTheme.AccentRed,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDone.FlatAppearance.BorderSize = 0;
            btnDone.Click += (s, e) => this.Hide();

            _toolBar.Controls.AddRange(new Control[] { btnClear, btnDone });
            this.Controls.Add(_toolBar);
        }

        private void AddColorDot(int x, Color col)
        {
            Button b = new Button
            {
                Location = new Point(x, 10),
                Size = new Size(24, 24),
                BackColor = col,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.White;
            b.FlatAppearance.BorderSize = 1;
            b.Click += (s, e) => _activeColor = col;
            _toolBar.Controls.Add(b);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.F9)
                this.Hide();
            else if (e.Control && e.KeyCode == Keys.Z && _strokes.Count > 0)
            {
                _strokes.RemoveAt(_strokes.Count - 1);
                this.Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _currentStroke = new Stroke { Color = _activeColor, Width = _penWidth };
                _currentStroke.Points.Add(e.Location);
                _strokes.Add(_currentStroke);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_currentStroke != null && e.Button == MouseButtons.Left)
            {
                _currentStroke.Points.Add(e.Location);
                this.Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _currentStroke = null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            foreach (Stroke st in _strokes)
            {
                if (st.Points.Count < 2) continue;
                using (Pen pen = new Pen(st.Color, st.Width))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, st.Points.ToArray());
                }
            }
        }
    }

    // =========================================================================
    // 4. ON-SCREEN FLOATING KEY CAST OVERLAY (Excluded from capture!)
    // =========================================================================
    public class KeyCastOverlayForm : Form
    {
        private string _text = "";
        private bool _isCombo = false;
        private DateTime _pressTime = DateTime.MinValue;
        private System.Windows.Forms.Timer _fadeTimer;

        public KeyCastOverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.BackColor = Color.FromArgb(14, 16, 22);
            this.TransparencyKey = Color.FromArgb(14, 16, 22);
            this.DoubleBuffered = true;
            this.Size = new Size(540, 68);

            Rectangle scr = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point((scr.Width - this.Width) / 2, scr.Bottom - 85);

            _fadeTimer = new System.Windows.Forms.Timer { Interval = 30 };
            _fadeTimer.Tick += (s, e) =>
            {
                if (string.IsNullOrEmpty(_text)) return;
                double ageMs = (DateTime.UtcNow - _pressTime).TotalMilliseconds;
                if (ageMs > 2000)
                {
                    _text = "";
                    this.Invalidate();
                }
                else
                {
                    this.Invalidate();
                }
            };
            _fadeTimer.Start();

            KeyCastEngine.KeyPressed += OnGlobalKeyPressed;
        }

        private void OnGlobalKeyPressed(string text, bool isCombo)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (this.IsDisposed) return;
                    _text = text;
                    _isCombo = isCombo;
                    _pressTime = DateTime.UtcNow;
                    this.Invalidate();
                });
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000020; // WS_EX_TRANSPARENT (Click-through)
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { NativeMethods.SetWindowDisplayAffinity(this.Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE); } catch (Exception logEx) { AppLog.Error(logEx); }
        }

        public void ShowOverlay()
        {
            Rectangle scr = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point((scr.Width - this.Width) / 2, scr.Bottom - 85);
            if (!this.Visible) this.Show();
        }

        public void HideOverlay()
        {
            this.Hide();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (string.IsNullOrEmpty(_text)) return;

            double ageMs = (DateTime.UtcNow - _pressTime).TotalMilliseconds;
            if (ageMs >= 2000) return;

            float alpha = ageMs < 1400 ? 1.0f : (float)(1.0 - (ageMs - 1400) / 600.0);
            if (alpha <= 0.02f) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            using (Font f = new Font("Segoe UI", 13.5f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(_text, f);
                int pillW = Math.Max(70, (int)sz.Width + 36);
                int pillH = (int)sz.Height + 14;
                int px = (this.Width - pillW) / 2;
                int py = (this.Height - pillH) / 2;

                Rectangle r = new Rectangle(px, py, pillW, pillH);
                using (GraphicsPath path = ProTheme.CreateRoundedRect(r, 9))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb((int)(alpha * 230), 20, 24, 34)))
                using (Pen border = new Pen(_isCombo ? Color.FromArgb((int)(alpha * 240), 59, 130, 246) : Color.FromArgb((int)(alpha * 210), 245, 158, 11), 1.8f))
                using (SolidBrush fg = new SolidBrush(Color.FromArgb((int)(alpha * 255), 255, 255, 255)))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                    g.DrawString(_text, f, fg, new RectangleF(px, py, pillW, pillH), sf);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                KeyCastEngine.KeyPressed -= OnGlobalKeyPressed;
                if (_fadeTimer != null) { _fadeTimer.Stop(); _fadeTimer.Dispose(); }
            }
            base.Dispose(disposing);
        }
    }
}
