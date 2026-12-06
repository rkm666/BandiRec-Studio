using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BandiRec
{
    public enum ProIconType
    {
        None,
        Monitor,
        Region,
        Record,
        Stop,
        Pause,
        Play,
        Camera,
        Mic,
        MicOff,
        Speaker,
        SpeakerOff,
        Webcam,
        Folder,
        Home,
        Sliders,
        Image,
        Film,
        Cursor,
        Eye,
        EyeOff,
        Moon,
        Sun,
        Pen,
        Clock,
        Zoom,
        Keyboard,
        Settings,
        Search,
        Trash,
        Refresh,
        ChevronDown,
        Minimize,
        Maximize,
        Restore,
        Close,
        Disk,
        Chip,
        Check,
        Window,
        Info,
        OpenExternal,
        Grid,
        Video
    }

    public static class ProTheme
    {
        public static bool IsDarkMode = true;

        public static Color BgWindow     = Color.FromArgb(14, 15, 20);
        public static Color BgTitleBar   = Color.FromArgb(19, 21, 28);
        public static Color BgSidebar    = Color.FromArgb(18, 20, 27);
        public static Color BgCard       = Color.FromArgb(24, 26, 35);
        public static Color BgCardHover  = Color.FromArgb(31, 34, 46);
        public static Color BgInput      = Color.FromArgb(16, 18, 24);
        public static Color BorderSubtle = Color.FromArgb(39, 43, 58);
        public static Color BorderLight  = Color.FromArgb(56, 62, 84);

        public static Color AccentRed      = Color.FromArgb(229, 57, 70);
        public static Color AccentRedHover = Color.FromArgb(244, 74, 87);
        public static Color AccentBlue     = Color.FromArgb(59, 130, 246);
        public static Color AccentBlueHover= Color.FromArgb(80, 148, 255);
        public static Color AccentGreen    = Color.FromArgb(34, 197, 94);
        public static Color AccentAmber    = Color.FromArgb(245, 158, 11);

        public static Color TextPrimary   = Color.FromArgb(241, 243, 248);
        public static Color TextSecondary = Color.FromArgb(148, 155, 174);
        public static Color TextDim       = Color.FromArgb(95, 102, 122);

        // Seçili / vurgulu yüzeyler için yumuşak tonlar (SetTheme içinde hesaplanır)
        public static Color AccentBlueSoft  = Color.FromArgb(28, 44, 78);
        public static Color AccentRedSoft   = Color.FromArgb(62, 26, 32);
        public static Color AccentGreenSoft = Color.FromArgb(22, 52, 38);
        public static Color PreviewBg       = Color.FromArgb(10, 11, 14);

        public static void SetTheme(bool darkMode)
        {
            IsDarkMode = darkMode;
            if (darkMode)
            {
                BgWindow     = Color.FromArgb(16, 17, 21);
                BgTitleBar   = Color.FromArgb(16, 17, 21);
                BgSidebar    = Color.FromArgb(20, 21, 26);
                BgCard       = Color.FromArgb(25, 26, 32);
                BgCardHover  = Color.FromArgb(34, 36, 44);
                BgInput      = Color.FromArgb(20, 21, 26);
                BorderSubtle = Color.FromArgb(38, 40, 49);
                BorderLight  = Color.FromArgb(58, 61, 73);
                TextPrimary  = Color.FromArgb(236, 238, 243);
                TextSecondary= Color.FromArgb(152, 157, 171);
                TextDim      = Color.FromArgb(102, 107, 121);
                PreviewBg    = Color.FromArgb(10, 11, 14);
            }
            else
            {
                BgWindow     = Color.FromArgb(245, 246, 249);
                BgTitleBar   = Color.FromArgb(245, 246, 249);
                BgSidebar    = Color.FromArgb(237, 239, 243);
                BgCard       = Color.FromArgb(255, 255, 255);
                BgCardHover  = Color.FromArgb(235, 238, 244);
                BgInput      = Color.FromArgb(248, 249, 251);
                BorderSubtle = Color.FromArgb(221, 224, 231);
                BorderLight  = Color.FromArgb(196, 201, 211);
                TextPrimary  = Color.FromArgb(22, 24, 30);
                TextSecondary= Color.FromArgb(90, 97, 112);
                TextDim      = Color.FromArgb(138, 144, 157);
                PreviewBg    = Color.FromArgb(30, 32, 38);
            }
            AccentBlueSoft  = Blend(BgCard, AccentBlue, darkMode ? 0.22f : 0.13f);
            AccentRedSoft   = Blend(BgCard, AccentRed, darkMode ? 0.22f : 0.12f);
            AccentGreenSoft = Blend(BgCard, AccentGreen, darkMode ? 0.20f : 0.14f);
        }

        public static Color Blend(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void DrawVectorIcon(Graphics g, ProIconType icon, Rectangle bounds, Color color)
        {
            if (icon == ProIconType.None) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            string glyph = null;
            switch (icon)
            {
                case ProIconType.Monitor:    glyph = "\uE7F4"; break;
                case ProIconType.Region:     glyph = "\uE7A8"; break;
                case ProIconType.Record:     glyph = "\uEA3B"; break;
                case ProIconType.Stop:       glyph = "\uE71A"; break;
                case ProIconType.Pause:      glyph = "\uE769"; break;
                case ProIconType.Play:       glyph = "\uE768"; break;
                case ProIconType.Camera:     glyph = "\uE722"; break;
                case ProIconType.Mic:        glyph = "\uE720"; break;
                case ProIconType.MicOff:     glyph = "\uEC54"; break;
                case ProIconType.Speaker:    glyph = "\uE767"; break;
                case ProIconType.SpeakerOff: glyph = "\uE74F"; break;
                case ProIconType.Webcam:     glyph = "\uE714"; break;
                case ProIconType.Folder:     glyph = "\uF12B"; break;
                case ProIconType.Home:       glyph = "\uE80F"; break;
                case ProIconType.Sliders:    glyph = "\uE9E9"; break;
                case ProIconType.Image:      glyph = "\uEB9F"; break;
                case ProIconType.Film:       glyph = "\uE8B2"; break;
                case ProIconType.Cursor:     glyph = "\uE7C9"; break;
                case ProIconType.Eye:        glyph = "\uE7B3"; break;
                case ProIconType.EyeOff:     glyph = "\uED1A"; break;
                case ProIconType.Moon:       glyph = "\uE708"; break;
                case ProIconType.Sun:        glyph = "\uE706"; break;
                case ProIconType.Pen:        glyph = "\uEE56"; break;
                case ProIconType.Clock:      glyph = "\uE823"; break;
                case ProIconType.Zoom:       glyph = "\uE71E"; break;
                case ProIconType.Keyboard:   glyph = "\uE765"; break;
                case ProIconType.Settings:   glyph = "\uE713"; break;
                case ProIconType.Search:     glyph = "\uE721"; break;
                case ProIconType.Trash:      glyph = "\uE74D"; break;
                case ProIconType.Refresh:    glyph = "\uE72C"; break;
                case ProIconType.ChevronDown:glyph = "\uE70D"; break;
                case ProIconType.Minimize:   glyph = "\uE921"; break;
                case ProIconType.Maximize:   glyph = "\uE922"; break;
                case ProIconType.Restore:    glyph = "\uE923"; break;
                case ProIconType.Close:      glyph = "\uE8BB"; break;
                case ProIconType.Disk:       glyph = "\uEDA2"; break;
                case ProIconType.Chip:       glyph = "\uE950"; break;
                case ProIconType.Check:      glyph = "\uE73E"; break;
                case ProIconType.Window:     glyph = "\uE737"; break;
                case ProIconType.Info:       glyph = "\uE946"; break;
                case ProIconType.OpenExternal: glyph = "\uE8A7"; break;
                case ProIconType.Grid:       glyph = "\uF0E2"; break;
                case ProIconType.Video:      glyph = "\uE714"; break;
            }

            if (glyph != null)
            {
                float fontSize = Math.Max(10f, bounds.Height * 0.72f);
                using (Font f = new Font("Segoe MDL2 Assets", fontSize, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush br = new SolidBrush(color))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(glyph, f, br, new RectangleF(bounds.X - 1, bounds.Y, bounds.Width + 2, bounds.Height + 1), sf);
                }
            }
        }
    }

    public class ProButton : Control
    {
        public ProIconType Icon { get; set; }
        public int CornerRadius { get; set; }
        public Color NormalColor { get; set; }
        public Color HoverColor { get; set; }
        public Color ActiveBorderColor { get; set; }
        public Color IconColor { get; set; }
        public bool IsSelected { get; set; }
        public bool LeftAligned { get; set; }

        private bool _isHovered = false;
        private bool _isPressed = false;

        public ProButton()
        {
            this.SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.BackColor = Color.Transparent;
            this.Cursor = Cursors.Hand;
            this.CornerRadius = 8;
            this.NormalColor = ProTheme.BgCard;
            this.HoverColor = ProTheme.BgCardHover;
            this.ActiveBorderColor = Color.Transparent;
            this.ForeColor = ProTheme.TextPrimary;
            this.IconColor = ProTheme.TextPrimary;
            this.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            this.Size = new Size(140, 40);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; this.Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; _isPressed = false; this.Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _isPressed = true; this.Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _isPressed = false; this.Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            Color disabledBg = ProTheme.IsDarkMode ? Color.FromArgb(26, 28, 36) : Color.FromArgb(230, 234, 240);
            Color fill = !this.Enabled
                ? disabledBg
                : (_isPressed ? ControlPaint.Dark(NormalColor, 0.06f) : (_isHovered ? HoverColor : NormalColor));

            using (GraphicsPath path = ProTheme.CreateRoundedRect(rect, CornerRadius))
            using (SolidBrush br = new SolidBrush(fill))
            {
                g.FillPath(br, path);

                Color border = IsSelected
                    ? (ActiveBorderColor != Color.Transparent ? ActiveBorderColor : ProTheme.AccentBlue)
                    : (_isHovered ? ProTheme.BorderLight : ProTheme.BorderSubtle);

                if (NormalColor == ProTheme.AccentRed || NormalColor == ProTheme.AccentBlue)
                    border = Color.FromArgb(60, 255, 255, 255);

                using (Pen pen = new Pen(border, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            if (LeftAligned && IsSelected)
            {
                using (SolidBrush accent = new SolidBrush(ProTheme.AccentBlue))
                    g.FillRectangle(accent, 2, 9, 3, this.Height - 18);
            }

            Color contentColor = !this.Enabled ? ProTheme.TextDim : this.ForeColor;
            Color icColor = !this.Enabled ? ProTheme.TextDim : (IconColor == Color.Empty ? contentColor : IconColor);

            int iconSize = 18;
            SizeF textSize = g.MeasureString(this.Text, this.Font);

            if (LeftAligned)
            {
                int ix = 16;
                int iy = (this.Height - iconSize) / 2;
                if (Icon != ProIconType.None)
                {
                    ProTheme.DrawVectorIcon(g, Icon, new Rectangle(ix, iy, iconSize, iconSize), icColor);
                    ix += iconSize + 11;
                }
                using (SolidBrush tb = new SolidBrush(contentColor))
                    g.DrawString(this.Text, this.Font, tb, ix, (this.Height - textSize.Height) / 2f);
            }
            else
            {
                float totalW = textSize.Width + (Icon != ProIconType.None ? iconSize + (string.IsNullOrEmpty(this.Text) ? 0 : 8) : 0);
                float startX = (this.Width - totalW) / 2f;

                if (Icon != ProIconType.None)
                {
                    ProTheme.DrawVectorIcon(g, Icon, new Rectangle((int)startX, (this.Height - iconSize) / 2, iconSize, iconSize), icColor);
                    startX += iconSize + 8;
                }
                if (!string.IsNullOrEmpty(this.Text))
                {
                    using (SolidBrush tb = new SolidBrush(contentColor))
                        g.DrawString(this.Text, this.Font, tb, startX, (this.Height - textSize.Height) / 2f);
                }
            }
        }
    }

    public class ProCard : Panel
    {
        public int CornerRadius { get; set; }
        public Color CardColor { get; set; }
        public bool UseCustomColor { get; set; }

        public ProCard()
        {
            this.DoubleBuffered = true;
            this.CornerRadius = 10;
            this.CardColor = ProTheme.BgCard;
            this.UseCustomColor = false;
            this.BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            Color bg = UseCustomColor ? CardColor : ProTheme.BgCard;
            using (GraphicsPath path = ProTheme.CreateRoundedRect(rect, CornerRadius))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(ProTheme.BorderSubtle, 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }
        }
    }

    public class ProToggleSwitch : Control
    {
        private bool _checked = false;
        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    this.Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public Color ActiveColor { get; set; }
        public event EventHandler CheckedChanged;

        public ProToggleSwitch()
        {
            this.SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.BackColor = Color.Transparent;
            this.Cursor = Cursors.Hand;
            this.Size = new Size(44, 24);
            this.ActiveColor = ProTheme.AccentBlue;
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); this.Checked = !this.Checked; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            Color offCol = ProTheme.IsDarkMode ? Color.FromArgb(46, 51, 68) : Color.FromArgb(200, 208, 220);
            Color trackCol = _checked ? ActiveColor : offCol;

            using (GraphicsPath path = ProTheme.CreateRoundedRect(track, track.Height / 2))
            using (SolidBrush br = new SolidBrush(trackCol))
                g.FillPath(br, path);

            int knobSize = this.Height - 8;
            int knobX = _checked ? (this.Width - knobSize - 5) : 4;
            using (SolidBrush kb = new SolidBrush(Color.White))
                g.FillEllipse(kb, knobX, 4, knobSize, knobSize);
        }
    }

    public class StudioVuMeter : Control
    {
        private float _level = 0f;
        public float Level
        {
            get { return _level; }
            set
            {
                float clamped = Math.Max(0f, Math.Min(1f, value));
                if (Math.Abs(_level - clamped) > 0.01f)
                {
                    _level = clamped;
                    this.Invalidate();
                }
            }
        }

        public bool IsMuted { get; set; }

        public StudioVuMeter()
        {
            this.SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.Size = new Size(260, 10);
            this.BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int segments = 28;
            int gap = 2;
            float segW = (this.Width - (segments - 1) * gap) / (float)segments;
            int activeSegments = IsMuted ? 0 : (int)Math.Round(_level * segments);
            Color emptyCol = ProTheme.IsDarkMode ? Color.FromArgb(34, 38, 52) : Color.FromArgb(224, 230, 238);

            for (int i = 0; i < segments; i++)
            {
                float x = i * (segW + gap);
                Color segColor;
                if (i < activeSegments)
                {
                    float ratio = i / (float)segments;
                    if (ratio < 0.65f) segColor = ProTheme.AccentGreen;
                    else if (ratio < 0.85f) segColor = ProTheme.AccentAmber;
                    else segColor = ProTheme.AccentRed;
                }
                else segColor = emptyCol;

                using (SolidBrush br = new SolidBrush(segColor))
                    g.FillRectangle(br, x, 0, Math.Max(2f, segW), this.Height);
            }
        }
    }

    // =========================================================================
    // MODERN STUDIO VOLUME SLIDER (0% - 200%)
    // =========================================================================
    public class ProSlider : Control
    {
        private int _value = 100;
        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(Minimum, Math.Min(Maximum, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    this.Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        public int Minimum { get; set; }
        public int Maximum { get; set; }
        public Color FillColor { get; set; }
        public event EventHandler ValueChanged;
        private bool _dragging = false;

        public ProSlider()
        {
            this.SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.BackColor = Color.Transparent;
            this.Cursor = Cursors.Hand;
            this.Minimum = 0;
            this.Maximum = 100;
            this.FillColor = ProTheme.AccentBlue;
            this.Size = new Size(165, 18);
        }

        private void UpdateValueFromX(int mouseX)
        {
            int pad = 7;
            int usable = Math.Max(1, this.Width - pad * 2);
            float pct = Math.Max(0f, Math.Min(1f, (mouseX - pad) / (float)usable));
            this.Value = Minimum + (int)Math.Round(pct * (Maximum - Minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { _dragging = true; UpdateValueFromX(e.X); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) UpdateValueFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int pad = 7;
            int trackY = this.Height / 2 - 2;
            int trackW = this.Width - pad * 2;
            float pct = (Maximum > Minimum) ? (float)(_value - Minimum) / (Maximum - Minimum) : 0f;
            int fillW = (int)(trackW * pct);

            Color trackBg = ProTheme.IsDarkMode ? Color.FromArgb(40, 44, 60) : Color.FromArgb(210, 218, 230);
            using (GraphicsPath bgPath = ProTheme.CreateRoundedRect(new Rectangle(pad, trackY, trackW, 4), 2))
            using (SolidBrush brBg = new SolidBrush(trackBg))
                g.FillPath(brBg, bgPath);

            if (fillW > 1)
            {
                using (GraphicsPath fgPath = ProTheme.CreateRoundedRect(new Rectangle(pad, trackY, fillW, 4), 2))
                using (SolidBrush brFg = new SolidBrush(FillColor))
                    g.FillPath(brFg, fgPath);
            }

            int knobX = pad + fillW - 6;
            int knobY = this.Height / 2 - 6;
            using (SolidBrush kb = new SolidBrush(Color.White))
            using (Pen kp = new Pen(FillColor, 2f))
            {
                g.FillEllipse(kb, knobX, knobY, 12, 12);
                g.DrawEllipse(kp, knobX, knobY, 12, 12);
            }
        }
    }
}
