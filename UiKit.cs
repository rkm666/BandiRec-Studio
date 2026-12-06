using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BandiRec
{
    // =========================================================================
    // BandiRec arayüz kiti: tamamen kendi çizdiğimiz, temaya uyan kontroller.
    // Hepsi renklerini çizim anında ProTheme'den okur; tema değişince
    // arayüz baştan kurulduğu için ayrıca renk güncellemesi gerekmez.
    // =========================================================================
    public static class Ui
    {
        public static readonly float Scale;
        static Ui()
        {
            float s = 1f;
            try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) s = g.DpiX / 96f; } catch { }
            Scale = Math.Max(1f, s);
        }

        public static int D(int px) { return (int)Math.Round(px * Scale); }

        public static Font Font(float pt) { return new Font("Segoe UI", pt, FontStyle.Regular); }
        public static Font Semi(float pt) { return new Font("Segoe UI Semibold", pt, FontStyle.Regular); }
        public static Font Bold(float pt) { return new Font("Segoe UI", pt, FontStyle.Bold); }
        public static Font Mono(float pt) { return new Font("Consolas", pt, FontStyle.Regular); }

        public static void Prep(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.Half;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color fill)
        {
            using (GraphicsPath p = ProTheme.CreateRoundedRect(r, radius))
            using (SolidBrush b = new SolidBrush(fill))
                g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, Rectangle r, int radius, Color stroke)
        {
            using (GraphicsPath p = ProTheme.CreateRoundedRect(r, radius))
            using (Pen pen = new Pen(stroke, 1f))
                g.DrawPath(pen, p);
        }

        // Tek satır, taşarsa "..." ile kısaltılmış metin
        public static void Text(Graphics g, string text, Font f, Color c, Rectangle r, ContentAlignment align)
        {
            // NoPadding: MeasureWidth ile aynı ölçü (rozetler kırpılmasın)
            TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            switch (align)
            {
                case ContentAlignment.MiddleLeft: flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.Left; break;
                case ContentAlignment.MiddleCenter: flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter; break;
                case ContentAlignment.MiddleRight: flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.Right; break;
                case ContentAlignment.TopLeft: flags |= TextFormatFlags.Top | TextFormatFlags.Left; break;
                case ContentAlignment.BottomLeft: flags |= TextFormatFlags.Bottom | TextFormatFlags.Left; break;
                default: flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.Left; break;
            }
            TextRenderer.DrawText(g, text ?? "", f, r, c, flags);
        }

        public static int MeasureWidth(string text, Font f)
        {
            return TextRenderer.MeasureText(text ?? "", f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        }

        public static ContextMenuStrip NewMenu(Font font)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new ProMenuRenderer();
            m.Font = font;
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;
            m.Padding = new Padding(2, 4, 2, 4);
            return m;
        }
    }

    // ---- Temalı menü (sağ tık, açılır listeler, tepsi menüsü) ----
    public class ProMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return ProTheme.BgCard; } }
        public override Color MenuBorder { get { return ProTheme.BorderLight; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return ProTheme.BgCardHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return ProTheme.BgCardHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return ProTheme.BgCardHover; } }
        public override Color MenuItemPressedGradientBegin { get { return ProTheme.BgCardHover; } }
        public override Color MenuItemPressedGradientEnd { get { return ProTheme.BgCardHover; } }
        public override Color ImageMarginGradientBegin { get { return ProTheme.BgCard; } }
        public override Color ImageMarginGradientMiddle { get { return ProTheme.BgCard; } }
        public override Color ImageMarginGradientEnd { get { return ProTheme.BgCard; } }
        public override Color CheckBackground { get { return Color.Transparent; } }
        public override Color CheckSelectedBackground { get { return Color.Transparent; } }
        public override Color CheckPressedBackground { get { return Color.Transparent; } }
        public override Color SeparatorDark { get { return ProTheme.BorderSubtle; } }
        public override Color SeparatorLight { get { return ProTheme.BorderSubtle; } }
    }

    public class ProMenuRenderer : ToolStripProfessionalRenderer
    {
        public ProMenuRenderer() : base(new ProMenuColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? ProTheme.TextPrimary : ProTheme.TextDim;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            ProTheme.DrawVectorIcon(e.Graphics, ProIconType.Check, new Rectangle(r.X, r.Y + 1, r.Width, r.Height), ProTheme.AccentBlue);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = ProTheme.TextSecondary;
            base.OnRenderArrow(e);
        }
    }

    // ---- Temel: hover/press takibi yapan, çift tamponlu kontrol ----
    public abstract class ProControlBase : Control
    {
        protected bool Hovered;
        protected bool Pressed;

        protected ProControlBase()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Font = Ui.Font(9f);
            ForeColor = ProTheme.TextPrimary;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; Pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Pressed = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    }

    // ---- Açılır liste (yerel ComboBox yerine; koyu temada beyaz kutu yok) ----
    public class ProDropdown : ProControlBase
    {
        public readonly List<string> Items = new List<string>();
        private int _selected = -1;
        public ProIconType Icon { get; set; }
        public string EmptyText { get; set; }
        public event EventHandler SelectedIndexChanged;
        /// <summary>Menü açılmadan hemen önce: öğeleri tazelemek için.</summary>
        public event EventHandler DropDownOpening;

        public ProDropdown()
        {
            Size = new Size(Ui.D(180), Ui.D(32));
            Cursor = Cursors.Hand;
            EmptyText = "";
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = (value >= -1 && value < Items.Count) ? value : -1;
                if (v == _selected) return;
                _selected = v;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>Olay tetiklemeden seçimi değiştirir (senkronizasyon için).</summary>
        public void SetSilently(int index)
        {
            _selected = (index >= -1 && index < Items.Count) ? index : -1;
            Invalidate();
        }

        public string SelectedText { get { return _selected >= 0 && _selected < Items.Count ? Items[_selected] : null; } }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            if (DropDownOpening != null) DropDownOpening(this, EventArgs.Empty);
            if (Items.Count == 0) return;

            ContextMenuStrip menu = Ui.NewMenu(Font);
            for (int i = 0; i < Items.Count; i++)
            {
                int idx = i;
                ToolStripMenuItem it = new ToolStripMenuItem(Items[i]);
                it.Checked = (i == _selected);
                it.Click += (s, a) => SelectedIndex = idx;
                menu.Items.Add(it);
            }
            menu.MinimumSize = new Size(Width, 0);
            menu.Closed += (s, a) => BeginInvoke((MethodInvoker)delegate { menu.Dispose(); });
            menu.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Ui.FillRound(g, r, Ui.D(6), Enabled && Hovered ? ProTheme.BgCardHover : ProTheme.BgInput);
            Ui.StrokeRound(g, r, Ui.D(6), Hovered && Enabled ? ProTheme.BorderLight : ProTheme.BorderSubtle);

            int x = Ui.D(10);
            if (Icon != ProIconType.None)
            {
                int isz = Ui.D(15);
                ProTheme.DrawVectorIcon(g, Icon, new Rectangle(x, (Height - isz) / 2, isz, isz), ProTheme.TextSecondary);
                x += isz + Ui.D(8);
            }
            int chevW = Ui.D(26);
            string txt = SelectedText ?? EmptyText;
            Color tc = !Enabled ? ProTheme.TextDim : (SelectedText != null ? ProTheme.TextPrimary : ProTheme.TextSecondary);
            Ui.Text(g, txt, Font, tc, new Rectangle(x, 0, Width - x - chevW, Height), ContentAlignment.MiddleLeft);
            int csz = Ui.D(10);
            ProTheme.DrawVectorIcon(g, ProIconType.ChevronDown, new Rectangle(Width - chevW + (chevW - csz) / 2 - Ui.D(2), (Height - csz) / 2, csz, csz), ProTheme.TextSecondary);
        }
    }

    // ---- Segmentli seçici (Ekran | Bölge | Pencere gibi) ----
    public class ProSegmented : ProControlBase
    {
        private readonly List<string> _texts = new List<string>();
        private readonly List<ProIconType> _icons = new List<ProIconType>();
        private int _selected;
        private int _hoverIdx = -1;
        public event EventHandler SelectedIndexChanged;
        /// <summary>Seçili olana tekrar tıklansa bile tetiklenir.</summary>
        public event Action<int> SegmentClicked;

        public ProSegmented()
        {
            Size = new Size(Ui.D(300), Ui.D(34));
            Cursor = Cursors.Hand;
        }

        public void Add(string text, ProIconType icon) { _texts.Add(text); _icons.Add(icon); Invalidate(); }
        public int Count { get { return _texts.Count; } }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                if (value == _selected || value < 0 || value >= _texts.Count) return;
                _selected = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public void SetSilently(int index) { if (index >= 0 && index < _texts.Count) { _selected = index; Invalidate(); } }

        private Rectangle SegRect(int i)
        {
            int pad = Ui.D(3);
            int w = (Width - pad * 2) / Math.Max(1, _texts.Count);
            return new Rectangle(pad + i * w, pad, w, Height - pad * 2 - 1);
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < _texts.Count; i++) if (SegRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != _hoverIdx) { _hoverIdx = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverIdx = -1; base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            int h = HitTest(e.Location);
            if (h < 0) return;
            if (SegmentClicked != null) SegmentClicked(h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Ui.FillRound(g, r, Ui.D(8), ProTheme.BgInput);
            Ui.StrokeRound(g, r, Ui.D(8), ProTheme.BorderSubtle);

            for (int i = 0; i < _texts.Count; i++)
            {
                Rectangle s = SegRect(i);
                bool sel = i == _selected;
                if (sel)
                {
                    Ui.FillRound(g, s, Ui.D(6), ProTheme.AccentBlueSoft);
                    Ui.StrokeRound(g, s, Ui.D(6), ProTheme.Blend(ProTheme.AccentBlueSoft, ProTheme.AccentBlue, 0.45f));
                }
                else if (i == _hoverIdx && Enabled)
                {
                    Ui.FillRound(g, s, Ui.D(6), ProTheme.BgCardHover);
                }

                Color c = !Enabled ? ProTheme.TextDim : (sel ? (ProTheme.IsDarkMode ? Color.FromArgb(150, 190, 255) : ProTheme.AccentBlue) : ProTheme.TextSecondary);
                int isz = Ui.D(15);
                int tw = Ui.MeasureWidth(_texts[i], Font);
                bool hasIcon = _icons[i] != ProIconType.None;
                int total = tw + (hasIcon ? isz + Ui.D(7) : 0);
                int x = s.X + (s.Width - total) / 2;
                if (hasIcon)
                {
                    ProTheme.DrawVectorIcon(g, _icons[i], new Rectangle(x, s.Y + (s.Height - isz) / 2, isz, isz), c);
                    x += isz + Ui.D(7);
                }
                Ui.Text(g, _texts[i], Font, c, new Rectangle(x, s.Y, s.Right - x, s.Height), ContentAlignment.MiddleLeft);
            }
        }
    }

    // ---- Açılıp kapanan çip (önizleme altındaki efekt anahtarları) ----
    public class ProChip : ProControlBase
    {
        private bool _checked;
        public ProIconType Icon { get; set; }
        public Color ActiveColor { get; set; }
        public string Hint { get; set; }
        public event EventHandler CheckedChanged;

        public ProChip()
        {
            Height = Ui.D(30);
            Cursor = Cursors.Hand;
            ActiveColor = ProTheme.AccentBlue;
        }

        public bool Checked
        {
            get { return _checked; }
            set { if (_checked == value) return; _checked = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        public void SetSilently(bool v) { if (_checked != v) { _checked = v; Invalidate(); } }

        public void AutoFit()
        {
            string label = Text + (string.IsNullOrEmpty(Hint) ? "" : "  " + Hint);
            Width = Ui.D(12) + Ui.D(15) + Ui.D(7) + Ui.MeasureWidth(label, Font) + Ui.D(14);
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) Checked = !Checked; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Height / 2;
            Color fg;
            if (_checked)
            {
                Ui.FillRound(g, r, rad, ProTheme.Blend(ProTheme.BgCard, ActiveColor, ProTheme.IsDarkMode ? 0.20f : 0.13f));
                Ui.StrokeRound(g, r, rad, ProTheme.Blend(ProTheme.BgCard, ActiveColor, 0.55f));
                fg = ProTheme.IsDarkMode ? ProTheme.Blend(ActiveColor, Color.White, 0.35f) : ProTheme.Blend(ActiveColor, Color.Black, 0.25f);
            }
            else
            {
                Ui.FillRound(g, r, rad, Hovered ? ProTheme.BgCardHover : ProTheme.BgCard);
                Ui.StrokeRound(g, r, rad, ProTheme.BorderSubtle);
                fg = ProTheme.TextSecondary;
            }
            int isz = Ui.D(15);
            int x = Ui.D(12);
            ProTheme.DrawVectorIcon(g, Icon, new Rectangle(x, (Height - isz) / 2, isz, isz), fg);
            x += isz + Ui.D(7);
            Ui.Text(g, Text, Font, fg, new Rectangle(x, 0, Width - x, Height), ContentAlignment.MiddleLeft);
            if (!string.IsNullOrEmpty(Hint))
            {
                int tw = Ui.MeasureWidth(Text + "  ", Font);
                Ui.Text(g, Hint, Font, ProTheme.TextDim, new Rectangle(x + tw, 0, Width - x - tw, Height), ContentAlignment.MiddleLeft);
            }
        }
    }

    // ---- Sol gezinme çubuğu öğesi (ikon üstte, yazı altta) ----
    public class ProNavItem : ProControlBase
    {
        private bool _selected;
        public ProIconType Icon { get; set; }
        public bool Selected { get { return _selected; } set { _selected = value; Invalidate(); } }

        public ProNavItem()
        {
            Size = new Size(Ui.D(60), Ui.D(56));
            Cursor = Cursors.Hand;
            Font = Ui.Font(8f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (_selected) Ui.FillRound(g, r, Ui.D(8), ProTheme.AccentBlueSoft);
            else if (Hovered) Ui.FillRound(g, r, Ui.D(8), ProTheme.BgCardHover);

            Color c = _selected ? (ProTheme.IsDarkMode ? Color.FromArgb(150, 190, 255) : ProTheme.AccentBlue) : ProTheme.TextSecondary;
            int isz = Ui.D(20);
            ProTheme.DrawVectorIcon(g, Icon, new Rectangle((Width - isz) / 2, Ui.D(9), isz, isz), c);
            Ui.Text(g, Text, Font, c, new Rectangle(0, Ui.D(32), Width, Ui.D(18)), ContentAlignment.MiddleCenter);
        }
    }

    // ---- Liste öğesi (ayarlar sol menüsü): ikon + yazı, seçiliyken vurgulu ----
    public class ProListItem : ProControlBase
    {
        private bool _selected;
        public ProIconType Icon { get; set; }
        public bool Selected { get { return _selected; } set { _selected = value; Invalidate(); } }

        public ProListItem()
        {
            Size = new Size(Ui.D(186), Ui.D(38));
            Cursor = Cursors.Hand;
            Font = Ui.Font(9.4f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (_selected) Ui.FillRound(g, r, Ui.D(6), ProTheme.AccentBlueSoft);
            else if (Hovered) Ui.FillRound(g, r, Ui.D(6), ProTheme.BgCardHover);
            if (_selected)
                using (SolidBrush b = new SolidBrush(ProTheme.AccentBlue))
                    g.FillRectangle(b, 0, Ui.D(10), Ui.D(3), Height - Ui.D(20));

            Color c = _selected ? ProTheme.TextPrimary : ProTheme.TextSecondary;
            Color ic = _selected ? ProTheme.AccentBlue : ProTheme.TextSecondary;
            int isz = Ui.D(16);
            ProTheme.DrawVectorIcon(g, Icon, new Rectangle(Ui.D(14), (Height - isz) / 2, isz, isz), ic);
            Ui.Text(g, Text, Font, c, new Rectangle(Ui.D(14) + isz + Ui.D(12), 0, Width, Height), ContentAlignment.MiddleLeft);
        }
    }

    // ---- Yalnız ikonlu, zemin göstermeyen buton (başlık çubuğu, araçlar) ----
    public class ProIconButton : ProControlBase
    {
        public ProIconType Icon { get; set; }
        public bool DangerHover { get; set; }
        public int IconSize { get; set; }
        public Color IconColor { get; set; }

        public ProIconButton()
        {
            Size = new Size(Ui.D(34), Ui.D(30));
            Cursor = Cursors.Hand;
            IconSize = Ui.D(14);
            IconColor = Color.Empty;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            Color c = IconColor == Color.Empty ? ProTheme.TextSecondary : IconColor;
            if (Hovered && Enabled)
            {
                if (DangerHover) { g.Clear(ProTheme.AccentRed); c = Color.White; }
                else { Ui.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), Ui.D(6), ProTheme.BgCardHover); c = ProTheme.TextPrimary; }
            }
            if (!Enabled) c = ProTheme.TextDim;
            ProTheme.DrawVectorIcon(g, Icon, new Rectangle((Width - IconSize) / 2, (Height - IconSize) / 2, IconSize, IconSize), c);
        }
    }

    // ---- Dikey yığın paneli: çocukları alt alta, tam genişlikte dizer (kaydırmalı) ----
    public class ProStack : Panel
    {
        public int Spacing { get; set; }
        private bool _inLayout;

        public ProStack()
        {
            AutoScroll = true;
            DoubleBuffered = true;
            Spacing = 0;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            if (_inLayout) return;
            _inLayout = true;
            try
            {
                int y = Padding.Top;
                int w = ClientSize.Width - Padding.Horizontal;
                foreach (Control c in Controls)
                {
                    if (!c.Visible) continue;
                    c.SetBounds(Padding.Left, AutoScrollPosition.Y + y, w, c.Height);
                    y += c.Height + Spacing;
                }
                AutoScrollMinSize = new Size(0, y + Padding.Bottom);
            }
            finally { _inLayout = false; }
            base.OnLayout(levent);
        }

        protected override void OnResize(EventArgs eventargs) { base.OnResize(eventargs); PerformLayout(); }
    }

    // ---- Bölüm başlığı ----
    public class ProSectionTitle : Control
    {
        public string Subtitle { get; set; }

        public ProSectionTitle(string title, string subtitle)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Text = title;
            Subtitle = subtitle;
            Height = string.IsNullOrEmpty(subtitle) ? Ui.D(40) : Ui.D(60);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            using (Font f = Ui.Semi(13f))
                Ui.Text(g, Text, f, ProTheme.TextPrimary, new Rectangle(0, Ui.D(4), Width, Ui.D(28)), ContentAlignment.MiddleLeft);
            if (!string.IsNullOrEmpty(Subtitle))
                using (Font f = Ui.Font(9f))
                    Ui.Text(g, Subtitle, f, ProTheme.TextSecondary, new Rectangle(0, Ui.D(32), Width, Ui.D(20)), ContentAlignment.MiddleLeft);
        }
    }

    // ---- Küçük gri grup başlığı ("SES", "ÇIKTI") ----
    public class ProCaption : Control
    {
        public ProCaption(string text)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Text = text;
            Height = Ui.D(26);
            Font = Ui.Semi(8.2f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Prep(e.Graphics);
            Ui.Text(e.Graphics, Text.ToUpper(new System.Globalization.CultureInfo("tr-TR")), Font, ProTheme.TextDim, new Rectangle(0, 0, Width, Height), ContentAlignment.MiddleLeft);
        }
    }

    // ---- Ayar satırı: solda başlık + açıklama, sağda kontrol ----
    public class ProSettingRow : Panel
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public Control Editor { get; private set; }
        public bool ShowDivider { get; set; }

        public ProSettingRow(string title, string description, Control editor)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Title = title;
            Description = description;
            ShowDivider = true;
            Height = string.IsNullOrEmpty(description) ? Ui.D(52) : Ui.D(64);
            Editor = editor;
            if (editor != null) Controls.Add(editor);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (Editor != null)
                Editor.Location = new Point(Width - Editor.Width - Ui.D(2), (Height - Editor.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            int right = Editor != null ? Editor.Left - Ui.D(16) : Width;
            bool hasDesc = !string.IsNullOrEmpty(Description);
            using (Font ft = Ui.Font(9.6f))
                Ui.Text(g, Title, ft, ProTheme.TextPrimary,
                    new Rectangle(0, hasDesc ? Ui.D(12) : 0, right, hasDesc ? Ui.D(22) : Height), ContentAlignment.MiddleLeft);
            if (hasDesc)
                using (Font fd = Ui.Font(8.6f))
                    Ui.Text(g, Description, fd, ProTheme.TextSecondary, new Rectangle(0, Ui.D(34), right, Ui.D(20)), ContentAlignment.MiddleLeft);
            if (ShowDivider)
                using (Pen p = new Pen(ProTheme.BorderSubtle))
                    g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }
    }

    // ---- Kenarlıklı metin kutusu (yer tutucu yazı destekli) ----
    public class ProTextField : Panel
    {
        public readonly TextBox Box;
        private bool _focused;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public ProTextField()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = ProTheme.BgInput,
                ForeColor = ProTheme.TextPrimary,
                Font = Ui.Font(9.2f)
            };
            Box.GotFocus += (s, e) => { _focused = true; Invalidate(); };
            Box.LostFocus += (s, e) => { _focused = false; Invalidate(); };
            Controls.Add(Box);
            Size = new Size(Ui.D(240), Ui.D(32));
            Cursor = Cursors.IBeam;
            Click += (s, e) => Box.Focus();
        }

        public string Placeholder
        {
            set
            {
                string v = value;
                Box.HandleCreated += (s, e) => SendMessage(Box.Handle, 0x1501, (IntPtr)1, v);
                if (Box.IsHandleCreated) SendMessage(Box.Handle, 0x1501, (IntPtr)1, v);
            }
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value; } }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int pad = Ui.D(10);
            Box.SetBounds(pad, (Height - Box.PreferredHeight) / 2 + 1, Width - pad * 2, Box.PreferredHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Prep(e.Graphics);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Ui.FillRound(e.Graphics, r, Ui.D(6), ProTheme.BgInput);
            Ui.StrokeRound(e.Graphics, r, Ui.D(6), _focused ? ProTheme.AccentBlue : ProTheme.BorderSubtle);
        }
    }

    // ---- Galeri kartı: küçük resim, süre rozeti, üzerine gelince eylemler ----
    public class ProGalleryCard : ProControlBase
    {
        public string FilePath { get; set; }
        public bool IsVideo { get; set; }
        public string Title { get; set; }
        public string Meta { get; set; }
        private Image _thumb;
        private string _duration;
        private int _hoverAction = -1; // 0 aç, 1 klasör, 2 sil

        public event EventHandler OpenRequested;
        public event EventHandler RevealRequested;
        public event EventHandler DeleteRequested;

        public ProGalleryCard()
        {
            Size = new Size(Ui.D(236), Ui.D(196));
            Cursor = Cursors.Hand;
            Margin = new Padding(Ui.D(6));
        }

        public Image Thumbnail { get { return _thumb; } set { _thumb = value; Invalidate(); } }
        public string Duration { get { return _duration; } set { _duration = value; Invalidate(); } }

        private Rectangle ThumbRect { get { int p = Ui.D(6); int w = Width - p * 2; return new Rectangle(p, p, w, (int)(w * 9.0 / 16.0)); } }

        private Rectangle ActionRect(int i)
        {
            Rectangle t = ThumbRect;
            int s = Ui.D(28), gap = Ui.D(4);
            return new Rectangle(t.Right - Ui.D(6) - (3 - i) * s - (2 - i) * gap, t.Y + Ui.D(6), s, s);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = -1;
            for (int i = 0; i < 3; i++) if (ActionRect(i).Contains(e.Location)) h = i;
            if (h != _hoverAction) { _hoverAction = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverAction = -1; base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (_hoverAction == 1) { if (RevealRequested != null) RevealRequested(this, EventArgs.Empty); return; }
            if (_hoverAction == 2) { if (DeleteRequested != null) DeleteRequested(this, EventArgs.Empty); return; }
            if (OpenRequested != null) OpenRequested(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Prep(g);
            Rectangle card = new Rectangle(0, 0, Width - 1, Height - 1);
            Ui.FillRound(g, card, Ui.D(10), Hovered ? ProTheme.BgCardHover : ProTheme.BgCard);
            Ui.StrokeRound(g, card, Ui.D(10), Hovered ? ProTheme.BorderLight : ProTheme.BorderSubtle);

            Rectangle t = ThumbRect;
            using (GraphicsPath clip = ProTheme.CreateRoundedRect(t, Ui.D(7)))
            {
                g.SetClip(clip);
                using (SolidBrush b = new SolidBrush(ProTheme.PreviewBg)) g.FillRectangle(b, t);
                if (_thumb != null)
                {
                    // "cover": kartı doldur, taşanı kırp
                    float sr = (float)_thumb.Width / _thumb.Height, dr = (float)t.Width / t.Height;
                    RectangleF src = sr > dr
                        ? new RectangleF((_thumb.Width - _thumb.Height * dr) / 2f, 0, _thumb.Height * dr, _thumb.Height)
                        : new RectangleF(0, (_thumb.Height - _thumb.Width / dr) / 2f, _thumb.Width, _thumb.Width / dr);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(_thumb, t, src, GraphicsUnit.Pixel);
                }
                else
                {
                    int isz = Ui.D(30);
                    ProTheme.DrawVectorIcon(g, IsVideo ? ProIconType.Film : ProIconType.Image,
                        new Rectangle(t.X + (t.Width - isz) / 2, t.Y + (t.Height - isz) / 2, isz, isz), ProTheme.TextDim);
                }
                g.ResetClip();
            }

            // Tür ve süre rozetleri
            using (Font bf = Ui.Semi(7.6f))
            {
                string typ = IsVideo ? "VİDEO" : "FOTOĞRAF";
                int bw = Ui.MeasureWidth(typ, bf) + Ui.D(12);
                Rectangle br = new Rectangle(t.X + Ui.D(6), t.Y + Ui.D(6), bw, Ui.D(18));
                Ui.FillRound(g, br, Ui.D(4), Color.FromArgb(190, 12, 13, 17));
                Ui.Text(g, typ, bf, Color.FromArgb(230, 235, 245), br, ContentAlignment.MiddleCenter);

                if (!string.IsNullOrEmpty(_duration))
                {
                    int dw = Ui.MeasureWidth(_duration, bf) + Ui.D(12);
                    Rectangle dr = new Rectangle(t.Right - dw - Ui.D(6), t.Bottom - Ui.D(24), dw, Ui.D(18));
                    Ui.FillRound(g, dr, Ui.D(4), Color.FromArgb(200, 12, 13, 17));
                    Ui.Text(g, _duration, bf, Color.White, dr, ContentAlignment.MiddleCenter);
                }
            }

            if (Hovered)
            {
                ProIconType[] icons = { IsVideo ? ProIconType.Play : ProIconType.OpenExternal, ProIconType.Folder, ProIconType.Trash };
                for (int i = 0; i < 3; i++)
                {
                    Rectangle a = ActionRect(i);
                    Color bg = _hoverAction == i ? (i == 2 ? ProTheme.AccentRed : ProTheme.AccentBlue) : Color.FromArgb(205, 14, 15, 19);
                    Ui.FillRound(g, a, Ui.D(6), bg);
                    int isz = Ui.D(13);
                    ProTheme.DrawVectorIcon(g, icons[i], new Rectangle(a.X + (a.Width - isz) / 2, a.Y + (a.Height - isz) / 2, isz, isz), Color.White);
                }
            }

            int ty = t.Bottom + Ui.D(8);
            using (Font ft = Ui.Semi(9f))
                Ui.Text(g, Title, ft, ProTheme.TextPrimary, new Rectangle(Ui.D(10), ty, Width - Ui.D(20), Ui.D(20)), ContentAlignment.MiddleLeft);
            using (Font fm = Ui.Font(8.2f))
                Ui.Text(g, Meta, fm, ProTheme.TextSecondary, new Rectangle(Ui.D(10), ty + Ui.D(20), Width - Ui.D(20), Ui.D(18)), ContentAlignment.MiddleLeft);
        }
    }
}
