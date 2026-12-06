using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("BandiRec Studio PRO Kurulum")]
[assembly: AssemblyDescription("BandiRec Studio PRO Kurulum Sihirbazı")]
[assembly: AssemblyCompany("BandiRec Studio")]
[assembly: AssemblyProduct("BandiRec Studio PRO")]
[assembly: AssemblyCopyright("Copyright © 2026 BandiRec Studio")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace BandiRecSetup
{
    public class SetupForm : Form
    {
        private bool _isUninstallMode;
        private int _step = 0; // 0: Welcome, 1: Dir, 2: Tasks, 3: Installing, 4: Finish
        private string _installDir;

        // Top Banner (for standard wizard pages)
        private Panel _pnlTopBanner;
        private Label _lblBannerTitle;
        private Label _lblBannerSub;
        private PictureBox _picBannerIcon;

        // Left Sidebar (for Welcome & Finish pages)
        private Panel _pnlLeftBanner;

        // Content stage
        private Panel _pnlStage;
        private Panel _pageWelcome;
        private Panel _pageDir;
        private Panel _pageTasks;
        private Panel _pageProgress;
        private Panel _pageFinish;
        private Panel _pageUninstall;

        // Dir page controls
        private TextBox _txtDir;
        private Button _btnBrowse;
        private Label _lblSpaceRequired;
        private Label _lblSpaceAvailable;

        // Tasks page controls
        private CheckBox _chkDesktop;
        private CheckBox _chkStartMenu;

        // Progress controls
        private Label _lblStatusMain;
        private ProgressBar _progressBar;
        private Label _lblStatusSub;

        // Finish page controls
        private CheckBox _chkLaunchApp;

        // Uninstall controls
        private CheckBox _chkRemoveSettings;

        // Footer & Nav Buttons
        private Panel _pnlFooter;
        private Button _btnBack;
        private Button _btnNext;
        private Button _btnCancel;

        private Icon _appIcon;
        private Image _bannerLogo;

        public SetupForm(bool uninstallMode)
        {
            _isUninstallMode = uninstallMode;
            _installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "BandiRec Studio"
            );

            LoadAppAssets();
            InitializeUI();
            ShowStep(_isUninstallMode ? 10 : 0);
        }

        private void LoadAppAssets()
        {
            try
            {
                _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            // Create a sleek studio logo for sidebar banner
            try
            {
                Bitmap bmp = new Bitmap(164, 314);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    // Deep studio gradient background
                    using (LinearGradientBrush lgb = new LinearGradientBrush(
                        new Point(0, 0), new Point(0, bmp.Height),
                        Color.FromArgb(20, 24, 36), Color.FromArgb(12, 14, 22)))
                    {
                        g.FillRectangle(lgb, 0, 0, bmp.Width, bmp.Height);
                    }

                    // Decorative studio recording emblem
                    int cx = bmp.Width / 2;
                    int cy = 90;

                    using (SolidBrush aura = new SolidBrush(Color.FromArgb(24, 229, 57, 70)))
                        g.FillEllipse(aura, cx - 44, cy - 44, 88, 88);

                    using (Pen ring = new Pen(Color.FromArgb(229, 57, 70), 4f))
                        g.DrawEllipse(ring, cx - 28, cy - 28, 56, 56);

                    using (SolidBrush dot = new SolidBrush(Color.FromArgb(245, 65, 80)))
                        g.FillEllipse(dot, cx - 14, cy - 14, 28, 28);

                    using (SolidBrush shine = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                        g.FillEllipse(shine, cx - 8, cy - 10, 7, 7);

                    // Text
                    using (Font f1 = new Font("Segoe UI", 12f, FontStyle.Bold))
                    using (Font f2 = new Font("Segoe UI", 8.2f, FontStyle.Bold))
                    using (SolidBrush w = new SolidBrush(Color.White))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(59, 130, 246)))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                    {
                        g.DrawString("BandiRec", f1, w, cx, 150, sf);
                        g.DrawString("STUDIO PRO v1.2", f2, b, cx, 174, sf);
                    }

                    // Bottom info
                    using (Font f3 = new Font("Segoe UI", 7.8f))
                    using (SolidBrush m = new SolidBrush(Color.FromArgb(120, 130, 150)))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                    {
                        g.DrawString("GPU H.264 Kayıt\n44.1 kHz Stereo Ses\nLoom Tarzı Büyüteç", f3, m, cx, bmp.Height - 70, sf);
                    }
                }
                _bannerLogo = bmp;
            }
            catch { }
        }

        private void InitializeUI()
        {
            this.Text = _isUninstallMode ? "BandiRec Studio PRO Kaldırma" : "BandiRec Studio PRO Kurulumu";
            if (_appIcon != null) this.Icon = _appIcon;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(502, 362);
            this.BackColor = SystemColors.Control;
            this.Font = new Font("Segoe UI", 9f);

            // =================================================================
            // 1. TOP BANNER (Height: 58px, White background, Inno Setup Standard)
            // =================================================================
            _pnlTopBanner = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(this.ClientSize.Width, 58),
                BackColor = Color.White
            };
            _pnlTopBanner.Paint += (s, e) =>
            {
                using (Pen p = new Pen(Color.FromArgb(215, 215, 215), 1f))
                    e.Graphics.DrawLine(p, 0, _pnlTopBanner.Height - 1, _pnlTopBanner.Width, _pnlTopBanner.Height - 1);
            };

            _lblBannerTitle = new Label
            {
                Text = "Hedef Dizini Seçin",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.Black,
                Location = new Point(16, 10),
                AutoSize = true
            };
            _lblBannerSub = new Label
            {
                Text = "BandiRec Studio uygulamasını nereye kurmak istiyorsunuz?",
                Font = new Font("Segoe UI", 8.25f),
                ForeColor = Color.FromArgb(60, 60, 60),
                Location = new Point(28, 28),
                Size = new Size(410, 24)
            };
            _picBannerIcon = new PictureBox
            {
                Location = new Point(this.ClientSize.Width - 48, 10),
                Size = new Size(36, 36),
                SizeMode = PictureBoxSizeMode.CenterImage
            };
            if (_appIcon != null)
            {
                try { _picBannerIcon.Image = new Icon(_appIcon, new Size(32, 32)).ToBitmap(); }
                catch { _picBannerIcon.Image = _appIcon.ToBitmap(); }
            }
            _pnlTopBanner.Controls.AddRange(new Control[] { _lblBannerTitle, _lblBannerSub, _picBannerIcon });

            // =================================================================
            // 2. LEFT SIDEBAR BANNER (Width: 164px, For Welcome & Finish Pages)
            // =================================================================
            _pnlLeftBanner = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(164, this.ClientSize.Height - 46),
                BackColor = Color.FromArgb(20, 24, 36)
            };
            _pnlLeftBanner.Paint += (s, e) =>
            {
                if (_bannerLogo != null) e.Graphics.DrawImage(_bannerLogo, 0, 0);
                using (Pen p = new Pen(Color.FromArgb(215, 215, 215), 1f))
                    e.Graphics.DrawLine(p, _pnlLeftBanner.Width - 1, 0, _pnlLeftBanner.Width - 1, _pnlLeftBanner.Height);
            };

            // =================================================================
            // 3. MAIN CONTENT STAGE
            // =================================================================
            _pnlStage = new Panel
            {
                Location = new Point(0, 58),
                Size = new Size(this.ClientSize.Width, this.ClientSize.Height - 58 - 46),
                BackColor = SystemColors.Control
            };

            _pageWelcome   = BuildWelcomePage();
            _pageDir       = BuildDirPage();
            _pageTasks     = BuildTasksPage();
            _pageProgress  = BuildProgressPage();
            _pageFinish    = BuildFinishPage();
            _pageUninstall = BuildUninstallPage();

            _pnlStage.Controls.AddRange(new Control[] { _pageDir, _pageTasks, _pageProgress, _pageUninstall });

            // =================================================================
            // 4. FOOTER & NAVIGATION BUTTONS (Height: 46px)
            // =================================================================
            _pnlFooter = new Panel
            {
                Location = new Point(0, this.ClientSize.Height - 46),
                Size = new Size(this.ClientSize.Width, 46),
                BackColor = SystemColors.Control
            };
            _pnlFooter.Paint += (s, e) =>
            {
                using (Pen p = new Pen(Color.FromArgb(215, 215, 215), 1f))
                    e.Graphics.DrawLine(p, 0, 0, _pnlFooter.Width, 0);
            };

            Label lblAppVer = new Label
            {
                Text = "BandiRec Studio PRO 1.2",
                Font = new Font("Segoe UI", 8.25f),
                ForeColor = SystemColors.GrayText,
                Location = new Point(14, 15),
                AutoSize = true
            };

            _btnBack = CreateStdButton("< Geri", this.ClientSize.Width - 248, 10);
            _btnBack.Click += (s, e) => { if (_step > 0) ShowStep(_step - 1); };

            _btnNext = CreateStdButton("İleri >", this.ClientSize.Width - 166, 10);
            _btnNext.Click += OnNextClick;

            _btnCancel = CreateStdButton("İptal", this.ClientSize.Width - 84, 10);
            _btnCancel.Click += (s, e) => this.Close();

            _pnlFooter.Controls.AddRange(new Control[] { lblAppVer, _btnBack, _btnNext, _btnCancel });

            this.Controls.AddRange(new Control[] { _pnlLeftBanner, _pageWelcome, _pageFinish, _pnlTopBanner, _pnlStage, _pnlFooter });
        }

        private Button CreateStdButton(string text, int x, int y)
        {
            return new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(76, 25),
                FlatStyle = FlatStyle.System,
                UseVisualStyleBackColor = true,
                Font = new Font("Segoe UI", 9f)
            };
        }

        // =====================================================================
        // PAGE 0: HOŞ GELDİNİZ (Welcome - Wizard Style with Left Banner)
        // =====================================================================
        private Panel BuildWelcomePage()
        {
            Panel p = new Panel
            {
                Location = new Point(164, 0),
                Size = new Size(this.ClientSize.Width - 164, this.ClientSize.Height - 46),
                BackColor = Color.White,
                Visible = false
            };

            p.Controls.Add(new Label
            {
                Text = "BandiRec Studio PRO Kurulum\nSihirbazına Hoş Geldiniz",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.Black,
                Location = new Point(20, 20),
                Size = new Size(300, 52)
            });

            p.Controls.Add(new Label
            {
                Text = "Bu sihirbaz, BandiRec Studio PRO v1.2 uygulamasını bilgisayarınıza kuracaktır.\r\n\r\n" +
                       "BandiRec Studio PRO; ekran, ses ve webcam görüntülerinizi donanım hızlandırmalı MP4 formatında ultra akıcı olarak kaydetmenizi sağlar.\r\n\r\n" +
                       "Kuruluma devam etmeden önce diğer çalışan uygulamaları kapatmanız önerilir.\r\n\r\n" +
                       "Devam etmek için İleri düğmesine tıklayın.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(40, 40, 40),
                Location = new Point(22, 86),
                Size = new Size(296, 180)
            });

            return p;
        }

        // =====================================================================
        // PAGE 1: HEDEF DİZİNİ SEÇİN (Destination Folder - Saltanat Mt2 / Inno Setup Style)
        // =====================================================================
        private Panel BuildDirPage()
        {
            Panel p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Control,
                Visible = false
            };

            p.Controls.Add(new Label
            {
                Text = "Kurulum programı BandiRec Studio uygulamasını aşağıdaki klasöre kuracaktır.\r\n\r\n" +
                       "Devam etmek için İleri düğmesini tıklayın. Başka bir klasör seçmek için Gözat düğmesini tıklayın.",
                Location = new Point(24, 18),
                Size = new Size(454, 44),
                ForeColor = SystemColors.ControlText
            });

            GroupBox grp = new GroupBox
            {
                Text = "Hedef Dizin",
                Location = new Point(24, 76),
                Size = new Size(454, 70),
                ForeColor = SystemColors.ControlText
            };

            _txtDir = new TextBox
            {
                Text = _installDir,
                Location = new Point(14, 28),
                Size = new Size(336, 23)
            };
            _txtDir.TextChanged += (s, e) => UpdateDiskSpaceInfo();

            _btnBrowse = new Button
            {
                Text = "Gözat...",
                Location = new Point(360, 26),
                Size = new Size(80, 26),
                FlatStyle = FlatStyle.System,
                UseVisualStyleBackColor = true
            };
            _btnBrowse.Click += (s, e) =>
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.Description = "BandiRec Studio uygulamasının kurulacağı dizini seçin:";
                    fbd.SelectedPath = _txtDir.Text;
                    if (fbd.ShowDialog() == DialogResult.OK)
                    {
                        _txtDir.Text = fbd.SelectedPath;
                    }
                }
            };

            grp.Controls.AddRange(new Control[] { _txtDir, _btnBrowse });

            _lblSpaceRequired = new Label
            {
                Text = "Gereken boş alan: 1,5 MB",
                Location = new Point(24, 166),
                AutoSize = true,
                ForeColor = SystemColors.ControlText
            };

            _lblSpaceAvailable = new Label
            {
                Text = "Kullanılabilir boş alan: Hesaplanıyor...",
                Location = new Point(24, 188),
                AutoSize = true,
                ForeColor = SystemColors.ControlText
            };

            p.Controls.AddRange(new Control[] { grp, _lblSpaceRequired, _lblSpaceAvailable });
            UpdateDiskSpaceInfo();

            return p;
        }

        private void UpdateDiskSpaceInfo()
        {
            try
            {
                string path = string.IsNullOrEmpty(_txtDir.Text) ? _installDir : _txtDir.Text;
                string root = Path.GetPathRoot(path);
                if (!string.IsNullOrEmpty(root))
                {
                    DriveInfo di = new DriveInfo(root);
                    double freeGb = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    _lblSpaceAvailable.Text = string.Format("Kullanılabilir boş alan: {0:F1} GB ({1})", freeGb, root.TrimEnd('\\'));
                    return;
                }
            }
            catch { }
            _lblSpaceAvailable.Text = "Kullanılabilir boş alan: Bilgi alınamadı";
        }

        // =====================================================================
        // PAGE 2: EK GÖREVLER (Select Additional Tasks)
        // =====================================================================
        private Panel BuildTasksPage()
        {
            Panel p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Control,
                Visible = false
            };

            p.Controls.Add(new Label
            {
                Text = "BandiRec Studio kurulurken yapılmasını istediğiniz ek görevleri seçip İleri düğmesini tıklayın:",
                Location = new Point(24, 18),
                Size = new Size(454, 34),
                ForeColor = SystemColors.ControlText
            });

            GroupBox grp = new GroupBox
            {
                Text = "Ek kısayollar:",
                Location = new Point(24, 60),
                Size = new Size(454, 96),
                ForeColor = SystemColors.ControlText
            };

            _chkDesktop = new CheckBox
            {
                Text = "Masaüstü simgesi oluştur",
                Checked = true,
                Location = new Point(18, 28),
                AutoSize = true,
                ForeColor = SystemColors.ControlText
            };

            _chkStartMenu = new CheckBox
            {
                Text = "Başlat Menüsü ve Windows aramasına ekle",
                Checked = true,
                Location = new Point(18, 58),
                AutoSize = true,
                ForeColor = SystemColors.ControlText
            };

            grp.Controls.AddRange(new Control[] { _chkDesktop, _chkStartMenu });
            p.Controls.Add(grp);

            return p;
        }

        // =====================================================================
        // PAGE 3: KURULUYOR (Installing Progress)
        // =====================================================================
        private Panel BuildProgressPage()
        {
            Panel p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Control,
                Visible = false
            };

            _lblStatusMain = new Label
            {
                Text = "Dosyalar kopyalanıyor...",
                Location = new Point(24, 46),
                AutoSize = true,
                ForeColor = SystemColors.ControlText
            };

            _progressBar = new ProgressBar
            {
                Location = new Point(24, 72),
                Size = new Size(454, 22),
                Style = ProgressBarStyle.Continuous,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            _lblStatusSub = new Label
            {
                Text = "BandiRec.exe...",
                Location = new Point(24, 104),
                Size = new Size(454, 20),
                ForeColor = SystemColors.GrayText
            };

            p.Controls.AddRange(new Control[] { _lblStatusMain, _progressBar, _lblStatusSub });
            return p;
        }

        // =====================================================================
        // PAGE 4: BİTTİ (Finish - Wizard Style with Left Banner)
        // =====================================================================
        private Panel BuildFinishPage()
        {
            Panel p = new Panel
            {
                Location = new Point(164, 0),
                Size = new Size(this.ClientSize.Width - 164, this.ClientSize.Height - 46),
                BackColor = Color.White,
                Visible = false
            };

            p.Controls.Add(new Label
            {
                Text = "BandiRec Studio PRO Kurulum\nSihirbazı Tamamlandı",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.Black,
                Location = new Point(20, 20),
                Size = new Size(300, 52)
            });

            p.Controls.Add(new Label
            {
                Text = "BandiRec Studio PRO uygulamasının kurulumu bilgisayarınızda başarıyla tamamlandı.\r\n\r\n" +
                       "Uygulamayı, masaüstünüze eklenen simgeden veya Başlat Menüsünden dilediğiniz zaman başlatabilirsiniz.\r\n\r\n" +
                       "Kurulum sihirbazından çıkmak için Bitti düğmesine tıklayın.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(40, 40, 40),
                Location = new Point(22, 86),
                Size = new Size(296, 120)
            });

            _chkLaunchApp = new CheckBox
            {
                Text = "BandiRec Studio PRO uygulamasını çalıştır",
                Checked = true,
                Location = new Point(22, 222),
                AutoSize = true,
                ForeColor = Color.Black
            };
            p.Controls.Add(_chkLaunchApp);

            return p;
        }

        // =====================================================================
        // UNINSTALL MODE PAGE
        // =====================================================================
        private Panel BuildUninstallPage()
        {
            Panel p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Control,
                Visible = false
            };

            p.Controls.Add(new Label
            {
                Text = "BandiRec Studio PRO uygulamasını ve tüm bileşenlerini bilgisayarınızdan kaldırmak istediğinize emin misiniz?",
                Location = new Point(24, 24),
                Size = new Size(454, 40),
                ForeColor = SystemColors.ControlText
            });

            _chkRemoveSettings = new CheckBox
            {
                Text = "Kullanıcı ayarlarını da sil (settings.ini)",
                Checked = false,
                Location = new Point(26, 80),
                AutoSize = true,
                ForeColor = SystemColors.ControlText
            };

            p.Controls.Add(_chkRemoveSettings);
            return p;
        }

        // =====================================================================
        // NAVIGATION & STEP LOGIC
        // =====================================================================
        private void ShowStep(int step)
        {
            _step = step;

            // Welcome and Finish pages use the Left Sidebar layout (White content, no top banner)
            bool isWizardSideLayout = (step == 0 || step == 4);

            _pnlLeftBanner.Visible = isWizardSideLayout;
            _pnlTopBanner.Visible = !isWizardSideLayout;
            _pnlStage.Visible = !isWizardSideLayout;

            _pageWelcome.Visible   = (step == 0);
            _pageDir.Visible       = (step == 1);
            _pageTasks.Visible     = (step == 2);
            _pageProgress.Visible  = (step == 3);
            _pageFinish.Visible    = (step == 4);
            _pageUninstall.Visible = (step == 10);

            if (step == 0)
            {
                _btnBack.Enabled = false;
                _btnNext.Enabled = true;
                _btnNext.Text = "İleri >";
                _btnCancel.Enabled = true;
            }
            else if (step == 1)
            {
                _lblBannerTitle.Text = "Hedef Dizini Seçin";
                _lblBannerSub.Text = "BandiRec Studio PRO uygulamasını nereye kurmak istiyorsunuz?";
                _btnBack.Enabled = true;
                _btnNext.Enabled = true;
                _btnNext.Text = "İleri >";
                _btnCancel.Enabled = true;
            }
            else if (step == 2)
            {
                _lblBannerTitle.Text = "Ek Görevleri Seçin";
                _lblBannerSub.Text = "Hangi ek görevlerin yapılmasını istiyorsunuz?";
                _btnBack.Enabled = true;
                _btnNext.Enabled = true;
                _btnNext.Text = "Kur";
                _btnCancel.Enabled = true;
            }
            else if (step == 3)
            {
                _lblBannerTitle.Text = "Kuruluyor";
                _lblBannerSub.Text = "Lütfen BandiRec Studio PRO bilgisayarınıza kurulurken bekleyin.";
                _btnBack.Enabled = false;
                _btnNext.Enabled = false;
                _btnCancel.Enabled = false;
            }
            else if (step == 4)
            {
                _btnBack.Visible = false;
                _btnCancel.Visible = false;
                _btnNext.Enabled = true;
                _btnNext.Text = "Bitti";
                this.AcceptButton = _btnNext;
            }
            else if (step == 10) // Uninstall confirmation
            {
                _lblBannerTitle.Text = "BandiRec Studio PRO Kaldırma";
                _lblBannerSub.Text = "Uygulama bilgisayarınızdan kaldırılacak.";
                _btnBack.Visible = false;
                _btnNext.Text = "Kaldır";
                _btnCancel.Text = "İptal";
            }
        }

        private void OnNextClick(object sender, EventArgs e)
        {
            if (_step == 0)
            {
                ShowStep(1);
            }
            else if (_step == 1)
            {
                if (string.IsNullOrEmpty(_txtDir.Text.Trim()))
                {
                    MessageBox.Show("Lütfen geçerli bir kurulum klasörü belirtin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _installDir = _txtDir.Text.Trim();
                ShowStep(2);
            }
            else if (_step == 2)
            {
                ShowStep(3);
                RunInstall();
            }
            else if (_step == 4)
            {
                if (!_isUninstallMode && _chkLaunchApp != null && _chkLaunchApp.Checked)
                {
                    string exePath = Path.Combine(_installDir, "BandiRec.exe");
                    if (File.Exists(exePath))
                    {
                        try { Process.Start(exePath); } catch { }
                    }
                }
                this.Close();
            }
            else if (_step == 10)
            {
                ShowStep(3);
                RunUninstall();
            }
        }

        private void ReportProgress(int pct, string statusMain, string statusSub)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (this.IsDisposed) return;
                    if (!string.IsNullOrEmpty(statusMain)) _lblStatusMain.Text = statusMain;
                    if (!string.IsNullOrEmpty(statusSub)) _lblStatusSub.Text = statusSub;
                    _progressBar.Value = Math.Max(0, Math.Min(100, pct));
                });
            }
            catch { }
        }

        // =====================================================================
        // INSTALL EXECUTION
        // =====================================================================
        private void RunInstall()
        {
            string targetDir = _installDir.Trim();
            bool createDesk = _chkDesktop.Checked;
            bool createStart = _chkStartMenu.Checked;

            Thread t = new Thread(() =>
            {
                try
                {
                    ReportProgress(15, "Önceki işlemler denetleniyor...", "Çalışan BandiRec işlemleri kontrol ediliyor...");
                    foreach (Process p in Process.GetProcessesByName("BandiRec"))
                    {
                        try { p.Kill(); p.WaitForExit(1500); } catch { }
                    }
                    Thread.Sleep(200);

                    ReportProgress(35, "Klasörler oluşturuluyor...", targetDir);
                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                    Thread.Sleep(150);

                    string destExe = Path.Combine(targetDir, "BandiRec.exe");
                    string destIco = Path.Combine(targetDir, "BandiRec.ico");
                    string destUninst = Path.Combine(targetDir, "Uninstall.exe");

                    ReportProgress(60, "Dosyalar kopyalanıyor...", "BandiRec.exe...");
                    ExtractEmbeddedResource("BandiRec.exe", destExe);
                    ExtractEmbeddedResource("BandiRec.ico", destIco);
                    File.Copy(Application.ExecutablePath, destUninst, true);
                    Thread.Sleep(250);

                    ReportProgress(80, "Kısayollar oluşturuluyor...", "Masaüstü ve Başlat Menüsü...");
                    if (createDesk)
                    {
                        string deskLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "BandiRec Studio.lnk");
                        CreateShortcut(deskLnk, destExe, destIco, "BandiRec Studio PRO - Ekran & Ses Kaydedici");
                    }

                    if (createStart)
                    {
                        string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BandiRec Studio");
                        if (!Directory.Exists(startDir)) Directory.CreateDirectory(startDir);
                        CreateShortcut(Path.Combine(startDir, "BandiRec Studio.lnk"), destExe, destIco, "BandiRec Studio PRO");
                        CreateShortcut(Path.Combine(startDir, "BandiRec Studio Kaldır.lnk"), destUninst, destIco, "BandiRec Studio PRO Kaldır", "--uninstall");
                    }
                    Thread.Sleep(200);

                    ReportProgress(95, "Kayıt defteri güncelleniyor...", "Uygulamalar ve Özellikler girdisi...");
                    RegisterUninstaller(targetDir, destExe, destIco, destUninst);
                    Thread.Sleep(250);

                    ReportProgress(100, "Tamamlandı!", "");
                    Thread.Sleep(300);

                    this.Invoke((MethodInvoker)delegate { ShowStep(4); });
                }
                catch (Exception ex)
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        MessageBox.Show("Kurulum sırasında bir hata oluştu:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        ShowStep(1);
                    });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        // =====================================================================
        // UNINSTALL EXECUTION
        // =====================================================================
        private void RunUninstall()
        {
            bool removeSettings = _chkRemoveSettings != null && _chkRemoveSettings.Checked;
            Thread t = new Thread(() =>
            {
                try
                {
                    ReportProgress(20, "İşlemler kapatılıyor...", "BandiRec kapatılıyor...");
                    foreach (Process p in Process.GetProcessesByName("BandiRec"))
                    {
                        try { p.Kill(); p.WaitForExit(1500); } catch { }
                    }

                    string dir = Path.GetDirectoryName(Application.ExecutablePath);
                    ReportProgress(45, "Kısayollar siliniyor...", "Masaüstü ve Başlat Menüsü kısayolları...");
                    string deskLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "BandiRec Studio.lnk");
                    if (File.Exists(deskLnk)) File.Delete(deskLnk);

                    string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BandiRec Studio");
                    if (Directory.Exists(startDir)) Directory.Delete(startDir, true);

                    ReportProgress(70, "Kayıt defteri temizleniyor...", "Kaldırma kaydı siliniyor...");
                    try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BandiRecStudio", false); } catch { }

                    if (removeSettings)
                    {
                        string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BandiRec Studio");
                        if (Directory.Exists(cfgDir)) Directory.Delete(cfgDir, true);
                    }

                    ReportProgress(90, "Dosyalar siliniyor...", "Program dosyaları kaldırılıyor...");
                    string exeFile = Path.Combine(dir, "BandiRec.exe");
                    string icoFile = Path.Combine(dir, "BandiRec.ico");
                    if (File.Exists(exeFile)) File.Delete(exeFile);
                    if (File.Exists(icoFile)) File.Delete(icoFile);

                    ReportProgress(100, "Tamamlandı!", "");
                    Thread.Sleep(300);

                    this.Invoke((MethodInvoker)delegate
                    {
                        MessageBox.Show("BandiRec Studio PRO bilgisayarınızdan başarıyla kaldırıldı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        this.Close();
                    });
                }
                catch (Exception ex)
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        MessageBox.Show("Kaldırma sırasında bir hata oluştu:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        ShowStep(10);
                    });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void ExtractEmbeddedResource(string resourceName, string outputPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null) throw new Exception("Gömülü kaynak bulunamadı: " + resourceName);
                using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
                    stream.CopyTo(fs);
            }
        }

        private void CreateShortcut(string shortcutPath, string targetExe, string iconPath, string description, string args = "")
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = targetExe;
                shortcut.WorkingDirectory = Path.GetDirectoryName(targetExe);
                shortcut.IconLocation = iconPath + ",0";
                shortcut.Description = description;
                if (!string.IsNullOrEmpty(args)) shortcut.Arguments = args;
                shortcut.Save();
            }
            catch { }
        }

        private void RegisterUninstaller(string installDir, string exePath, string icoPath, string uninstPath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BandiRecStudio"))
                {
                    if (key != null)
                    {
                        key.SetValue("DisplayName", "BandiRec Studio PRO");
                        key.SetValue("DisplayVersion", "1.2.0");
                        key.SetValue("Publisher", "BandiRec Studio");
                        key.SetValue("InstallLocation", installDir);
                        key.SetValue("DisplayIcon", icoPath);
                        key.SetValue("UninstallString", "\"" + uninstPath + "\" --uninstall");
                        key.SetValue("EstimatedSize", 1450, RegistryValueKind.DWord);
                        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_appIcon != null) { _appIcon.Dispose(); _appIcon = null; }
                if (_bannerLogo != null) { _bannerLogo.Dispose(); _bannerLogo = null; }
            }
            base.Dispose(disposing);
        }
    }

    public static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool uninstall = args != null && args.Length > 0 && args[0].Equals("--uninstall", StringComparison.OrdinalIgnoreCase);
            Application.Run(new SetupForm(uninstall));
        }
    }
}
