using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MicDotMixer
{
    public sealed class SettingsHubForm : Form
    {
        private readonly string[] _skinNames;
        private readonly Func<int, Bitmap> _renderThumb;
        private readonly Action<int> _onSelectTheme;
        private readonly Action<int> _onResizeLength;
        private readonly Action<bool> _onToggleRhythm;
        private readonly Action<Keys> _onBindKey;
        private readonly Action _onOpenMixer;
        private readonly Action _onToggleMic;

        private int _currentTheme;
        private int _currentLength;
        private bool _rhythmEnabled;
        private Keys _currentKey;
        private readonly Label _lenValLabel;
        private readonly TrackBar _lenSlider;
        private readonly CheckBox _rhythmCheck;
        private readonly ComboBox _keyBox;
        private readonly Panel _gridPanel;
        private readonly Button[] _skinButtons;

        public SettingsHubForm(
            string[] skinNames,
            int initialTheme,
            int initialLength,
            bool initialRhythm,
            Keys initialKey,
            Func<int, Bitmap> renderThumb,
            Action<int> onSelectTheme,
            Action<int> onResizeLength,
            Action<bool> onToggleRhythm,
            Action<Keys> onBindKey,
            Action onOpenMixer,
            Action onToggleMic)
        {
            _skinNames = skinNames;
            _currentTheme = initialTheme;
            _currentLength = initialLength;
            _rhythmEnabled = initialRhythm;
            _currentKey = initialKey;
            _renderThumb = renderThumb;
            _onSelectTheme = onSelectTheme;
            _onResizeLength = onResizeLength;
            _onToggleRhythm = onToggleRhythm;
            _onBindKey = onBindKey;
            _onOpenMixer = onOpenMixer;
            _onToggleMic = onToggleMic;

            AutoScaleMode = AutoScaleMode.None;
            Text = "MicDot 2.0 · 控制中心";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(640, 560);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(245, 247, 251);

            // Header bar
            var lblTitle = new Label
            {
                Text = "MicDot 2.0 控制台",
                Font = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold),
                ForeColor = Color.FromArgb(18, 26, 40),
                Location = new Point(26, 20),
                AutoSize = true
            };
            Controls.Add(lblTitle);

            var lblSub = new Label
            {
                Text = "全局一键闭麦 · 音乐律动 · 应用分控混音 · 12 款主题皮肤",
                Font = new Font("Microsoft YaHei UI", 9.2f),
                ForeColor = Color.FromArgb(100, 114, 134),
                Location = new Point(28, 52),
                AutoSize = true
            };
            Controls.Add(lblSub);

            var btnMixer = MakePrimaryButton("打开分控混音", new Point(478, 24), new Size(132, 36), Color.FromArgb(0, 122, 255));
            btnMixer.Click += delegate { if (_onOpenMixer != null) _onOpenMixer(); };
            Controls.Add(btnMixer);

            // Quick controls card
            var ctrlCard = new Panel
            {
                Location = new Point(26, 88),
                Size = new Size(584, 110),
                BackColor = Color.White
            };
            ctrlCard.Paint += DrawCardBorder;
            Controls.Add(ctrlCard);

            var lblKey = new Label { Text = "闭麦快捷键", Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 40, 56), Location = new Point(20, 20), AutoSize = true };
            ctrlCard.Controls.Add(lblKey);

            _keyBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(108, 16),
                Width = 92
            };
            foreach (var k in new[] { Keys.F8, Keys.F9, Keys.F10, Keys.F11 }) _keyBox.Items.Add(k.ToString());
            _keyBox.SelectedItem = initialKey.ToString();
            if (_keyBox.SelectedIndex < 0) _keyBox.SelectedIndex = 0;
            _keyBox.SelectedIndexChanged += delegate
            {
                Keys parsed;
                if (Enum.TryParse(_keyBox.SelectedItem.ToString(), out parsed) && _onBindKey != null)
                {
                    _currentKey = parsed;
                    _onBindKey(parsed);
                }
            };
            ctrlCard.Controls.Add(_keyBox);

            var btnMicNow = MakePrimaryButton("立即切换开/闭麦", new Point(220, 13), new Size(146, 32), Color.FromArgb(16, 185, 129));
            btnMicNow.Click += delegate { if (_onToggleMic != null) _onToggleMic(); };
            ctrlCard.Controls.Add(btnMicNow);

            _rhythmCheck = new CheckBox
            {
                Text = "系统声音律动光圈",
                Checked = initialRhythm,
                Font = new Font("Microsoft YaHei UI", 9.5f),
                ForeColor = Color.FromArgb(30, 40, 56),
                Location = new Point(392, 18),
                AutoSize = true
            };
            _rhythmCheck.CheckedChanged += delegate
            {
                _rhythmEnabled = _rhythmCheck.Checked;
                if (_onToggleRhythm != null) _onToggleRhythm(_rhythmEnabled);
            };
            ctrlCard.Controls.Add(_rhythmCheck);

            var lblLen = new Label { Text = "胶囊长度", Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 40, 56), Location = new Point(20, 66), AutoSize = true };
            ctrlCard.Controls.Add(lblLen);

            _lenSlider = new TrackBar
            {
                Minimum = 280,
                Maximum = 480,
                TickFrequency = 20,
                Value = Math.Max(280, Math.Min(480, initialLength)),
                Location = new Point(104, 58),
                Size = new Size(390, 38),
                BackColor = Color.White
            };
            _lenValLabel = new Label
            {
                Text = _lenSlider.Value + " px",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 122, 255),
                Location = new Point(506, 66),
                AutoSize = true
            };
            _lenSlider.Scroll += delegate
            {
                _currentLength = _lenSlider.Value;
                _lenValLabel.Text = _currentLength + " px";
                if (_onResizeLength != null) _onResizeLength(_currentLength);
            };
            ctrlCard.Controls.Add(_lenSlider);
            ctrlCard.Controls.Add(_lenValLabel);

            // Skin gallery header
            var lblSkin = new Label
            {
                Text = "主题皮肤（含 3 款动态发丝二次元角色 · 分控混音自动联动配色）",
                Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 34, 50),
                Location = new Point(26, 214),
                AutoSize = true
            };
            Controls.Add(lblSkin);

            _gridPanel = new Panel
            {
                Location = new Point(26, 242),
                Size = new Size(584, 266),
                BackColor = Color.White,
                Padding = new Padding(12)
            };
            _gridPanel.Paint += DrawCardBorder;
            Controls.Add(_gridPanel);

            _skinButtons = new Button[skinNames.Length];
            int cols = 4;
            int bw = 132, bh = 74, gx = 10, gy = 10;
            for (int i = 0; i < skinNames.Length; i++)
            {
                int idx = i;
                int r = i / cols, c = i % cols;
                var btn = new Button
                {
                    Location = new Point(12 + c * (bw + gx), 12 + r * (bh + gy)),
                    Size = new Size(bw, bh),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = (i == initialTheme) ? Color.FromArgb(232, 243, 255) : Color.FromArgb(248, 250, 253),
                    Text = ShortName(skinNames[i]),
                    Font = new Font("Microsoft YaHei UI", 8.5f, i == initialTheme ? FontStyle.Bold : FontStyle.Regular),
                    ForeColor = i == initialTheme ? Color.FromArgb(0, 108, 224) : Color.FromArgb(46, 58, 76),
                    TextAlign = ContentAlignment.BottomCenter,
                    ImageAlign = ContentAlignment.TopCenter,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = i == initialTheme ? 2 : 1;
                btn.FlatAppearance.BorderColor = i == initialTheme ? Color.FromArgb(0, 122, 255) : Color.FromArgb(218, 226, 238);
                if (_renderThumb != null)
                {
                    try { btn.Image = _renderThumb(i); } catch { }
                }
                btn.Click += delegate
                {
                    SyncState(idx, _currentLength, _rhythmEnabled, _currentKey);
                    if (_onSelectTheme != null) _onSelectTheme(idx);
                };
                _skinButtons[i] = btn;
                _gridPanel.Controls.Add(btn);
            }

            DwmRound.Apply(Handle);
        }

        public void SyncState(int theme, int length, bool rhythm, Keys key)
        {
            _currentTheme = theme;
            _currentLength = Math.Max(280, Math.Min(480, length));
            _rhythmEnabled = rhythm;
            _currentKey = key;

            if (_lenSlider.Value != _currentLength) _lenSlider.Value = _currentLength;
            _lenValLabel.Text = _currentLength + " px";
            if (_rhythmCheck.Checked != rhythm) _rhythmCheck.Checked = rhythm;
            if (_keyBox.Items.Contains(key.ToString())) _keyBox.SelectedItem = key.ToString();

            for (int i = 0; i < _skinButtons.Length; i++)
            {
                bool active = (i == theme);
                var btn = _skinButtons[i];
                btn.BackColor = active ? Color.FromArgb(232, 243, 255) : Color.FromArgb(248, 250, 253);
                btn.ForeColor = active ? Color.FromArgb(0, 108, 224) : Color.FromArgb(46, 58, 76);
                btn.Font = new Font("Microsoft YaHei UI", 8.5f, active ? FontStyle.Bold : FontStyle.Regular);
                btn.FlatAppearance.BorderSize = active ? 2 : 1;
                btn.FlatAppearance.BorderColor = active ? Color.FromArgb(0, 122, 255) : Color.FromArgb(218, 226, 238);
            }
        }

        private static string ShortName(string full)
        {
            int idx = full.IndexOf('·');
            return idx > 0 ? full.Substring(0, idx).Trim() : full;
        }

        private static Button MakePrimaryButton(string text, Point loc, Size sz, Color bg)
        {
            var btn = new Button
            {
                Text = text,
                Location = loc,
                Size = sz,
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private static void DrawCardBorder(object sender, PaintEventArgs e)
        {
            var c = sender as Control;
            if (c == null) return;
            using (var pen = new Pen(Color.FromArgb(216, 224, 236), 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
            }
        }
    }
}
