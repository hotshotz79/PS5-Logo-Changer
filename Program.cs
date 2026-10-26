using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Data;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PS5_Logo_Changer
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        private SplitContainer splitContainer;
        private Button toggleButton;
        private Button iconChangeButton;
        private Button logoChangeButton;
        private Button settingsButton;
        private System.Windows.Forms.Timer animateTimer;
        private int targetWidth;
        private bool isMenuExpanded = true;
        private const int expandedWidth = 150;
        private const int collapsedWidth = 60;

        // Global App Settings
        private AppSettings settings = AppSettings.Load();

        // Logo change controls
        private Button connectButton;
        private DataGridView resultsDataGridView;
        private TextBox debugTextBox;
        private TextBox searchTextBox;
        private CheckBox missingLogoCheckBox;
        private TextBox descriptionTextBox;

        // Cached state for Logo Change panel
        private DataTable masterGameTable = new DataTable();
        private string cachedSearchText = "";
        private bool cachedMissingLogoFilter = false;
        private string cachedDebugLog = "";
        private string cachedConnectionStatus = "●  Not Connected";
        private Color cachedConnectionStatusColor = Color.FromArgb(248, 81, 73);

        // Image display / action controls
        private PictureBox logoPictureBox;
        private Button browseLogoButton;
        private Button steamGridDbButton;
        private Button updateDescriptionButton;
        private Button applyChangesButton;
        private string selectedLogoPngPath = null;  // path chosen by Browse or SteamGridDB

        // ---- Staged-upload workflow state ----
        /// <summary>Working local copy of app.db downloaded on Connect. Kept open for staged edits.</summary>
        private string localAppDbPath = null;
        /// <summary>Running count of edits made to localAppDbPath since last Apply.</summary>
        private int pendingChangesCount = 0;

        /// <summary>One queued image upload (logo PNG → PS5 remote path).</summary>
        private class PendingLogoUpload
        {
            public string ConceptName   { get; set; }
            public string LocalFilePath { get; set; }
            public string RemotePs5Path { get; set; }
        }

        /// <summary>Pending logo uploads keyed by ConceptName; overwritten if same game updated again.</summary>
        private readonly Dictionary<string, PendingLogoUpload> pendingLogoUploads =
            new Dictionary<string, PendingLogoUpload>(StringComparer.OrdinalIgnoreCase);

        public MainForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.splitContainer   = new SplitContainer();
            this.toggleButton     = new Button();
            this.logoChangeButton = new Button();
            this.iconChangeButton = new Button();
            this.settingsButton   = new Button();
            this.animateTimer     = new System.Windows.Forms.Timer();
            ((System.ComponentModel.ISupportInitialize)(this.splitContainer)).BeginInit();
            this.splitContainer.SuspendLayout();

            this.splitContainer.Dock = DockStyle.Fill;
            this.splitContainer.Location = new Point(0, 0);
            this.splitContainer.Name = "splitContainer";
            this.splitContainer.Size = new Size(800, 450);
            this.splitContainer.SplitterDistance = 0;   // Left menu hidden for now
            this.splitContainer.Panel1MinSize = 0;
            this.splitContainer.Panel2MinSize = 0;
            this.splitContainer.IsSplitterFixed = true; // Lock splitter so user can't drag it
            this.splitContainer.TabIndex = 0;

            this.splitContainer.Panel1.BackColor = Color.FromArgb(18, 22, 31);
            this.splitContainer.Panel1.Controls.Add(this.toggleButton);
            this.splitContainer.Panel1.Controls.Add(this.logoChangeButton);
            this.splitContainer.Panel1.Controls.Add(this.iconChangeButton);
            this.splitContainer.Panel1.Controls.Add(this.settingsButton);
            this.splitContainer.Panel1.Padding = new Padding(5);
            this.splitContainer.Panel1.Visible = false; // Hide left panel entirely

            this.splitContainer.Panel2.BackColor = Color.FromArgb(28, 34, 45);
            this.splitContainer.Panel2.Padding   = new Padding(10);

            this.toggleButton.Dock = DockStyle.Top;
            this.toggleButton.FlatAppearance.BorderSize = 0;
            this.toggleButton.FlatStyle = FlatStyle.Flat;
            this.toggleButton.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            this.toggleButton.ForeColor = Color.FromArgb(240, 244, 248);
            this.toggleButton.BackColor = Color.FromArgb(18, 22, 31);
            this.toggleButton.Text = "Menu Collapse";
            this.toggleButton.TextAlign = ContentAlignment.MiddleCenter;
            this.toggleButton.Height = 40;
            this.toggleButton.Click += new EventHandler(this.ToggleButton_Click);

            this.logoChangeButton.Dock = DockStyle.Top;
            this.logoChangeButton.FlatAppearance.BorderSize = 0;
            this.logoChangeButton.FlatStyle = FlatStyle.Flat;
            this.logoChangeButton.Font = new Font("Segoe UI", 9F);
            this.logoChangeButton.ForeColor = Color.FromArgb(240, 244, 248);
            this.logoChangeButton.BackColor = Color.FromArgb(18, 22, 31);
            this.logoChangeButton.Text = "Logo Change";
            this.logoChangeButton.TextAlign = ContentAlignment.MiddleLeft;
            this.logoChangeButton.Height = 40;
            this.logoChangeButton.Click += new EventHandler(this.LogoChangeButton_Click);

            this.iconChangeButton.Dock = DockStyle.Top;
            this.iconChangeButton.FlatAppearance.BorderSize = 0;
            this.iconChangeButton.FlatStyle = FlatStyle.Flat;
            this.iconChangeButton.Font = new Font("Segoe UI", 9F);
            this.iconChangeButton.ForeColor = Color.FromArgb(240, 244, 248);
            this.iconChangeButton.BackColor = Color.FromArgb(18, 22, 31);
            this.iconChangeButton.Text = "Icon Change";
            this.iconChangeButton.TextAlign = ContentAlignment.MiddleLeft;
            this.iconChangeButton.Height = 40;
            this.iconChangeButton.Click += new EventHandler(this.IconChangeButton_Click);

            this.settingsButton.Dock = DockStyle.Top;
            this.settingsButton.FlatAppearance.BorderSize = 0;
            this.settingsButton.FlatStyle = FlatStyle.Flat;
            this.settingsButton.Font = new Font("Segoe UI", 9F);
            this.settingsButton.ForeColor = Color.FromArgb(240, 244, 248);
            this.settingsButton.BackColor = Color.FromArgb(18, 22, 31);
            this.settingsButton.Text = "Settings";
            this.settingsButton.TextAlign = ContentAlignment.MiddleLeft;
            this.settingsButton.Height = 40;
            this.settingsButton.Click += new EventHandler(this.SettingsButton_Click);

            this.animateTimer.Interval = 10;
            this.animateTimer.Tick += new EventHandler(this.AnimateTimer_Tick);

            this.AutoScaleDimensions = new SizeF(8F, 16F);
            this.AutoScaleMode = AutoScaleMode.Font;
            this.ClientSize = new Size(800, 700);
            this.Controls.Add(this.splitContainer);
            this.Name = "MainForm";
            this.Text = "PS5 Logo Changer";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(18, 22, 31);

            // Default page: Logo Change
            ShowLogoChangeUI();

            ((System.ComponentModel.ISupportInitialize)(this.splitContainer)).EndInit();
            this.splitContainer.ResumeLayout(false);
            this.ResumeLayout(false);
        }

        private void ToggleButton_Click(object sender, EventArgs e)
        {
            isMenuExpanded = !isMenuExpanded;
            targetWidth = isMenuExpanded ? expandedWidth : collapsedWidth;
            UpdateButtonTextBasedOnMenuState();
            animateTimer.Start();
        }

        private void UpdateButtonTextBasedOnMenuState()
        {
            if (isMenuExpanded)
            {
                toggleButton.Text     = "Menu Collapse";
                logoChangeButton.Text = "Logo Change";
                iconChangeButton.Text = "Icon Change";
                settingsButton.Text   = "Settings";
            }
            else
            {
                toggleButton.Text     = "☰";
                logoChangeButton.Text = "L";
                iconChangeButton.Text = "I";
                settingsButton.Text   = "S";
            }
        }

        private void AnimateTimer_Tick(object sender, EventArgs e)
        {
            int currentWidth = splitContainer.SplitterDistance;
            int step = (targetWidth > currentWidth) ? 10 : -10;
            int newWidth = currentWidth + step;
            if ((step > 0 && newWidth >= targetWidth) || (step < 0 && newWidth <= targetWidth))
            {
                newWidth = targetWidth;
                animateTimer.Stop();
                UpdateButtonTextBasedOnMenuState();
            }
            splitContainer.SplitterDistance = newWidth;
        }

        private void IconChangeButton_Click(object sender, EventArgs e) => ShowGenericContent("Icon Change Settings");
        private void LogoChangeButton_Click(object sender, EventArgs e) => ShowLogoChangeUI();
        private void SettingsButton_Click(object sender, EventArgs e)   => ShowSettingsUI();

        private void ShowGenericContent(string title)
        {
            SaveLogoChangeState();
            this.splitContainer.Panel2.Controls.Clear();
            var titleLabel = new Label { Text = title, Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = Color.FromArgb(240, 244, 248), AutoSize = true, Location = new Point(20, 20), BackColor = Color.Transparent };
            var infoLabel  = new Label {
                Text = "This is the " + title + " panel.\nHere you can customize related settings.",
                Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(138, 153, 173), AutoSize = true, Location = new Point(20, 60), BackColor = Color.Transparent };
            this.splitContainer.Panel2.Controls.Add(titleLabel);
            this.splitContainer.Panel2.Controls.Add(infoLabel);
        }

        private void SaveLogoChangeState()
        {
            if (searchTextBox != null && !searchTextBox.IsDisposed)
                cachedSearchText = searchTextBox.Text;
            if (missingLogoCheckBox != null && !missingLogoCheckBox.IsDisposed)
                cachedMissingLogoFilter = missingLogoCheckBox.Checked;
            if (debugTextBox != null && !debugTextBox.IsDisposed)
                cachedDebugLog = debugTextBox.Text;
            var lbl = this.splitContainer.Panel2.Controls.Find("statusLabel", true).FirstOrDefault() as Label;
            if (lbl != null) { cachedConnectionStatus = lbl.Text; cachedConnectionStatusColor = lbl.ForeColor; }
        }

        private void EnsureMasterTableColumns()
        {
            if (masterGameTable.Columns.Count == 0)
            {
                masterGameTable.Columns.Add("Game", typeof(string));
                masterGameTable.Columns.Add("Logo Path", typeof(string));
                masterGameTable.Columns.Add("Description", typeof(string));
            }
        }

        private void SetupGridColumns()
        {
            if (resultsDataGridView == null) return;
            resultsDataGridView.Columns.Clear();

            var gameCol = new DataGridViewTextBoxColumn {
                Name = "Game",
                HeaderText = "Game",
                ReadOnly = true
            };
            var logoCol = new DataGridViewTextBoxColumn {
                Name = "Logo Path",
                HeaderText = "Logo Path",
                ReadOnly = true
            };
            var descCol = new DataGridViewTextBoxColumn {
                Name = "Description",
                HeaderText = "Description",
                ReadOnly = true
            };

            resultsDataGridView.Columns.Add(gameCol);
            resultsDataGridView.Columns.Add(logoCol);
            resultsDataGridView.Columns.Add(descCol);
            AdjustColumnWidths();
        }

        private void AdjustColumnWidths()
        {
            if (resultsDataGridView == null || resultsDataGridView.Columns.Count < 3) return;
            try
            {
                resultsDataGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;

                int clientW = resultsDataGridView.ClientSize.Width;
                if (clientW <= 0) clientW = resultsDataGridView.Width - 4;

                int vertScrollWidth = SystemInformation.VerticalScrollBarWidth;
                int available = clientW - vertScrollWidth - 2;

                var gameCol = resultsDataGridView.Columns["Game"];
                var logoCol = resultsDataGridView.Columns["Logo Path"];
                var descCol = resultsDataGridView.Columns["Description"];

                if (logoCol != null) logoCol.Width = 145;
                if (descCol != null) descCol.Width = 125;

                if (gameCol != null)
                {
                    int otherWidths = (logoCol?.Width ?? 145) + (descCol?.Width ?? 125);
                    int gameWidth = available - otherWidths;
                    gameCol.Width = Math.Max(gameWidth, 180);
                }
            }
            catch { }
        }

        private void ApplyTableFilter()
        {
            if (resultsDataGridView == null) return;

            string search = searchTextBox != null ? searchTextBox.Text.Trim() : (cachedSearchText ?? "");
            bool missingOnly = missingLogoCheckBox != null ? missingLogoCheckBox.Checked : cachedMissingLogoFilter;

            string selectedGame = null;
            if (resultsDataGridView.SelectedRows.Count > 0)
                selectedGame = GetCellValue(resultsDataGridView.SelectedRows[0], "Game");

            resultsDataGridView.Rows.Clear();

            foreach (DataRow dr in masterGameTable.Rows)
            {
                string game = dr["Game"]?.ToString() ?? "";
                string logo = dr["Logo Path"]?.ToString() ?? "";
                string desc = dr["Description"]?.ToString() ?? "";

                if (missingOnly && !string.IsNullOrWhiteSpace(logo))
                    continue;

                if (!string.IsNullOrEmpty(search) && game.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                int rowIdx = resultsDataGridView.Rows.Add(game, logo, desc);
                if (selectedGame != null && game.Equals(selectedGame, StringComparison.OrdinalIgnoreCase))
                {
                    resultsDataGridView.Rows[rowIdx].Selected = true;
                }
            }

            AdjustColumnWidths();
        }

        private string GetCellValue(DataGridViewRow row, string colName)
        {
            if (row == null || row.DataGridView == null) return "";
            if (row.DataGridView.Columns.Contains(colName))
            {
                var val = row.Cells[colName].Value;
                return (val != null && val != DBNull.Value) ? val.ToString() : "";
            }
            if (colName == "Game" || colName == "conceptName")
                return row.Cells[0].Value?.ToString() ?? "";
            if (colName == "Logo Path" || colName == "logoImageInfo")
                return row.Cells.Count > 1 ? (row.Cells[1].Value?.ToString() ?? "") : "";
            if (colName == "Description" || colName == "description")
                return row.Cells.Count > 2 ? (row.Cells[2].Value?.ToString() ?? "") : "";
            return "";
        }

        private void ShowSettingsUI()
        {
            SaveLogoChangeState();
            this.splitContainer.Panel2.Controls.Clear();

            var titleLabel = new Label {
                Text = "Settings",
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = Color.FromArgb(240, 244, 248),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(20, 15)
            };
            this.splitContainer.Panel2.Controls.Add(titleLabel);

            // --- FTP Settings ---
            this.splitContainer.Panel2.Controls.Add(new Label {
                Text = "FTP IP Address:",
                AutoSize = true,
                Location = new Point(20, 60),
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent
            });
            var ftpIpBox = new TextBox {
                Location = new Point(170, 58),
                Width = 200,
                Text = settings.FtpIpAddress ?? "",
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.FromArgb(24, 30, 40),
                ForeColor = Color.FromArgb(240, 244, 248),
                BorderStyle = BorderStyle.FixedSingle
            };
            this.splitContainer.Panel2.Controls.Add(ftpIpBox);

            this.splitContainer.Panel2.Controls.Add(new Label {
                Text = "FTP Port:",
                AutoSize = true,
                Location = new Point(390, 60),
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent
            });
            var ftpPortBox = new TextBox {
                Location = new Point(455, 58),
                Width = 70,
                Text = settings.FtpPort > 0 ? settings.FtpPort.ToString() : "2121",
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.FromArgb(24, 30, 40),
                ForeColor = Color.FromArgb(240, 244, 248),
                BorderStyle = BorderStyle.FixedSingle
            };
            this.splitContainer.Panel2.Controls.Add(ftpPortBox);

            this.splitContainer.Panel2.Controls.Add(new Label {
                Text = "Path to Save Logos to:",
                AutoSize = true,
                Location = new Point(20, 95),
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent
            });
            var savePathBox = new TextBox {
                Location = new Point(170, 93),
                Width = 355,
                Text = string.IsNullOrEmpty(settings.PathToSaveLogos) ? "/user/data/GameLogos/" : settings.PathToSaveLogos,
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.FromArgb(24, 30, 40),
                ForeColor = Color.FromArgb(240, 244, 248),
                BorderStyle = BorderStyle.FixedSingle
            };
            this.splitContainer.Panel2.Controls.Add(savePathBox);

            // --- API Setup ---
            this.splitContainer.Panel2.Controls.Add(new Label {
                Text = "API Setup",
                AutoSize = true,
                Location = new Point(20, 135),
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.FromArgb(240, 244, 248),
                BackColor = Color.Transparent
            });

            var apiPanel = new Panel {
                Location = new Point(20, 168),
                Width = 650,
                Height = 340,
                BackColor = Color.FromArgb(23, 28, 38),
                BorderStyle = BorderStyle.None
            };
            apiPanel.Paint += (s, e) => {
                using (var pen = new Pen(Color.FromArgb(46, 56, 70), 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, apiPanel.Width - 1, apiPanel.Height - 1);
            };
            this.splitContainer.Panel2.Controls.Add(apiPanel);

            // 1. SteamGridDB  (fully enabled)
            bool sgInitialEnabled = settings.SteamGridDbEnabled;

            var sgCheck = new CheckBox {
                Text = "SteamGridDB",
                Location = new Point(15, 15),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent,
                Checked = sgInitialEnabled,
                Enabled = true
            };
            apiPanel.Controls.Add(sgCheck);

            var sgKeyLabel = new Label {
                Text = "API Key:",
                Location = new Point(35, 45),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = sgInitialEnabled ? Color.FromArgb(200, 210, 225) : Color.FromArgb(100, 115, 135),
                BackColor = Color.Transparent,
                Enabled = sgInitialEnabled
            };
            apiPanel.Controls.Add(sgKeyLabel);

            var sgKeyBox = new TextBox {
                Location = new Point(125, 42),
                Width = 350,
                Text = settings.SteamGridDbApiKey ?? "",
                Font = new Font("Segoe UI", 9F),
                BackColor = sgInitialEnabled ? Color.FromArgb(24, 30, 40) : Color.FromArgb(20, 25, 34),
                ForeColor = sgInitialEnabled ? Color.FromArgb(240, 244, 248) : Color.FromArgb(138, 153, 173),
                BorderStyle = BorderStyle.FixedSingle,
                Enabled = sgInitialEnabled
            };
            apiPanel.Controls.Add(sgKeyBox);

            // Helper link label — guide user to get a free API key
            var sgHelpLabel = new Label {
                Text = "Get a free key at: steamgriddb.com → Sign in → Preferences → API",
                Location = new Point(35, 68),
                AutoSize = true,
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
                ForeColor = sgInitialEnabled ? Color.FromArgb(80, 140, 210) : Color.FromArgb(70, 85, 105),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand,
                Enabled = sgInitialEnabled
            };
            sgHelpLabel.Click += (s, e) => {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                    FileName = "https://www.steamgriddb.com/profile/preferences/api",
                    UseShellExecute = true
                }); } catch { }
            };
            apiPanel.Controls.Add(sgHelpLabel);

            // Wire checkbox to toggle the key controls
            sgCheck.CheckedChanged += (s, e) => {
                bool on = sgCheck.Checked;
                sgKeyLabel.Enabled  = on;
                sgKeyLabel.ForeColor = on ? Color.FromArgb(200, 210, 225) : Color.FromArgb(100, 115, 135);
                sgKeyBox.Enabled    = on;
                sgKeyBox.BackColor  = on ? Color.FromArgb(24, 30, 40) : Color.FromArgb(20, 25, 34);
                sgKeyBox.ForeColor  = on ? Color.FromArgb(240, 244, 248) : Color.FromArgb(138, 153, 173);
                sgHelpLabel.Enabled   = on;
                sgHelpLabel.ForeColor = on ? Color.FromArgb(80, 140, 210) : Color.FromArgb(70, 85, 105);
            };

            // 2. ScreenScraper.fr
            var ssCheck = new CheckBox {
                Text = "ScreenScraper.fr",
                Location = new Point(15, 100),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(138, 153, 173),
                BackColor = Color.Transparent,
                Checked = false,
                Enabled = false
            };
            apiPanel.Controls.Add(ssCheck);

            var ssUserLabel = new Label {
                Text = "Username:",
                Location = new Point(35, 130),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(100, 115, 135),
                BackColor = Color.Transparent,
                Enabled = false
            };
            apiPanel.Controls.Add(ssUserLabel);

            var ssUserBox = new TextBox {
                Location = new Point(125, 127),
                Width = 220,
                Text = settings.ScreenScraperUsername ?? "",
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.FromArgb(20, 25, 34),
                ForeColor = Color.FromArgb(138, 153, 173),
                BorderStyle = BorderStyle.FixedSingle,
                Enabled = false
            };
            apiPanel.Controls.Add(ssUserBox);

            var ssPassLabel = new Label {
                Text = "Password:",
                Location = new Point(35, 160),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(100, 115, 135),
                BackColor = Color.Transparent,
                Enabled = false
            };
            apiPanel.Controls.Add(ssPassLabel);

            var ssPassBox = new TextBox {
                Location = new Point(125, 157),
                Width = 220,
                Text = settings.ScreenScraperPassword ?? "",
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.FromArgb(20, 25, 34),
                ForeColor = Color.FromArgb(138, 153, 173),
                BorderStyle = BorderStyle.FixedSingle,
                PasswordChar = '●',
                Enabled = false
            };
            apiPanel.Controls.Add(ssPassBox);

            // 3. Launchbox
            var lbCheck = new CheckBox {
                Text = "Launchbox",
                Location = new Point(15, 200),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(138, 153, 173),
                BackColor = Color.Transparent,
                Checked = false,
                Enabled = false
            };
            apiPanel.Controls.Add(lbCheck);

            // Go Back Button
            var goBackButton = new Button {
                Text = "Go Back",
                Width = 110,
                Height = 35,
                Location = new Point(20, 545),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(235, 240, 248),
                BackColor = Color.FromArgb(34, 41, 54)
            };
            goBackButton.FlatAppearance.BorderSize = 1;
            goBackButton.FlatAppearance.BorderColor = Color.FromArgb(58, 70, 90);
            goBackButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 56, 72);
            goBackButton.Click += (s, e) => ShowLogoChangeUI();
            this.splitContainer.Panel2.Controls.Add(goBackButton);

            // Save Button
            var saveButton = new Button {
                Text = "Save",
                Width = 110,
                Height = 35,
                Location = new Point(145, 545),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(45, 135, 245)
            };
            saveButton.FlatAppearance.BorderSize = 1;
            saveButton.FlatAppearance.BorderColor = Color.FromArgb(90, 170, 255);
            saveButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(65, 155, 255);
            this.splitContainer.Panel2.Controls.Add(saveButton);

            var saveStatusLabel = new Label {
                Location = new Point(270, 553),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(46, 229, 157),
                BackColor = Color.Transparent,
                Text = ""
            };
            this.splitContainer.Panel2.Controls.Add(saveStatusLabel);

            saveButton.Click += (s, e) => {
                string ip = ftpIpBox.Text.Trim();
                if (!int.TryParse(ftpPortBox.Text.Trim(), out int port) || port <= 0 || port > 65535)
                {
                    MessageBox.Show("Please enter a valid FTP Port (1-65535).", "Invalid Port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string savePath = savePathBox.Text.Trim();
                if (string.IsNullOrEmpty(savePath)) savePath = "/user/data/GameLogos/";
                if (!savePath.StartsWith("/")) savePath = "/" + savePath;
                if (!savePath.EndsWith("/")) savePath += "/";

                settings.FtpIpAddress = ip;
                settings.FtpPort = port;
                settings.PathToSaveLogos = savePath;

                settings.ScreenScraperEnabled  = ssCheck.Checked;
                settings.ScreenScraperUsername = ssUserBox.Text.Trim();
                settings.ScreenScraperPassword = ssPassBox.Text;

                settings.LaunchboxEnabled = lbCheck.Checked;

                settings.SteamGridDbEnabled = sgCheck.Checked;
                settings.SteamGridDbApiKey  = sgKeyBox.Text.Trim();

                settings.Save();
                saveStatusLabel.Text = "Settings saved!";
                MessageBox.Show("Settings saved successfully!", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
        }

        private void ShowLogoChangeUI()
        {
            SaveLogoChangeState();
            this.splitContainer.Panel2.Controls.Clear();

            // 1A) Title: "Logo Change"
            var titleLabel = new Label {
                Text = "Logo Change",
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = Color.FromArgb(240, 244, 248),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(20, 15)
            };
            this.splitContainer.Panel2.Controls.Add(titleLabel);

            // Settings button top-right
            var settingsBtnInline = new Button {
                Text = "⚙ Settings",
                Width = 100,
                Height = 30,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(235, 240, 248),
                BackColor = Color.FromArgb(34, 41, 54),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            settingsBtnInline.FlatAppearance.BorderSize = 1;
            settingsBtnInline.FlatAppearance.BorderColor = Color.FromArgb(58, 70, 90);
            settingsBtnInline.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 56, 72);
            settingsBtnInline.Location = new Point(
                this.splitContainer.Panel2.ClientSize.Width - settingsBtnInline.Width - 15, 15);
            settingsBtnInline.Click += (s, e) => ShowSettingsUI();
            this.splitContainer.Panel2.Controls.Add(settingsBtnInline);

            // Connect button
            connectButton = new Button {
                Text = "Connect",
                Width = 100,
                Height = 30,
                Location = new Point(20, 55),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(45, 135, 245)
            };
            connectButton.FlatAppearance.BorderSize = 1;
            connectButton.FlatAppearance.BorderColor = Color.FromArgb(90, 170, 255);
            connectButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(65, 155, 255);
            connectButton.Click += ConnectButton_Click;
            this.splitContainer.Panel2.Controls.Add(connectButton);

            // Status indicator
            var statusLabel = new Label {
                Name = "statusLabel",
                Text = cachedConnectionStatus,
                AutoSize = true,
                Location = new Point(135, 60),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = cachedConnectionStatusColor,
                BackColor = Color.Transparent
            };
            this.splitContainer.Panel2.Controls.Add(statusLabel);

            // Target FTP display from Settings
            string ftpInfo = string.IsNullOrWhiteSpace(settings.FtpIpAddress)
                ? "(FTP IP not set in Settings)"
                : $"(Target: {settings.FtpIpAddress}:{settings.FtpPort})";
            var targetLabel = new Label {
                Name = "targetLabel",
                Text = ftpInfo,
                AutoSize = true,
                Location = new Point(310, 62),
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(138, 153, 173),
                BackColor = Color.Transparent
            };
            this.splitContainer.Panel2.Controls.Add(targetLabel);

            // ------------------------------------------------------------------
            // Content area: split panel2 into LEFT (table + search) and RIGHT (preview)
            // ------------------------------------------------------------------
            int panelW    = this.splitContainer.Panel2.ClientSize.Width - 30;  // minus left padding
            int leftW     = panelW * 55 / 100;   // ~55% for table
            int rightW    = panelW - leftW - 15; // remaining for preview, 15px gap
            int contentTop = 95;

            // ---- Search & Filter Controls (above table) ----
            var searchLabel = new Label {
                Text = "Search:",
                AutoSize = true,
                Location = new Point(20, contentTop + 3),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent
            };
            this.splitContainer.Panel2.Controls.Add(searchLabel);

            searchTextBox = new TextBox {
                Location = new Point(75, contentTop),
                Width = 175,
                Font = new Font("Segoe UI", 9F),
                BackColor = Color.FromArgb(24, 30, 40),
                ForeColor = Color.FromArgb(240, 244, 248),
                BorderStyle = BorderStyle.FixedSingle,
                Text = cachedSearchText ?? ""
            };
            searchTextBox.TextChanged += (s, e) => {
                cachedSearchText = searchTextBox.Text;
                ApplyTableFilter();
            };
            this.splitContainer.Panel2.Controls.Add(searchTextBox);

            missingLogoCheckBox = new CheckBox {
                Text = "Missing Logo",
                AutoSize = true,
                Location = new Point(265, contentTop + 2),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent,
                Checked = cachedMissingLogoFilter
            };
            missingLogoCheckBox.CheckedChanged += (s, e) => {
                cachedMissingLogoFilter = missingLogoCheckBox.Checked;
                ApplyTableFilter();
            };
            this.splitContainer.Panel2.Controls.Add(missingLogoCheckBox);

            // ---- LEFT: DataGridView ----
            int tableTop = contentTop + 32;
            int tableHeight = 410;

            resultsDataGridView = new DataGridView {
                Width  = leftW,
                Height = tableHeight,
                Location = new Point(20, tableTop),
                BackgroundColor = Color.FromArgb(24, 29, 38),
                ForeColor = Color.FromArgb(235, 240, 245),
                GridColor = Color.FromArgb(38, 46, 59),
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                EnableHeadersVisualStyles = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,   // Remove left "row" header column
                ScrollBars = ScrollBars.Vertical,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true
            };
            resultsDataGridView.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(32, 39, 52);
            resultsDataGridView.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(220, 228, 240);
            resultsDataGridView.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(32, 39, 52);
            resultsDataGridView.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(220, 228, 240);
            resultsDataGridView.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            resultsDataGridView.ColumnHeadersHeight = 32;
            resultsDataGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            resultsDataGridView.DefaultCellStyle.BackColor = Color.FromArgb(24, 29, 38);
            resultsDataGridView.DefaultCellStyle.ForeColor = Color.FromArgb(235, 240, 245);
            resultsDataGridView.DefaultCellStyle.SelectionBackColor = Color.FromArgb(45, 115, 205);
            resultsDataGridView.DefaultCellStyle.SelectionForeColor = Color.White;
            resultsDataGridView.DefaultCellStyle.Font = new Font("Segoe UI", 9F);

            resultsDataGridView.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(20, 25, 34);
            resultsDataGridView.AlternatingRowsDefaultCellStyle.ForeColor = Color.FromArgb(235, 240, 245);
            resultsDataGridView.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(45, 115, 205);
            resultsDataGridView.AlternatingRowsDefaultCellStyle.SelectionForeColor = Color.White;
            resultsDataGridView.AlternatingRowsDefaultCellStyle.Font = new Font("Segoe UI", 9F);

            resultsDataGridView.Click += ResultsDataGridView_Click;
            resultsDataGridView.KeyUp += (s, e) => ResultsDataGridView_Click(s, e);
            resultsDataGridView.Resize += (s, e) => AdjustColumnWidths();
            this.splitContainer.Panel2.Controls.Add(resultsDataGridView);

            SetupGridColumns();

            if (masterGameTable.Rows.Count > 0)
            {
                ApplyTableFilter();
            }

            // ---- RIGHT: Logo Preview ----
            int rightX = 20 + leftW + 15;

            // Description textbox above logo preview
            this.splitContainer.Panel2.Controls.Add(new Label {
                Text = "Description:",
                AutoSize = true,
                Location = new Point(rightX, contentTop),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent
            });

            descriptionTextBox = new TextBox {
                Name = "descriptionTextBox",
                Multiline = true,
                Width = rightW,
                Height = 70,
                MaxLength = 150,
                Location = new Point(rightX, contentTop + 20),
                BackColor = Color.FromArgb(24, 30, 40),
                ForeColor = Color.FromArgb(240, 244, 248),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9F),
                ScrollBars = ScrollBars.Vertical
            };
            this.splitContainer.Panel2.Controls.Add(descriptionTextBox);

            // ---- Button below Description: Update Description ----
            updateDescriptionButton = new Button {
                Text = "Update Description",
                Width = 145,
                Height = 28,
                Location = new Point(rightX, contentTop + 95),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(235, 240, 248),
                BackColor = Color.FromArgb(34, 41, 54)
            };
            updateDescriptionButton.FlatAppearance.BorderSize = 1;
            updateDescriptionButton.FlatAppearance.BorderColor = Color.FromArgb(58, 70, 90);
            updateDescriptionButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 56, 72);
            updateDescriptionButton.Click += UpdateDescriptionButton_Click;
            this.splitContainer.Panel2.Controls.Add(updateDescriptionButton);

            this.splitContainer.Panel2.Controls.Add(new Label {
                Text = "Logo Preview:",
                AutoSize = true,
                Location = new Point(rightX, contentTop + 130),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(230, 236, 245),
                BackColor = Color.Transparent
            });

            logoPictureBox = new PictureBox {
                Width  = rightW,
                Height = 120, // Reduced by 25% from 160
                Location = new Point(rightX, contentTop + 150),
                BackColor = Color.FromArgb(24, 30, 40),
                BorderStyle = BorderStyle.None,
                SizeMode = PictureBoxSizeMode.Zoom
            };
            logoPictureBox.Paint += (s, e) => {
                using (var pen = new Pen(Color.FromArgb(46, 56, 70), 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, logoPictureBox.Width - 1, logoPictureBox.Height - 1);
            };
            this.splitContainer.Panel2.Controls.Add(logoPictureBox);

            // ---- SteamGridDB Lookup Button (left) + Browse PNG Button (right) ----
            bool sgdbAvailable = settings.SteamGridDbEnabled && !string.IsNullOrWhiteSpace(settings.SteamGridDbApiKey);

            steamGridDbButton = new Button {
                Text = "⬇ SteamGridDB",
                Width = 138,
                Height = 28,
                Location = new Point(rightX, contentTop + 276),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = sgdbAvailable ? Color.FromArgb(235, 240, 248) : Color.FromArgb(100, 115, 135),
                BackColor = sgdbAvailable ? Color.FromArgb(34, 41, 54) : Color.FromArgb(25, 30, 40),
                Enabled = sgdbAvailable
            };
            steamGridDbButton.FlatAppearance.BorderSize = 1;
            steamGridDbButton.FlatAppearance.BorderColor = sgdbAvailable
                ? Color.FromArgb(58, 70, 90) : Color.FromArgb(40, 48, 60);
            steamGridDbButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 56, 72);
            steamGridDbButton.Click += SteamGridDbLookupButton_Click;
            this.splitContainer.Panel2.Controls.Add(steamGridDbButton);

            // Tooltip to guide users if SGDB is not configured
            var sgdbTip = new ToolTip();
            sgdbTip.SetToolTip(steamGridDbButton,
                sgdbAvailable
                    ? "Search SteamGridDB for a logo using the selected game name"
                    : "Enable SteamGridDB and add your API key in Settings to use this feature");

            browseLogoButton = new Button {
                Text = "Browse PNG...",
                Width = 120,
                Height = 28,
                Location = new Point(rightX + 146, contentTop + 276),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(235, 240, 248),
                BackColor = Color.FromArgb(34, 41, 54)
            };
            browseLogoButton.FlatAppearance.BorderSize = 1;
            browseLogoButton.FlatAppearance.BorderColor = Color.FromArgb(58, 70, 90);
            browseLogoButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 56, 72);
            browseLogoButton.Click += BrowseLogoButton_Click;
            this.splitContainer.Panel2.Controls.Add(browseLogoButton);

            // Label showing chosen file
            var chosenFileLabel = new Label {
                Name = "chosenFileLabel",
                Text = string.IsNullOrEmpty(selectedLogoPngPath) ? "No file selected" : Path.GetFileName(selectedLogoPngPath),
                AutoSize = false,
                Width = rightW,
                Height = 18,
                Location = new Point(rightX, contentTop + 308),
                Font = new Font("Segoe UI", 8F),
                ForeColor = Color.FromArgb(138, 153, 173),
                BackColor = Color.Transparent
            };
            this.splitContainer.Panel2.Controls.Add(chosenFileLabel);

            // ---- Note for user ----
            var noteLabel = new Label {
                Text = "ℹ️ If the game has NO existing logo, the change is instant.\n" +
                       "   Otherwise, open/close the game to refresh the logo.",
                AutoSize = false,
                Width = rightW,
                Height = 55,
                Location = new Point(rightX, contentTop + 332),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                ForeColor = Color.FromArgb(138, 153, 173),
                BackColor = Color.Transparent
            };
            this.splitContainer.Panel2.Controls.Add(noteLabel);

            // ---- Apply Changes Button (centered, disabled until a change is staged) ----
            int applyBtnWidth = 165;
            int applyBtnX = rightX + (rightW - applyBtnWidth) / 2;
            applyChangesButton = new Button {
                Name    = "applyChangesButton",
                Text    = "Apply Changes",
                Width   = applyBtnWidth,
                Height  = 33,
                Location = new Point(applyBtnX, contentTop + 400),
                FlatStyle = FlatStyle.Flat,
                Font    = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(138, 153, 173),
                BackColor = Color.FromArgb(45, 55, 72),
                Enabled = false
            };
            applyChangesButton.FlatAppearance.BorderSize  = 1;
            applyChangesButton.FlatAppearance.BorderColor = Color.FromArgb(58, 70, 90);
            applyChangesButton.Click += ApplyChangesButton_Click;
            this.splitContainer.Panel2.Controls.Add(applyChangesButton);

            // If we are resuming with pending changes, restore the button state
            if (pendingChangesCount > 0)
                UpdateApplyChangesButton();

            // ---- Debug Log (bottom, full width) ----
            int belowTable = contentTop + 480;

            this.splitContainer.Panel2.Controls.Add(new Label {
                Text = "Debug Log:",
                AutoSize = true,
                Location = new Point(20, belowTable),
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(138, 153, 173),
                BackColor = Color.Transparent
            });

            debugTextBox = new TextBox {
                Multiline = true,
                Width = this.splitContainer.Panel2.ClientSize.Width - 30, // full panel width
                Height = 90,
                Location = new Point(20, belowTable + 20),
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(13, 16, 23),
                ForeColor = Color.FromArgb(74, 246, 131),
                Font = new Font("Consolas", 9F),
                BorderStyle = BorderStyle.FixedSingle,
                ReadOnly = true
            };
            if (!string.IsNullOrEmpty(cachedDebugLog))
            {
                debugTextBox.Text = cachedDebugLog;
                debugTextBox.SelectionStart = debugTextBox.TextLength;
                debugTextBox.ScrollToCaret();
            }
            this.splitContainer.Panel2.Controls.Add(debugTextBox);
        }

        private void LogDebug(string message)
        {
            if (debugTextBox != null && !debugTextBox.IsDisposed)
            {
                debugTextBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + " - " + message + Environment.NewLine);
                debugTextBox.SelectionStart = debugTextBox.TextLength;
                debugTextBox.ScrollToCaret();
            }
        }

        // -----------------------------------------------------------------------
        // Helper: update the Apply Changes button text + appearance
        // -----------------------------------------------------------------------
        private void UpdateApplyChangesButton()
        {
            if (applyChangesButton == null || applyChangesButton.IsDisposed) return;

            if (pendingChangesCount > 0)
            {
                applyChangesButton.Text      = $"Apply Changes ({pendingChangesCount})";
                applyChangesButton.Enabled   = true;
                applyChangesButton.ForeColor = Color.White;
                applyChangesButton.BackColor = Color.FromArgb(46, 160, 67);
                applyChangesButton.FlatAppearance.BorderColor       = Color.FromArgb(56, 180, 80);
                applyChangesButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 185, 78);
            }
            else
            {
                applyChangesButton.Text      = "Apply Changes";
                applyChangesButton.Enabled   = false;
                applyChangesButton.ForeColor = Color.FromArgb(138, 153, 173);
                applyChangesButton.BackColor = Color.FromArgb(45, 55, 72);
                applyChangesButton.FlatAppearance.BorderColor        = Color.FromArgb(58, 70, 90);
                applyChangesButton.FlatAppearance.MouseOverBackColor  = Color.FromArgb(45, 55, 72);
            }
        }

        // -----------------------------------------------------------------------
        // Cleanup local DB temp file
        // -----------------------------------------------------------------------
        private void CleanupLocalDb()
        {
            if (!string.IsNullOrEmpty(localAppDbPath))
            {
                try { if (File.Exists(localAppDbPath)) File.Delete(localAppDbPath); } catch { }
                localAppDbPath = null;
            }
        }

        // -----------------------------------------------------------------------
        // FormClosing — warn user if they have unapplied staged changes
        // -----------------------------------------------------------------------
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (pendingChangesCount > 0)
            {
                var result = MessageBox.Show(
                    $"You have {pendingChangesCount} unapplied change(s) that have NOT been uploaded to your PS5.\n\n" +
                    "Are you sure you want to exit without applying them?",
                    "Unapplied Changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (result == DialogResult.No)
                {
                    e.Cancel = true;
                    return;
                }
            }
            CleanupLocalDb();
            base.OnFormClosing(e);
        }

        private bool TryGetConnectionParams(out string ip, out int port)
        {
            ip = settings.FtpIpAddress?.Trim() ?? "";
            port = settings.FtpPort;
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("Please configure the FTP IP Address in Settings first.", "FTP Not Configured", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (port <= 0 || port > 65535)
            {
                MessageBox.Show("Please enter a valid FTP Port (1-65535) in Settings.", "Invalid Port", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            return true;
        }

        private async void ConnectButton_Click(object sender, EventArgs e)
        {
            if (!TryGetConnectionParams(out string ip, out int port)) return;

            // Warn if unapplied staged changes would be discarded by reconnecting
            if (pendingChangesCount > 0)
            {
                var confirm = MessageBox.Show(
                    $"You have {pendingChangesCount} unapplied change(s) staged locally.\n\n" +
                    "Reconnecting will download a fresh copy of app.db from the PS5 and discard your local changes.\n\n" +
                    "Do you want to discard them and reconnect?",
                    "Unapplied Changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (confirm != DialogResult.Yes) return;

                // Discard staged state
                pendingLogoUploads.Clear();
                pendingChangesCount = 0;
                UpdateApplyChangesButton();
                CleanupLocalDb();
            }

            var statusLabel = this.splitContainer.Panel2.Controls.Find("statusLabel", true).FirstOrDefault() as Label;
            if (statusLabel != null) { statusLabel.Text = "●  Connecting..."; statusLabel.ForeColor = Color.FromArgb(255, 204, 0); }

            LogDebug("Starting FTP connection...");
            LogDebug("IP: " + ip + "  Port: " + port);

            connectButton.Enabled = false;
            this.Cursor = Cursors.WaitCursor;
            try
            {
                string tempDbPath = await DownloadDatabaseFromFtpAsync(ip, port);
                if (string.IsNullOrEmpty(tempDbPath)) throw new Exception("Failed to download database");
                LogDebug("Download successful. Reading DB...");

                // Store as the working local copy for the staged-edit workflow
                CleanupLocalDb();
                localAppDbPath = tempDbPath;

                await ReadSqliteDatabaseAndPopulateGridAsync(localAppDbPath);
                if (statusLabel != null) { statusLabel.Text = "●  Connected"; statusLabel.ForeColor = Color.FromArgb(46, 229, 157); }
                LogDebug("Database read successfully");
                // No success popup — status indicator is enough
            }
            catch (Exception ex)
            {
                if (statusLabel != null) { statusLabel.Text = "●  Not Connected"; statusLabel.ForeColor = Color.FromArgb(248, 81, 73); }
                LogDebug("Error: " + ex.Message);
                MessageBox.Show("Failed to connect: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { connectButton.Enabled = true; this.Cursor = Cursors.Default; }
        }

        private async void SteamGridDbLookupButton_Click(object sender, EventArgs e)
        {
            // --- Guard: game must be selected ---
            if (resultsDataGridView == null || resultsDataGridView.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a game row first.", "No Selection",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // --- Guard: must be connected to PS5 (local app.db exists) ---
            if (string.IsNullOrEmpty(localAppDbPath) || !File.Exists(localAppDbPath))
            {
                MessageBox.Show(
                    "No local app.db found. Please click \"Connect\" first to download a copy from your PS5.",
                    "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // --- Guard: SteamGridDB must be enabled & key present ---
            if (!settings.SteamGridDbEnabled || string.IsNullOrWhiteSpace(settings.SteamGridDbApiKey))
            {
                MessageBox.Show(
                    "SteamGridDB is not configured.\n\nPlease enable it and add your API key in Settings.",
                    "SteamGridDB Not Configured", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string gameName    = GetCellValue(resultsDataGridView.SelectedRows[0], "Game");
            string apiKey      = settings.SteamGridDbApiKey.Trim();
            string sanitized   = SanitizeGameName(gameName);

            steamGridDbButton.Enabled = false;
            browseLogoButton.Enabled  = false;
            this.Cursor = Cursors.WaitCursor;
            LogDebug($"[SteamGridDB] Searching for: {gameName}");

            try
            {
                // ---- Step 1: Search for the game ----
                List<SteamGridGame> games = await SteamGridDbService.SearchGameAsync(gameName, apiKey);

                if (games.Count == 0)
                {
                    MessageBox.Show(
                        $"No games found on SteamGridDB matching:\n\"{gameName}\"\n\nTry a shorter or different title.",
                        "No Results", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LogDebug("[SteamGridDB] No game results found.");
                    return;
                }

                LogDebug($"[SteamGridDB] Found {games.Count} game match(es). Using: {games[0].Name} (id={games[0].Id})");

                // Use the top autocomplete result (best match)
                SteamGridGame chosenGame = games[0];

                // ---- Step 2: Fetch logos for that game ----
                List<SteamGridLogo> logos = await SteamGridDbService.GetLogosAsync(chosenGame.Id, apiKey);

                if (logos.Count == 0)
                {
                    MessageBox.Show(
                        $"No logos found on SteamGridDB for:\n\"{chosenGame.Name}\"\n\nTry browsing steamgriddb.com manually.",
                        "No Logos Found", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LogDebug("[SteamGridDB] No logos found.");
                    return;
                }

                LogDebug($"[SteamGridDB] {logos.Count} logo(s) found. Opening picker...");

                // ---- Step 3: Show picker dialog ----
                SteamGridLogo picked;
                using (var picker = new SteamGridLogoPickerForm(chosenGame.Name, logos))
                {
                    if (picker.ShowDialog(this) != DialogResult.OK || picker.SelectedLogo == null)
                    {
                        LogDebug("[SteamGridDB] User cancelled logo picker.");
                        return;
                    }
                    picked = picker.SelectedLogo;
                }

                LogDebug($"[SteamGridDB] Logo selected (id={picked.Id}). Downloading...");

                // ---- Step 4: Download to temp & automatically stage ----
                string tempPath = await SteamGridDbService.DownloadLogoToTempAsync(picked.Url, sanitized);
                selectedLogoPngPath = tempPath;

                var lbl = this.splitContainer.Panel2.Controls.Find("chosenFileLabel", true).FirstOrDefault() as Label;
                if (lbl != null) lbl.Text = Path.GetFileName(selectedLogoPngPath);

                // Automatically stage the selected logo
                await StageLogoForSelectedGameAsync(selectedLogoPngPath);

                LogDebug($"[SteamGridDB] Logo ready and staged: {selectedLogoPngPath}");
            }
            catch (Exception ex)
            {
                LogDebug("[SteamGridDB] Error: " + ex.Message);
                MessageBox.Show(ex.Message, "SteamGridDB Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                steamGridDbButton.Enabled = settings.SteamGridDbEnabled && !string.IsNullOrWhiteSpace(settings.SteamGridDbApiKey);
                browseLogoButton.Enabled  = true;
                this.Cursor = Cursors.Default;
            }
        }

        private async void BrowseLogoButton_Click(object sender, EventArgs e)
        {
            if (resultsDataGridView == null || resultsDataGridView.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a game row first.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrEmpty(localAppDbPath) || !File.Exists(localAppDbPath))
            {
                MessageBox.Show(
                    "No local app.db found. Please click \"Connect\" first to download a copy from your PS5.",
                    "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string conceptName = GetCellValue(resultsDataGridView.SelectedRows[0], "Game");
            using (var ofd = new OpenFileDialog {
                Title = "Select logo PNG for: " + conceptName,
                Filter = "PNG Images|*.png"
            })
            {
                if (ofd.ShowDialog() != DialogResult.OK) return;
                selectedLogoPngPath = ofd.FileName;
            }

            // Update the chosen file label
            var lbl = this.splitContainer.Panel2.Controls.Find("chosenFileLabel", true).FirstOrDefault() as Label;
            if (lbl != null) lbl.Text = Path.GetFileName(selectedLogoPngPath);

            // Automatically stage the selected logo
            await StageLogoForSelectedGameAsync(selectedLogoPngPath);
        }

        private async Task<bool> StageLogoForSelectedGameAsync(string filePath)
        {
            // ---- Guards ----
            if (resultsDataGridView == null || resultsDataGridView.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a game row first.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                MessageBox.Show("Selected image file not found.", "File Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            string conceptName = GetCellValue(resultsDataGridView.SelectedRows[0], "Game");
            if (string.IsNullOrEmpty(conceptName))
            {
                MessageBox.Show("Selected row has no game name.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            // ---- Require a local DB copy (must have connected first) ----
            if (string.IsNullOrEmpty(localAppDbPath) || !File.Exists(localAppDbPath))
            {
                MessageBox.Show(
                    "No local app.db found. Please click \"Connect\" first to download a copy from your PS5.",
                    "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            string sanitizedName = SanitizeGameName(conceptName);
            string saveDir = string.IsNullOrWhiteSpace(settings.PathToSaveLogos) ? "/user/data/GameLogos/" : settings.PathToSaveLogos.Trim();
            if (!saveDir.StartsWith("/")) saveDir = "/" + saveDir;
            if (!saveDir.EndsWith("/")) saveDir += "/";
            string remoteLogoPath = saveDir + sanitizedName + ".png";

            LogDebug($"[Update Logo] Staging logo for '{conceptName}'");
            LogDebug($"[Update Logo] Remote target: {remoteLogoPath}");
            LogDebug($"[Update Logo] Local PNG: {filePath}");

            // ---- A) Update local app.db ----
            try
            {
                int rowsAffected = await UpdateLogoInDatabaseAsync(localAppDbPath, conceptName, remoteLogoPath);
                if (rowsAffected == 0)
                {
                    LogDebug("[Update Logo] WARNING: UPDATE affected 0 rows.");
                    MessageBox.Show(
                        "UPDATE affected 0 rows.\nConceptName: '" + conceptName + "'\nVerify it matches exactly in the DB.",
                        "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                LogDebug($"[Update Logo] Local DB updated ({rowsAffected} row(s) affected).");
            }
            catch (Exception ex)
            {
                LogDebug("[Update Logo] DB update error: " + ex.Message);
                MessageBox.Show("Failed to update local database: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            // ---- B) Update in-memory grid ----
            var gridRow = resultsDataGridView.SelectedRows[0];
            if (gridRow.DataGridView.Columns.Contains("Logo Path"))
                gridRow.Cells["Logo Path"].Value = remoteLogoPath;
            foreach (DataRow dr in masterGameTable.Rows)
            {
                if ((dr["Game"]?.ToString() ?? "") == conceptName)
                {
                    dr["Logo Path"] = remoteLogoPath;
                    break;
                }
            }

            // ---- C) Queue image for FTP upload ----
            pendingLogoUploads[conceptName] = new PendingLogoUpload
            {
                ConceptName   = conceptName,
                LocalFilePath = filePath,
                RemotePs5Path = remoteLogoPath
            };

            // ---- D) Update local preview ----
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var tempImg = Image.FromStream(fs))
                {
                    var displayImg = new Bitmap(tempImg);
                    if (logoPictureBox != null)
                    {
                        var old = logoPictureBox.Image;
                        logoPictureBox.Image = displayImg;
                        old?.Dispose();
                    }
                }
            }
            catch { }

            // ---- E) Increment staging counter & update Apply Changes button ----
            pendingChangesCount++;
            UpdateApplyChangesButton();

            LogDebug($"[Update Logo] Staged successfully. Pending changes: {pendingChangesCount}");
            return true;
        }

        private async void UpdateDescriptionButton_Click(object sender, EventArgs e)
        {
            // ---- Guards ----
            if (resultsDataGridView == null || resultsDataGridView.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a game row first.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string conceptName = GetCellValue(resultsDataGridView.SelectedRows[0], "Game");
            if (string.IsNullOrEmpty(conceptName))
            {
                MessageBox.Show("Selected row has no game name.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // ---- Require a local DB copy (must have connected first) ----
            if (string.IsNullOrEmpty(localAppDbPath) || !File.Exists(localAppDbPath))
            {
                MessageBox.Show(
                    "No local app.db found. Please click \"Connect\" first to download a copy from your PS5.",
                    "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string newDesc = descriptionTextBox != null ? descriptionTextBox.Text : null;
            if (!string.IsNullOrEmpty(newDesc) && newDesc.Length > 150)
                newDesc = newDesc.Substring(0, 150);
            if (string.IsNullOrWhiteSpace(newDesc))
                newDesc = null;

            // ---- A) Update local app.db ----
            try
            {
                LogDebug($"[Update Description] Staging description for '{conceptName}'...");
                int rowsAffected = await UpdateDescriptionInDatabaseAsync(localAppDbPath, conceptName, newDesc);
                LogDebug($"[Update Description] Local DB updated ({rowsAffected} row(s) affected).");
            }
            catch (Exception ex)
            {
                LogDebug("[Update Description] DB update error: " + ex.Message);
                MessageBox.Show("Failed to update local database: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // ---- B) Update in-memory grid ----
            var row = resultsDataGridView.SelectedRows[0];
            if (row.DataGridView.Columns.Contains("Description"))
                row.Cells["Description"].Value = newDesc ?? "";
            foreach (DataRow dr in masterGameTable.Rows)
            {
                if ((dr["Game"]?.ToString() ?? "") == conceptName)
                {
                    dr["Description"] = newDesc ?? "";
                    break;
                }
            }

            // ---- C) Increment staging counter & update Apply Changes button ----
            pendingChangesCount++;
            UpdateApplyChangesButton();

            LogDebug($"[Update Description] Staged successfully. Pending changes: {pendingChangesCount}");
        }

        // -----------------------------------------------------------------------
        // Apply Changes — batch upload everything staged to the PS5
        // -----------------------------------------------------------------------
        private async void ApplyChangesButton_Click(object sender, EventArgs e)
        {
            if (pendingChangesCount == 0) return;

            if (string.IsNullOrEmpty(localAppDbPath) || !File.Exists(localAppDbPath))
            {
                MessageBox.Show("Local app.db is missing. Please reconnect to your PS5.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!TryGetConnectionParams(out string ip, out int port)) return;

            // ---- Build summary for warning dialog ----
            int imageCount = pendingLogoUploads.Count;
            string summary = $"Pending changes to upload:\n" +
                             $"  • {imageCount} logo image(s) to upload to PS5\n" +
                             $"  • {pendingChangesCount} total modification(s) recorded in app.db\n\n";

            string warningMessage =
                "::WARNING::\n" +
                "This will upload the modified app.db to your PS5 and any staged logo images.\n" +
                "Make sure all games and apps are CLOSED on the PS5 before proceeding.\n\n" +
                summary +
                "DB Rebuild or Kernel Panic can occur; use at your own risk.";

            var warnConfirm = MessageBox.Show(warningMessage, "::WARNING:: — Apply Changes", MessageBoxButtons.OKCancel, MessageBoxIcon.Error);
            if (warnConfirm != DialogResult.OK)
            {
                LogDebug("[Apply Changes] Cancelled by user.");
                return;
            }

            // ---- Lock UI ----
            applyChangesButton.Enabled      = false;
            if (updateDescriptionButton != null) updateDescriptionButton.Enabled = false;
            if (browseLogoButton  != null) browseLogoButton.Enabled  = false;
            if (steamGridDbButton != null) steamGridDbButton.Enabled = false;
            if (connectButton     != null) connectButton.Enabled     = false;
            this.Cursor = Cursors.WaitCursor;

            string uploadCopyPath = null;
            bool imagesOk = true;

            try
            {
                // ---- Step 1: Upload staged images ----
                if (imageCount > 0)
                {
                    LogDebug($"[Apply Changes] Uploading {imageCount} image(s)...");
                    foreach (var upload in pendingLogoUploads.Values)
                    {
                        LogDebug($"[Apply Changes] → {Path.GetFileName(upload.LocalFilePath)} → {upload.RemotePs5Path}");
                        try
                        {
                            await UploadFileToFtpAsync(ip, port, upload.LocalFilePath, upload.RemotePs5Path);
                            LogDebug($"[Apply Changes]   ✓ Image uploaded.");
                        }
                        catch (Exception imgEx)
                        {
                            LogDebug($"[Apply Changes]   ✗ Image upload FAILED: {imgEx.Message}");
                            MessageBox.Show(
                                $"Failed to upload image for '{upload.ConceptName}':\n{imgEx.Message}\n\n" +
                                "The app.db will NOT be uploaded to prevent broken logo references.\n" +
                                "Fix your connection and click 'Apply Changes' again.",
                                "Image Upload Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            imagesOk = false;
                            break;
                        }
                    }
                }

                if (!imagesOk)
                {
                    LogDebug("[Apply Changes] Aborting — image upload failed. app.db NOT uploaded.");
                    return;
                }

                // ---- Step 2: Upload modified app.db ----
                LogDebug("[Apply Changes] Creating upload copy of app.db...");
                uploadCopyPath = Path.Combine(Path.GetTempPath(), "app_upload_" + Guid.NewGuid().ToString("N") + ".db");
                using (var src = new FileStream(localAppDbPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var dst = new FileStream(uploadCopyPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    await src.CopyToAsync(dst);

                LogDebug("[Apply Changes] Uploading app.db to /system_data/priv/mms/app.db...");
                await UploadFileToFtpAsync(ip, port, uploadCopyPath, "/system_data/priv/mms/app.db");
                LogDebug("[Apply Changes] app.db uploaded successfully.");

                // ---- Step 3: Reset staging state ----
                int appliedImages  = pendingLogoUploads.Count;
                int appliedChanges = pendingChangesCount;
                pendingLogoUploads.Clear();
                pendingChangesCount = 0;
                UpdateApplyChangesButton();

                LogDebug($"[Apply Changes] All changes applied! Images: {appliedImages}, DB changes: {appliedChanges}");
                MessageBox.Show(
                    $"All changes successfully applied to your PS5!\n\n" +
                    $"  Logo images uploaded : {appliedImages}\n" +
                    $"  Database modifications: {appliedChanges}",
                    "Apply Changes — Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                LogDebug("[Apply Changes] Error: " + ex.Message);
                MessageBox.Show("Apply Changes failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!string.IsNullOrEmpty(uploadCopyPath))
                    try { if (File.Exists(uploadCopyPath)) File.Delete(uploadCopyPath); } catch { }

                // Re-enable UI
                if (updateDescriptionButton != null) updateDescriptionButton.Enabled = true;
                if (browseLogoButton  != null) browseLogoButton.Enabled  = true;
                if (steamGridDbButton != null)
                    steamGridDbButton.Enabled = settings.SteamGridDbEnabled && !string.IsNullOrWhiteSpace(settings.SteamGridDbApiKey);
                if (connectButton != null) connectButton.Enabled = true;
                // applyChangesButton is re-enabled only if there are still pending changes
                UpdateApplyChangesButton();
                this.Cursor = Cursors.Default;
            }
        }

        private async void ResultsDataGridView_Click(object sender, EventArgs e)
        {
            if (logoPictureBox != null)
            {
                var oldImg = logoPictureBox.Image;
                logoPictureBox.Image = null;
                oldImg?.Dispose();
            }
            if (resultsDataGridView == null || resultsDataGridView.SelectedRows.Count == 0) return;

            var row = resultsDataGridView.SelectedRows[0];
            string conceptName = GetCellValue(row, "Game");
            string logoPath    = GetCellValue(row, "Logo Path");

            // Populate description textbox from selected row
            var descBox = this.splitContainer.Panel2.Controls.Find("descriptionTextBox", true).FirstOrDefault() as TextBox;
            if (descBox != null)
            {
                try   { descBox.Text = GetCellValue(row, "Description"); }
                catch { descBox.Text = ""; }
            }

            LogDebug("Selected: " + conceptName);
            LogDebug("Logo path: " + logoPath);

            var chosenFileLabel = this.splitContainer.Panel2.Controls.Find("chosenFileLabel", true).FirstOrDefault() as Label;

            // 1. If this game has a staged (pending) logo waiting to be applied, show it from local storage
            if (!string.IsNullOrEmpty(conceptName) &&
                pendingLogoUploads.TryGetValue(conceptName, out var pending) &&
                !string.IsNullOrEmpty(pending.LocalFilePath) &&
                File.Exists(pending.LocalFilePath))
            {
                try
                {
                    LogDebug($"[Preview] Loading staged local logo for '{conceptName}' from: {pending.LocalFilePath}");
                    using (var fs = new FileStream(pending.LocalFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var tempImg = Image.FromStream(fs))
                    {
                        var displayImg = new Bitmap(tempImg);
                        if (logoPictureBox != null)
                        {
                            var old = logoPictureBox.Image;
                            logoPictureBox.Image = displayImg;
                            old?.Dispose();
                        }
                    }

                    selectedLogoPngPath = pending.LocalFilePath;
                    if (chosenFileLabel != null) chosenFileLabel.Text = Path.GetFileName(pending.LocalFilePath);

                    LogDebug("Staged logo preview loaded.");
                    return;
                }
                catch (Exception localEx)
                {
                    LogDebug("Staged logo load error: " + localEx.Message);
                }
            }

            // Reset chosen file info if this game does not have a staged logo
            selectedLogoPngPath = null;
            if (chosenFileLabel != null) chosenFileLabel.Text = "No file selected";

            if (string.IsNullOrEmpty(logoPath)) { LogDebug("No logo path."); return; }
            if (!TryGetConnectionParams(out string ip, out int port)) return;

            try
            {
                string cleanPath = GetCleanFilePath(logoPath).TrimStart('/');
                string tmpPath   = await DownloadImageFromFtpAsync(ip, port, cleanPath);
                if (!string.IsNullOrEmpty(tmpPath) && File.Exists(tmpPath))
                {
                    try
                    {
                        using (var fs = new FileStream(tmpPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        using (var tempImg = Image.FromStream(fs))
                        {
                            var displayImg = new Bitmap(tempImg);
                            if (logoPictureBox != null)
                            {
                                logoPictureBox.Invoke(new Action(() => {
                                    var old = logoPictureBox.Image;
                                    logoPictureBox.Image = displayImg;
                                    old?.Dispose();
                                }));
                            }
                        }
                        LogDebug("Logo preview loaded.");
                    }
                    catch (Exception imgEx) { LogDebug("Image load error: " + imgEx.Message); }
                    finally { try { File.Delete(tmpPath); } catch { } }
                }
                else LogDebug("Logo could not be downloaded.");
            }
            catch (Exception ex) { LogDebug("Preview error: " + ex.Message); if (logoPictureBox != null) logoPictureBox.Image = null; }
        }

        private async Task<string> DownloadDatabaseFromFtpAsync(string ip, int port)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "app_" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                string ftpUrl = "ftp://" + ip + ":" + port + "/system_data/priv/mms/app.db";
                LogDebug("FTP download: " + ftpUrl);
                var req = (FtpWebRequest)WebRequest.Create(ftpUrl);
                req.Method = WebRequestMethods.Ftp.DownloadFile;
                req.UseBinary = true; req.KeepAlive = false;
                req.Credentials = new NetworkCredential("anonymous", "anonymous@");
                using (var resp = (FtpWebResponse)await req.GetResponseAsync())
                using (var rs   = resp.GetResponseStream())
                using (var fs   = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    await rs.CopyToAsync(fs);
                LogDebug("Download complete.");
                return tmp;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                LogDebug("FTP download failed: " + ex.Message);
                throw new Exception("FTP download failed: " + ex.Message, ex);
            }
        }

        private async Task UploadFileToFtpAsync(string ip, int port, string localPath, string remotePath)
        {
            string ftpUrl = "ftp://" + ip + ":" + port + "/" + remotePath.TrimStart('/');
            LogDebug("FTP upload: " + ftpUrl);
            var req = (FtpWebRequest)WebRequest.Create(ftpUrl);
            req.Method = WebRequestMethods.Ftp.UploadFile;
            req.UseBinary = true; req.KeepAlive = false;
            req.Credentials = new NetworkCredential("anonymous", "anonymous@");
            using (var fs = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                req.ContentLength = fs.Length;
                using (var ws = await req.GetRequestStreamAsync())
                    await fs.CopyToAsync(ws);
            }
            using (var resp = (FtpWebResponse)await req.GetResponseAsync())
                LogDebug("Upload done. Status: " + (resp.StatusDescription?.Trim() ?? ""));
        }

        private async Task<string> DownloadImageFromFtpAsync(string ip, int port, string remotePath)
        {
            string tmp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + Path.GetExtension(remotePath));
            try
            {
                string ftpUrl = "ftp://" + ip + ":" + port + "/" + remotePath;
                LogDebug("Image download: " + ftpUrl);
                var req = (FtpWebRequest)WebRequest.Create(ftpUrl);
                req.Method = WebRequestMethods.Ftp.DownloadFile;
                req.UseBinary = true; req.KeepAlive = false;
                req.Credentials = new NetworkCredential("anonymous", "anonymous@");
                using (var resp = (FtpWebResponse)await req.GetResponseAsync())
                using (var rs   = resp.GetResponseStream())
                using (var fs   = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    await rs.CopyToAsync(fs);
                return tmp;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                LogDebug("Image download failed: " + ex.Message);
                throw new Exception("FTP image download failed: " + ex.Message, ex);
            }
        }

        private async Task ReadSqliteDatabaseAndPopulateGridAsync(string dbPath)
        {
            SetupGridColumns();
            try
            {
                if (!File.Exists(dbPath)) throw new Exception("DB file not found");
                LogDebug("Opening database...");

                bool ok = false;
                try { Assembly.Load("System.Data.SQLite"); ok = true; LogDebug("SQLite found."); }
                catch { LogDebug("SQLite assembly not found."); }

                if (ok)
                {
                    try
                    {
                        Type connType = Type.GetType("System.Data.SQLite.SQLiteConnection, System.Data.SQLite");
                        Type cmdType  = Type.GetType("System.Data.SQLite.SQLiteCommand, System.Data.SQLite");
                        Type rdType   = Type.GetType("System.Data.SQLite.SQLiteDataReader, System.Data.SQLite");
                        if (connType == null || cmdType == null || rdType == null)
                            throw new Exception("SQLite types not found");

                        object conn = Activator.CreateInstance(connType, "Data Source=" + dbPath + ";Version=3;Pooling=False;");
                        connType.GetMethod("Open").Invoke(conn, null);
                        try
                        {
                            string query = "SELECT conceptName, logoImageInfo, description FROM tbl_conceptmetadata ORDER BY conceptName ASC";
                            LogDebug("Query: " + query);
                            object cmd = Activator.CreateInstance(cmdType, query, conn);
                            try
                            {
                                object rd  = cmdType.GetMethod("ExecuteReader", Type.EmptyTypes).Invoke(cmd, null);
                                try
                                {
                                    EnsureMasterTableColumns();
                                    masterGameTable.Rows.Clear();
                                    int rows = 0;
                                    while ((bool)rd.GetType().GetMethod("Read").Invoke(rd, null))
                                    {
                                        string game = rd.GetType().GetMethod("GetValue", new[] { typeof(int) }).Invoke(rd, new object[] { 0 })?.ToString() ?? "";
                                        string logo = rd.GetType().GetMethod("GetValue", new[] { typeof(int) }).Invoke(rd, new object[] { 1 })?.ToString() ?? "";
                                        string desc = rd.GetType().GetMethod("GetValue", new[] { typeof(int) }).Invoke(rd, new object[] { 2 })?.ToString() ?? "";
                                        masterGameTable.Rows.Add(game, logo, desc);
                                        rows++;
                                    }
                                    LogDebug("Read " + rows + " rows.");
                                    ApplyTableFilter();
                                }
                                finally
                                {
                                    rd.GetType().GetMethod("Close")?.Invoke(rd, null);
                                    rd.GetType().GetMethod("Dispose")?.Invoke(rd, null);
                                }
                            }
                            finally
                            {
                                cmdType.GetMethod("Dispose")?.Invoke(cmd, null);
                            }
                        }
                        finally
                        {
                            connType.GetMethod("Close")?.Invoke(conn, null);
                            connType.GetMethod("Dispose")?.Invoke(conn, null);
                            connType.GetMethod("ClearAllPools", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
                            GC.Collect();
                            GC.WaitForPendingFinalizers();
                        }
                    }
                    catch (Exception sqlEx)
                    {
                        LogDebug("SQLite error: " + sqlEx.Message);
                        MessageBox.Show("SQLite error: " + sqlEx.Message + "\n\nInstall System.Data.SQLite via NuGet.\nShowing sample data.", "SQLite Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        PopulateSampleData();
                    }
                }
                else
                {
                    MessageBox.Show("SQLite not available. Install System.Data.SQLite via NuGet.\nShowing sample data.", "SQLite Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    PopulateSampleData();
                }
            }
            catch (Exception ex)
            {
                LogDebug("DB read error: " + ex.Message);
                MessageBox.Show("Error reading DB: " + ex.Message + "\nShowing sample data.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                PopulateSampleData();
            }
        }

        private async Task<int> UpdateLogoInDatabaseAsync(string dbPath, string conceptName, string newLogoPath)
        {
            if (!File.Exists(dbPath)) throw new Exception("DB file not found");

            bool ok = false;
            try { Assembly.Load("System.Data.SQLite"); ok = true; } catch { }
            if (!ok) throw new Exception("SQLite not available. Install System.Data.SQLite.");

            Type connType = Type.GetType("System.Data.SQLite.SQLiteConnection, System.Data.SQLite");
            Type cmdType  = Type.GetType("System.Data.SQLite.SQLiteCommand, System.Data.SQLite");
            if (connType == null || cmdType == null) throw new Exception("SQLite types not found");

            object conn = Activator.CreateInstance(connType, "Data Source=" + dbPath + ";Version=3;Pooling=False;");
            connType.GetMethod("Open").Invoke(conn, null);
            LogDebug("SQLite opened for UPDATE");

            int affected = 0;
            try
            {
                string safeName = conceptName.Replace("'", "''");
                string safePath = newLogoPath.Replace("'", "''");
                string sql = "UPDATE tbl_conceptmetadata SET logoImageInfo = '" + safePath + "' WHERE conceptName = '" + safeName + "'";
                LogDebug("Executing: " + sql);
                object cmd = Activator.CreateInstance(cmdType, sql, conn);
                try
                {
                    affected = (int)cmd.GetType().GetMethod("ExecuteNonQuery", Type.EmptyTypes).Invoke(cmd, null);
                    LogDebug("UPDATE affected " + affected + " row(s)");
                }
                finally
                {
                    cmdType.GetMethod("Dispose")?.Invoke(cmd, null);
                }
            }
            finally
            {
                connType.GetMethod("Close")?.Invoke(conn, null);
                connType.GetMethod("Dispose")?.Invoke(conn, null);
                connType.GetMethod("ClearAllPools", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            return affected;
        }

        private async Task<int> UpdateDescriptionInDatabaseAsync(string dbPath, string conceptName, string newDescription)
        {
            if (!File.Exists(dbPath)) throw new Exception("DB file not found");

            bool ok = false;
            try { Assembly.Load("System.Data.SQLite"); ok = true; } catch { }
            if (!ok) throw new Exception("SQLite not available. Install System.Data.SQLite.");

            Type connType = Type.GetType("System.Data.SQLite.SQLiteConnection, System.Data.SQLite");
            Type cmdType  = Type.GetType("System.Data.SQLite.SQLiteCommand, System.Data.SQLite");
            if (connType == null || cmdType == null) throw new Exception("SQLite types not found");

            object conn = Activator.CreateInstance(connType, "Data Source=" + dbPath + ";Version=3;Pooling=False;");
            connType.GetMethod("Open").Invoke(conn, null);
            LogDebug("SQLite opened for description UPDATE");

            int affected = 0;
            try
            {
                string safeName = conceptName.Replace("'", "''");
                string sql;
                if (string.IsNullOrEmpty(newDescription))
                {
                    sql = "UPDATE tbl_conceptmetadata SET description = NULL WHERE conceptName = '" + safeName + "'";
                }
                else
                {
                    string safeDesc = newDescription.Replace("'", "''");
                    sql = "UPDATE tbl_conceptmetadata SET description = '" + safeDesc + "' WHERE conceptName = '" + safeName + "'";
                }
                LogDebug("Executing: " + sql);
                object cmd = Activator.CreateInstance(cmdType, sql, conn);
                try
                {
                    affected = (int)cmd.GetType().GetMethod("ExecuteNonQuery", Type.EmptyTypes).Invoke(cmd, null);
                    LogDebug("Description UPDATE affected " + affected + " row(s)");
                }
                finally
                {
                    cmdType.GetMethod("Dispose")?.Invoke(cmd, null);
                }
            }
            finally
            {
                connType.GetMethod("Close")?.Invoke(conn, null);
                connType.GetMethod("Dispose")?.Invoke(conn, null);
                connType.GetMethod("ClearAllPools", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            return affected;
        }

        private void PopulateSampleData()
        {
            SetupGridColumns();
            EnsureMasterTableColumns();
            masterGameTable.Rows.Clear();
            string saveDir = string.IsNullOrWhiteSpace(settings.PathToSaveLogos) ? "/user/data/GameLogos/" : settings.PathToSaveLogos.Trim();
            if (!saveDir.StartsWith("/")) saveDir = "/" + saveDir;
            if (!saveDir.EndsWith("/")) saveDir += "/";
            masterGameTable.Rows.Add("Sample Game 1", saveDir + "SampleGame1.png", "First sample game description.");
            masterGameTable.Rows.Add("Sample Game 2", "", "Second sample game with missing logo.");
            masterGameTable.Rows.Add("Sample Game 3", saveDir + "SampleGame3.png", "Third sample game description.");
            masterGameTable.Rows.Add("Sample Game 4", "", "Fourth sample game with missing logo.");
            masterGameTable.Rows.Add("Sample Game 5", saveDir + "SampleGame5.png", "Fifth sample game description.");
            ApplyTableFilter();
        }

        /// <summary>
        /// Strips special chars, keeps letters/digits/spaces/hyphens.
        /// "STAR WARS: Galactic Racer(TM)" becomes "STAR WARS Galactic Racer"
        /// </summary>
        private string SanitizeGameName(string name)
        {
            string s = Regex.Replace(name, @"[^a-zA-Z0-9 \-]", "");
            s = Regex.Replace(s, @" {2,}", " ");
            return s.Trim();
        }

        private string GetCleanFilePath(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return filePath;
            string lower = filePath.ToLowerInvariant();
            int png  = lower.LastIndexOf(".png");
            int jpg  = lower.LastIndexOf(".jpg");
            int jpeg = lower.LastIndexOf(".jpeg");
            int dds  = lower.LastIndexOf(".dds");
            int idx  = Math.Max(Math.Max(png, jpg), Math.Max(jpeg, dds));
            if (idx < 0) return filePath;
            int len = (idx == jpeg) ? 5 : 4;
            return filePath.Substring(0, idx + len);
        }
    }

    // =========================================================================
    // SteamGridDB API Service
    // =========================================================================

    /// <summary>A game result returned by the SteamGridDB autocomplete search.</summary>
    public class SteamGridGame
    {
        public long   Id          { get; set; }
        public string Name        { get; set; } = "";
        public int    ReleaseYear { get; set; }
        public bool   Verified    { get; set; }
    }

    /// <summary>A single logo image result from SteamGridDB.</summary>
    public class SteamGridLogo
    {
        public long   Id       { get; set; }
        public string Url      { get; set; } = "";   // full-resolution PNG
        public string ThumbUrl { get; set; } = "";   // preview thumbnail
        public int    Width    { get; set; }
        public int    Height   { get; set; }
        public string Author   { get; set; } = "";
        public string Style    { get; set; } = "";
    }

    public static class SteamGridDbService
    {
        private const string ApiBase = "https://www.steamgriddb.com/api/v2";

        // Shared HttpClient — reused across calls to avoid socket exhaustion.
        private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };

        // ------------------------------------------------------------------ //
        // Search: find games matching a name query                            //
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Searches SteamGridDB for games matching <paramref name="query"/>.
        /// Returns an ordered list (best match first). Throws <see cref="Exception"/>
        /// with a user-readable message on any failure.
        /// </summary>
        public static async Task<List<SteamGridGame>> SearchGameAsync(string query, string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("No SteamGridDB API key configured. Please add your key in Settings.");

            string encoded = Uri.EscapeDataString(query.Trim());
            string url     = $"{ApiBase}/search/autocomplete/{encoded}";

            using var request = BuildRequest(HttpMethod.Get, url, apiKey);
            HttpResponseMessage response;
            try   { response = await _http.SendAsync(request); }
            catch (Exception ex) { throw new Exception($"Network error contacting SteamGridDB: {ex.Message}"); }

            string body = await response.Content.ReadAsStringAsync();
            ThrowIfApiError(response.StatusCode, body);

            var root = JsonNode.Parse(body);
            var data = root?["data"]?.AsArray();
            if (data == null)
                throw new Exception("Unexpected response from SteamGridDB (no data field).");

            var results = new List<SteamGridGame>();
            foreach (var node in data)
            {
                if (node == null) continue;
                int year = 0;
                try
                {
                    long epoch = node["release_date"]?.GetValue<long>() ?? 0;
                    if (epoch > 0)
                        year = DateTimeOffset.FromUnixTimeSeconds(epoch).Year;
                }
                catch { /* field absent or not a number — leave year = 0 */ }
                results.Add(new SteamGridGame
                {
                    Id          = node["id"]?.GetValue<long>() ?? 0,
                    Name        = node["name"]?.GetValue<string>() ?? "",
                    ReleaseYear = year,
                    Verified    = node["verified"]?.GetValue<bool>() ?? false
                });
            }
            return results;
        }

        // ------------------------------------------------------------------ //
        // Logos: list all logos for a given SteamGridDB game ID              //
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Returns all static PNG logos for the given SteamGridDB game ID.
        /// Throws <see cref="Exception"/> with a user-readable message on failure.
        /// </summary>
        public static async Task<List<SteamGridLogo>> GetLogosAsync(long gameId, string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new Exception("No SteamGridDB API key configured. Please add your key in Settings.");

            string url = $"{ApiBase}/logos/game/{gameId}?types=static&nsfw=false&mimes=image%2Fpng";

            using var request = BuildRequest(HttpMethod.Get, url, apiKey);
            HttpResponseMessage response;
            try   { response = await _http.SendAsync(request); }
            catch (Exception ex) { throw new Exception($"Network error contacting SteamGridDB: {ex.Message}"); }

            string body = await response.Content.ReadAsStringAsync();
            ThrowIfApiError(response.StatusCode, body);

            var root = JsonNode.Parse(body);
            var data = root?["data"]?.AsArray();
            if (data == null)
                throw new Exception("Unexpected response from SteamGridDB (no data field).");

            var logos = new List<SteamGridLogo>();
            foreach (var node in data)
            {
                if (node == null) continue;
                string? authorName = node["author"]?["name"]?.GetValue<string>() ?? "";
                logos.Add(new SteamGridLogo
                {
                    Id       = node["id"]?.GetValue<long>() ?? 0,
                    Url      = node["url"]?.GetValue<string>()   ?? "",
                    ThumbUrl = node["thumb"]?.GetValue<string>() ?? "",
                    Width    = (int)(node["width"]?.GetValue<double>()  ?? 0),
                    Height   = (int)(node["height"]?.GetValue<double>() ?? 0),
                    Author   = authorName ?? "",
                    Style    = node["style"]?.GetValue<string>() ?? ""
                });
            }
            return logos;
        }

        // ------------------------------------------------------------------ //
        // Download: fetch a logo URL and save to a local temp file           //
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Downloads the logo at <paramref name="logoUrl"/> and saves it to
        /// <c>%TEMP%\PS5_Logo_Changer\&lt;sanitizedGameName&gt;_sgdb.png</c>.
        /// Returns the full local file path.
        /// </summary>
        public static async Task<string> DownloadLogoToTempAsync(string logoUrl, string sanitizedGameName)
        {
            if (string.IsNullOrWhiteSpace(logoUrl))
                throw new Exception("Logo URL is empty.");

            string tempDir = Path.Combine(Path.GetTempPath(), "PS5_Logo_Changer");
            Directory.CreateDirectory(tempDir);

            // Sanitize the filename portion so it is safe on disk.
            string safeFile = Regex.Replace(sanitizedGameName, @"[^a-zA-Z0-9_\-]", "_");
            string destPath = Path.Combine(tempDir, safeFile + "_sgdb.png");

            using var response = await _http.GetAsync(logoUrl);
            if (!response.IsSuccessStatusCode)
                throw new Exception($"Failed to download logo ({(int)response.StatusCode}).");

            byte[] bytes = await response.Content.ReadAsByteArrayAsync();
            await File.WriteAllBytesAsync(destPath, bytes);
            return destPath;
        }

        // ------------------------------------------------------------------ //
        // Helpers                                                              //
        // ------------------------------------------------------------------ //

        private static HttpRequestMessage BuildRequest(HttpMethod method, string url, string apiKey)
        {
            var req = new HttpRequestMessage(method, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return req;
        }

        /// <summary>Inspects the HTTP status and JSON errors array; throws with a readable message.</summary>
        private static void ThrowIfApiError(HttpStatusCode statusCode, string body)
        {
            if (statusCode == HttpStatusCode.OK) return;

            // Try to extract the first error string from {"errors":["..."]}
            string detail = "";
            try
            {
                var root = JsonNode.Parse(body);
                var errors = root?["errors"]?.AsArray();
                if (errors != null && errors.Count > 0)
                    detail = errors[0]?.GetValue<string>() ?? "";
            }
            catch { }

            string msg = (int)statusCode switch
            {
                401 => "SteamGridDB rejected the API key — please check it in Settings.",
                403 => "SteamGridDB access forbidden (403).",
                404 => "SteamGridDB found nothing for that search (404).",
                429 => "SteamGridDB rate limit hit — please wait a moment and try again.",
                _   => string.IsNullOrEmpty(detail)
                           ? $"SteamGridDB returned HTTP {(int)statusCode}."
                           : $"SteamGridDB error: {detail} (HTTP {(int)statusCode})."
            };
            throw new Exception(msg);
        }
    }

    // =========================================================================
    // SteamGridDB Logo Picker  (Phase 4 — full implementation)
    // =========================================================================
    public class SteamGridLogoPickerForm : Form
    {
        // ---- Colours matching the main app dark theme ----
        private static readonly Color BgDark      = Color.FromArgb(18,  22,  31);
        private static readonly Color BgPanel     = Color.FromArgb(24,  30,  40);
        private static readonly Color BgCard      = Color.FromArgb(30,  37,  50);
        private static readonly Color BorderNorm  = Color.FromArgb(46,  56,  70);
        private static readonly Color BorderSel   = Color.FromArgb(45, 135, 245);
        private static readonly Color TextPrim    = Color.FromArgb(235, 240, 248);
        private static readonly Color TextMuted   = Color.FromArgb(138, 153, 173);
        private static readonly Color BtnBlue     = Color.FromArgb(45,  135, 245);
        private static readonly Color BtnDark     = Color.FromArgb(34,  41,  54);

        private const int CardW  = 260;   // card width
        private const int CardH  = 175;   // card height  (thumb + label)
        private const int ThumbW = 244;   // thumb fills card width minus padding
        private const int ThumbH = 135;   // thumb height — wide aspect for logos
        private const int Pad    = 8;     // uniform inner padding

        public SteamGridLogo? SelectedLogo { get; private set; }

        private readonly List<SteamGridLogo> _logos;
        private Panel? _selectedCard = null;
        private Button _selectBtn;

        public SteamGridLogoPickerForm(string gameName, List<SteamGridLogo> logos)
        {
            _logos = logos;

            // ---- Form chrome ----
            Text            = $"SteamGridDB Logos  —  {gameName}";
            Size            = new Size(940, 620);
            MinimumSize     = new Size(700, 480);
            StartPosition   = FormStartPosition.CenterParent;
            BackColor       = BgDark;
            FormBorderStyle = FormBorderStyle.Sizable;
            Font            = new Font("Segoe UI", 9F);

            BuildUI(gameName, logos);
        }

        // -----------------------------------------------------------------
        private void BuildUI(string gameName, List<SteamGridLogo> logos)
        {
            // ---- Header ----
            var header = new Panel {
                Dock = DockStyle.Top, Height = 56, BackColor = Color.FromArgb(20, 25, 34)
            };
            header.Paint += (s, e) => {
                using var pen = new Pen(BorderNorm, 1);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var titleLbl = new Label {
                Text      = $"Select a Logo for  \"{gameName}\"",
                Font      = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = TextPrim,
                BackColor = Color.Transparent,
                AutoSize  = true,
                Location  = new Point(16, 14)
            };
            var countLbl = new Label {
                Text      = $"{logos.Count} result{(logos.Count == 1 ? "" : "s")} found",
                Font      = new Font("Segoe UI", 9F),
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                AutoSize  = true
            };
            countLbl.Location = new Point(header.Width - countLbl.Width - 16, 19);
            countLbl.Anchor   = AnchorStyles.Top | AnchorStyles.Right;
            header.Controls.Add(titleLbl);
            header.Controls.Add(countLbl);

            // ---- Scrollable card area ----
            var flow = new FlowLayoutPanel {
                Dock          = DockStyle.Fill,
                AutoScroll    = true,
                BackColor     = BgDark,
                Padding       = new Padding(10),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents  = true
            };

            // ---- Footer (buttons) ----
            var footer = new Panel {
                Dock      = DockStyle.Bottom,
                Height    = 56,
                BackColor = Color.FromArgb(20, 25, 34)
            };
            footer.Paint += (s, e) => {
                using var pen = new Pen(BorderNorm, 1);
                e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            _selectBtn = new Button {
                Text      = "Select Logo",
                Width     = 130,
                Height    = 34,
                FlatStyle = FlatStyle.Flat,
                Font      = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = BtnBlue,
                Enabled   = false,
                Anchor    = AnchorStyles.Right | AnchorStyles.Top
            };
            _selectBtn.FlatAppearance.BorderSize         = 1;
            _selectBtn.FlatAppearance.BorderColor        = Color.FromArgb(90, 170, 255);
            _selectBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(65, 155, 255);
            _selectBtn.Location = new Point(footer.Width - _selectBtn.Width - 16, 11);
            _selectBtn.Click   += (s, e) => { DialogResult = DialogResult.OK; Close(); };

            var cancelBtn = new Button {
                Text      = "Cancel",
                Width     = 100,
                Height    = 34,
                FlatStyle = FlatStyle.Flat,
                Font      = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = TextPrim,
                BackColor = BtnDark,
                Anchor    = AnchorStyles.Right | AnchorStyles.Top
            };
            cancelBtn.FlatAppearance.BorderSize         = 1;
            cancelBtn.FlatAppearance.BorderColor        = BorderNorm;
            cancelBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 56, 72);
            cancelBtn.Location = new Point(footer.Width - _selectBtn.Width - cancelBtn.Width - 28, 11);
            cancelBtn.Click   += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            footer.Controls.Add(_selectBtn);
            footer.Controls.Add(cancelBtn);
            footer.Resize += (s, e) => {
                _selectBtn.Location = new Point(footer.Width - _selectBtn.Width - 16, 11);
                cancelBtn.Location  = new Point(footer.Width - _selectBtn.Width - cancelBtn.Width - 28, 11);
            };

            // ---- Build cards (placeholders first, thumbnails load async) ----
            foreach (var logo in logos)
            {
                var card = BuildCard(logo);
                flow.Controls.Add(card);
            }

            // ---- Assemble ----
            Controls.Add(flow);
            Controls.Add(header);
            Controls.Add(footer);

            // ---- Load thumbnails asynchronously after form shows ----
            Shown += async (s, e) => await LoadThumbnailsAsync(flow, logos);
        }

        // -----------------------------------------------------------------
        private Panel BuildCard(SteamGridLogo logo)
        {
            var card = new Panel {
                Width     = CardW,
                Height    = CardH,
                BackColor = BgCard,
                Margin    = new Padding(6),
                Cursor    = Cursors.Hand,
                Tag       = logo
            };

            // ---- Border + selection highlight drawn via Paint ----
            card.Paint += (s, e) => {
                bool isSel = _selectedCard == card;
                // Outer border
                using var pen = new Pen(isSel ? BorderSel : BorderNorm, isSel ? 2 : 1);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                // Subtle blue tint fill when selected
                if (isSel)
                {
                    using var hlBrush = new SolidBrush(Color.FromArgb(18, 45, 135, 245));
                    e.Graphics.FillRectangle(hlBrush, 1, 1, card.Width - 2, card.Height - 2);
                    // Blue accent bar along the bottom edge
                    using var barBrush = new SolidBrush(BorderSel);
                    e.Graphics.FillRectangle(barBrush, 2, card.Height - 4, card.Width - 4, 3);
                }
            };

            // ---- Thumbnail (top, full card width minus padding) ----
            var thumb = new PictureBox {
                Width     = ThumbW,
                Height    = ThumbH,
                Location  = new Point(Pad, Pad),
                BackColor = Color.FromArgb(20, 25, 34),
                SizeMode  = PictureBoxSizeMode.Zoom,
                Name      = "thumb"
            };
            thumb.Paint += (s, e) => {
                using var pen = new Pen(BorderNorm, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, thumb.Width - 1, thumb.Height - 1);
                if (thumb.Image == null)
                {
                    var r   = new Rectangle(0, 0, thumb.Width, thumb.Height);
                    var fmt = new StringFormat { Alignment = StringAlignment.Center,
                                                LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString("Loading...", new Font("Segoe UI", 8F),
                        new SolidBrush(TextMuted), r, fmt);
                }
            };

            // ---- Dimensions label (centred below thumbnail) ----
            int lblY   = Pad + ThumbH + 6;
            int lblH   = CardH - lblY - Pad;
            var dimLbl = new Label {
                Text      = $"{logo.Width} × {logo.Height}",
                Font      = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                AutoSize  = false,
                Width     = ThumbW,
                Height    = lblH,
                Location  = new Point(Pad, lblY),
                TextAlign = ContentAlignment.MiddleCenter
            };

            card.Controls.Add(thumb);
            card.Controls.Add(dimLbl);

            // ---- Selection logic ----
            void SelectThis()
            {
                var prev = _selectedCard;
                _selectedCard = card;
                SelectedLogo  = (SteamGridLogo)card.Tag!;
                _selectBtn.Enabled = true;

                prev?.Invalidate();
                card.Invalidate();
            }

            card.Click   += (s, e) => SelectThis();
            thumb.Click  += (s, e) => SelectThis();
            dimLbl.Click += (s, e) => SelectThis();

            // Double-click confirms immediately
            card.DoubleClick  += (s, e) => { SelectThis(); DialogResult = DialogResult.OK; Close(); };
            thumb.DoubleClick += (s, e) => { SelectThis(); DialogResult = DialogResult.OK; Close(); };

            // ---- Hover highlight ----
            void OnEnter(object? s, EventArgs e)
            {
                if (_selectedCard != card) { card.BackColor = Color.FromArgb(36, 44, 58); card.Invalidate(); }
            }
            void OnLeave(object? s, EventArgs e)
            {
                if (_selectedCard != card) { card.BackColor = BgCard; card.Invalidate(); }
            }

            card.MouseEnter  += OnEnter;
            thumb.MouseEnter += OnEnter;
            dimLbl.MouseEnter += OnEnter;
            card.MouseLeave  += (s, e) => {
                if (!card.ClientRectangle.Contains(card.PointToClient(Cursor.Position)))
                    OnLeave(s, e);
            };

            return card;
        }

        // -----------------------------------------------------------------
        private async Task LoadThumbnailsAsync(FlowLayoutPanel flow, List<SteamGridLogo> logos)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var cards = flow.Controls.OfType<Panel>().ToList();

            for (int i = 0; i < cards.Count && i < logos.Count; i++)
            {
                if (IsDisposed) break;
                var logo = logos[i];
                var card = cards[i];
                if (string.IsNullOrEmpty(logo.ThumbUrl)) continue;

                try
                {
                    byte[] data  = await http.GetByteArrayAsync(logo.ThumbUrl);
                    using var ms = new MemoryStream(data);
                    var img = Image.FromStream(ms);

                    if (!IsDisposed && card.IsHandleCreated)
                    {
                        card.Invoke((Action)(() => {
                            var tb = card.Controls.Find("thumb", false).FirstOrDefault() as PictureBox;
                            if (tb != null) { tb.Image = img; tb.Invalidate(); }
                        }));
                    }
                }
                catch { /* thumbnail failed — placeholder stays */ }
            }
        }
    }

    public class AppSettings
    {
        public string FtpIpAddress { get; set; } = "";
        public int FtpPort { get; set; } = 2121;
        public string PathToSaveLogos { get; set; } = "/user/data/GameLogos/";

        // API Setup
        public bool ScreenScraperEnabled { get; set; } = false;
        public string ScreenScraperUsername { get; set; } = "";
        public string ScreenScraperPassword { get; set; } = "";

        public bool LaunchboxEnabled { get; set; } = false;

        public bool SteamGridDbEnabled { get; set; } = false;
        public string SteamGridDbApiKey { get; set; } = "";

        private static string GetConfigDirectory()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PS5-Logo-Changer");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                try
                {
                    string oldDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PS5-Customizing-Utility");
                    string oldPath = Path.Combine(oldDir, "settings.json");
                    string newPath = Path.Combine(dir, "settings.json");
                    if (File.Exists(oldPath) && !File.Exists(newPath))
                    {
                        File.Copy(oldPath, newPath);
                    }
                }
                catch { }
            }
            return dir;
        }

        private static string GetConfigPath()
        {
            return Path.Combine(GetConfigDirectory(), "settings.json");
        }

        public static AppSettings Load()
        {
            try
            {
                string path = GetConfigPath();
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null) return loaded;
                }
            }
            catch { }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                string path = GetConfigPath();
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, json);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save settings: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
