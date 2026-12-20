using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace VugarPrepar3d
{
    public partial class Form1 : Form
    {
        static readonly Color Bg = Color.FromArgb(18, 22, 30), Card = Color.FromArgb(28, 34, 46),
            Accent = Color.FromArgb(56, 189, 248), TextCol = Color.FromArgb(230, 236, 245),
            Muted = Color.FromArgb(130, 144, 165), Ok = Color.FromArgb(52, 211, 153), Bad = Color.FromArgb(248, 113, 113);

        readonly SimService _sim = new SimService();
        readonly VoiceService _voice = new VoiceService();
        readonly Timer _retry = new Timer { Interval = 3000 };
        readonly Timer _broadcast = new Timer();

        Label _status, _dot, _wind, _temp, _qnh, _vis, _precip, _alt;
        TextBox _report;
        ComboBox _voiceBox;
        TrackBar _rate, _vol;
        NumericUpDown _interval;
        CheckBox _auto, _alerts, _inHg;
        Button _speakNow, _stop;

        WeatherData _last, _spoken;

        public Form1()
        {
            InitializeComponent();
            Text = "P3D Weather Voice";
            ClientSize = new Size(940, 600);
            MinimumSize = new Size(900, 580);
            BackColor = Bg; ForeColor = TextCol;
            Font = new Font("Segoe UI", 10f);
            StartPosition = FormStartPosition.CenterScreen;
            BuildUi();

            _sim.Connected += () => SetStatus(true);
            _sim.Disconnected += () => SetStatus(false);
            _sim.WeatherReceived += OnWeather;

            _retry.Tick += (s, e) => _sim.TryConnect(Handle);
            _broadcast.Tick += (s, e) => { if (_last != null) Announce(); };
            Shown += (s, e) => { _retry.Start(); _sim.TryConnect(Handle); };
            FormClosing += (s, e) => { _sim.Dispose(); _voice.Dispose(); };
        }

        void BuildUi()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 70, Padding = new Padding(24, 0, 24, 0) };
            var title = new Label
            {
                Text = "WEATHER VOICE",
                Font = new Font("Segoe UI Semibold", 18f),
                ForeColor = TextCol,
                AutoSize = true,
                Location = new Point(24, 12)
            };
            var sub = new Label { Text = "Prepar3D live weather • spoken ATIS", ForeColor = Muted, AutoSize = true, Location = new Point(26, 42) };
            _dot = new Label { Text = "●", ForeColor = Bad, Font = new Font("Segoe UI", 14f), AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _status = new Label { Text = "Waiting for simulator…", ForeColor = Muted, AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            header.Controls.AddRange(new Control[] { title, sub, _dot, _status });
            header.Resize += (s, e) => { _status.Location = new Point(header.Width - _status.Width - 24, 26); _dot.Location = new Point(_status.Left - 26, 20); };
            _status.SizeChanged += (s, e) => header.PerformLayout();

            var grid = new TableLayoutPanel { Dock = DockStyle.Top, Height = 200, ColumnCount = 3, RowCount = 2, Padding = new Padding(18, 4, 18, 4) };
            for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            for (int i = 0; i < 2; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            grid.Controls.Add(Tile("WIND", out _wind), 0, 0);
            grid.Controls.Add(Tile("TEMPERATURE", out _temp), 1, 0);
            grid.Controls.Add(Tile("PRESSURE (QNH)", out _qnh), 2, 0);
            grid.Controls.Add(Tile("VISIBILITY", out _vis), 0, 1);
            grid.Controls.Add(Tile("PRECIPITATION", out _precip), 1, 1);
            grid.Controls.Add(Tile("ALTITUDE", out _alt), 2, 1);

            var lower = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 10, 24, 20) };

            var side = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Card, Padding = new Padding(16) };
            int y = 12;
            side.Controls.Add(Caption("VOICE", ref y));
            _voiceBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Left = 16, Top = y, Width = 266, FlatStyle = FlatStyle.Flat, BackColor = Bg, ForeColor = TextCol };
            _voiceBox.Items.AddRange(_voice.Voices.Cast<object>().ToArray());
            if (_voiceBox.Items.Count > 0) _voiceBox.SelectedIndex = 0;
            _voiceBox.SelectedIndexChanged += (s, e) => _voice.SetVoice(_voiceBox.Text);
            side.Controls.Add(_voiceBox); y += 38;

            side.Controls.Add(Caption("SPEED", ref y));
            _rate = new TrackBar { Minimum = -5, Maximum = 5, Value = -1, Left = 10, Top = y, Width = 276, TickStyle = TickStyle.None };
            _rate.ValueChanged += (s, e) => _voice.Rate = _rate.Value; _voice.Rate = _rate.Value;
            side.Controls.Add(_rate); y += 40;

            side.Controls.Add(Caption("VOLUME", ref y));
            _vol = new TrackBar { Minimum = 0, Maximum = 100, Value = 90, Left = 10, Top = y, Width = 276, TickStyle = TickStyle.None };
            _vol.ValueChanged += (s, e) => _voice.Volume = _vol.Value; _voice.Volume = _vol.Value;
            side.Controls.Add(_vol); y += 44;

            _auto = Check("Auto-broadcast every", ref y, side, true);
            _interval = new NumericUpDown { Minimum = 1, Maximum = 60, Value = 5, Left = 190, Top = y - 29, Width = 52, BackColor = Bg, ForeColor = TextCol, BorderStyle = BorderStyle.FixedSingle };
            side.Controls.Add(_interval);
            side.Controls.Add(new Label { Text = "min", Left = 246, Top = y - 27, AutoSize = true, ForeColor = Muted });
            _interval.ValueChanged += (s, e) => ApplyTimer();
            _auto.CheckedChanged += (s, e) => ApplyTimer();
            _alerts = Check("Announce significant changes", ref y, side, true);
            _inHg = Check("Altimeter in inHg", ref y, side, false);
            _inHg.CheckedChanged += (s, e) => RefreshUi();

            _speakNow = Btn("▶  Broadcast now", Accent, Color.Black, 16, y + 4, 180);
            _stop = Btn("■", Card, TextCol, 202, y + 4, 80);
            _stop.FlatAppearance.BorderColor = Muted; _stop.FlatAppearance.BorderSize = 1;
            _speakNow.Click += (s, e) => { if (_last != null) Announce(); };
            _stop.Click += (s, e) => _voice.Stop();
            side.Controls.AddRange(new Control[] { _speakNow, _stop });

            var repWrap = new Panel { Dock = DockStyle.Fill, BackColor = Card, Padding = new Padding(16) };
            var repCap = new Label { Text = "LAST BROADCAST", ForeColor = Muted, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Dock = DockStyle.Top, Height = 24 };
            _report = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Card,
                ForeColor = TextCol,
                Font = new Font("Consolas", 12f),
                Text = "No data yet. Start a flight in Prepar3D."
            };
            repWrap.Controls.Add(_report); repWrap.Controls.Add(repCap);

            lower.Controls.Add(repWrap);
            lower.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 14 });
            lower.Controls.Add(side);
            lower.Controls.SetChildIndex(repWrap, 0);

            Controls.Add(lower);
            Controls.Add(grid);
            Controls.Add(header);
        }

        Panel Tile(string caption, out Label value)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Card, Margin = new Padding(6), Padding = new Padding(16, 12, 12, 8) };
            var cap = new Label { Text = caption, ForeColor = Muted, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Dock = DockStyle.Top, Height = 22 };
            value = new Label { Text = "—", ForeColor = Accent, Font = new Font("Segoe UI Light", 24f), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            p.Controls.Add(value); p.Controls.Add(cap);
            return p;
        }

        Label Caption(string t, ref int y)
        {
            var l = new Label { Text = t, ForeColor = Muted, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Left = 16, Top = y, AutoSize = true };
            y += 22; return l;
        }

        CheckBox Check(string t, ref int y, Panel host, bool on)
        {
            var c = new CheckBox { Text = t, Checked = on, Left = 16, Top = y, AutoSize = true, ForeColor = TextCol };
            host.Controls.Add(c); y += 29; return c;
        }

        Button Btn(string t, Color back, Color fore, int x, int y, int w)
        {
            var b = new Button { Text = t, Left = x, Top = y, Width = w, Height = 38, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0; return b;
        }

        void SetStatus(bool connected)
        {
            if (InvokeRequired) { BeginInvoke(new Action<bool>(SetStatus), connected); return; }
            _dot.ForeColor = connected ? Ok : Bad;
            _status.Text = connected ? "Connected to Prepar3D" : "Waiting for simulator…";
            _status.Left = ClientSize.Width - _status.Width - 24; _dot.Left = _status.Left - 26;
            if (connected) _retry.Stop(); else _retry.Start();
            ApplyTimer();
        }

        void ApplyTimer()
        {
            _broadcast.Stop();
            _broadcast.Interval = (int)_interval.Value * 60000;
            if (_auto.Checked && _sim.IsConnected) _broadcast.Start();
        }

        void OnWeather(WeatherData w)
        {
            _last = w;
            RefreshUi();
            if (_alerts.Checked && _spoken != null && SignificantChange(_spoken, w) && !_voice.IsSpeaking)
                Announce("Weather update. ");
        }

        static bool SignificantChange(WeatherData a, WeatherData b)
        {
            double dd = Math.Abs(a.WindDirDeg - b.WindDirDeg); if (dd > 180) dd = 360 - dd;
            return dd >= 30 && b.WindSpeedKt >= 5
                || Math.Abs(a.WindSpeedKt - b.WindSpeedKt) >= 8
                || Math.Abs(a.QnhHpa - b.QnhHpa) >= 2
                || a.IsRain != b.IsRain || a.IsSnow != b.IsSnow
                || (a.VisibilityM >= 5000) != (b.VisibilityM >= 5000);
        }

        void Announce(string prefix = "")
        {
            var text = _voice.BuildReport(_last, _inHg.Checked);
            _spoken = _last;
            _report.Text = $"[{DateTime.Now:HH:mm:ss}]\r\n\r\n{text}";
            _voice.Speak(prefix + text);
        }

        void RefreshUi()
        {
            var w = _last; if (w == null) return;
            if (InvokeRequired) { BeginInvoke(new Action(RefreshUi)); return; }
            int dir = (int)Math.Round(w.WindDirDeg) % 360;
            _wind.Text = $"{dir:000}° / {w.WindSpeedKt:0} kt";
            _temp.Text = $"{w.TempC:0.0} °C";
            _qnh.Text = _inHg.Checked ? $"{w.QnhHpa * 0.02953:0.00} inHg" : $"{w.QnhHpa:0} hPa";
            _vis.Text = w.VisibilityM >= 10000 ? "10+ km" : w.VisibilityM >= 1000 ? $"{w.VisibilityM / 1000:0.0} km" : $"{w.VisibilityM:0} m";
            _precip.Text = w.IsSnow ? "Snow" : w.IsRain ? "Rain" : "None";
            _alt.Text = $"{w.AltitudeFt:N0} ft";
        }

        protected override void DefWndProc(ref Message m)
        {
            if (m.Msg == SimService.WM_USER_SIMCONNECT) _sim.Receive();
            else base.DefWndProc(ref m);
        }
    }
}