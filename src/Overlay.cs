// Overlay.cs - a click-through, always-on-top info strip drawn over the game
// window (coordinates, speed, vehicle health, active feature count).
using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace VCMod
{
    internal sealed class OverlayForm : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int L, T, R, B; }
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        public new bool Enabled;
        private IntPtr _game;
        private string _text = "";
        private System.Windows.Forms.Timer _t;
        private readonly Font _font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
        private readonly Brush _brush = new SolidBrush(Color.FromArgb(255, 240, 120));
        private readonly Brush _shadow = new SolidBrush(Color.FromArgb(180, 0, 0, 0));

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(1, 2, 3);
            TransparencyKey = Color.FromArgb(1, 2, 3);
            DoubleBuffered = true;
            _t = new System.Windows.Forms.Timer();
            _t.Interval = 150;
            _t.Tick += delegate { if (Enabled) Update2(); else if (Visible) Hide(); };
            _t.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000020;   // WS_EX_TRANSPARENT (click through)
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        public void SetGame(IntPtr hwnd) { _game = hwnd; }
        public void SetText(string s) { _text = s; Invalidate(); }

        private void Update2()
        {
            if (!G.Ready) { if (Visible) Hide(); return; }
            if (_game == IntPtr.Zero) _game = G.P.MainWindow;
            if (_game == IntPtr.Zero) return;
            RECT r;
            if (!GetClientRect(_game, out r)) return;
            POINT p = new POINT();
            ClientToScreen(_game, ref p);
            Location = new Point(p.X, p.Y);
            Size = new Size(Math.Max(1, r.R), Math.Max(1, r.B));
            if (!Visible) Show();
            BringToFront();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_text.Length == 0) return;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            string[] lines = _text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                e.Graphics.DrawString(lines[i], _font, _shadow, 11, 11 + i * 16);
                e.Graphics.DrawString(lines[i], _font, _brush, 10, 10 + i * 16);
            }
        }
    }
}
