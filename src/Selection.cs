using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScreenLingo
{
    internal static class Desktop
    {
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect bounds);
        internal static Rectangle Bounds(IntPtr window)
        {
            Rect r;
            if (!GetWindowRect(window, out r)) throw new InvalidOperationException("无法定位翻译窗口。");
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }

        internal static Rectangle Box(Point start, Point end)
        {
            return Rectangle.FromLTRB(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
                Math.Max(start.X, end.X), Math.Max(start.Y, end.Y));
        }

        internal static Point Beside(Rectangle box, Rectangle desktop, Size size)
        {
            const int pad = 12;
            int x = Math.Max(desktop.Left, Math.Min(box.Left, desktop.Right - size.Width));
            int y = Math.Max(desktop.Top, Math.Min(box.Top, desktop.Bottom - size.Height));
            if (box.Right + pad + size.Width <= desktop.Right) x = box.Right + pad;
            else if (box.Left - size.Width - pad >= desktop.Left) x = box.Left - size.Width - pad;
            else if (box.Bottom + pad + size.Height <= desktop.Bottom) y = box.Bottom + pad;
            else if (box.Top - size.Height - pad >= desktop.Top) y = box.Top - size.Height - pad;
            return new Point(x,y);
        }
    }

    // Only the selected rectangle is read. A hole in the dimmer reveals the live desktop.
    internal sealed class Picker : Form
    {
        private Point? start;
        internal Rectangle Selected { get; private set; }

        internal Picker()
        {
            Text = "拖动框选 · Esc 取消";
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(12,25,44);
            Opacity = .53;
            Cursor = Cursors.Cross;
            Bounds = SystemInformation.VirtualScreen;
            DoubleBuffered = true;
            KeyPreview = true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = SystemInformation.VirtualScreen;
            Activate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (start.HasValue) return;
            var desk = Screen.FromPoint(Cursor.Position).WorkingArea;
            using (var font = new Font("Microsoft YaHei UI", 15, FontStyle.Bold))
            {
                const string text = "拖动框选翻译区域    ·    Esc 取消";
                var size = e.Graphics.MeasureString(text, font);
                e.Graphics.DrawString(text, font, Brushes.White,
                    desk.Left - Left + (desk.Width - size.Width)/2, desk.Top - Top + 64);
            }
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) { DialogResult = DialogResult.Cancel; return; }
            start = PointToScreen(e.Location);
            Capture = true;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!start.HasValue) return;
            var hole = Desktop.Box(start.Value, PointToScreen(e.Location));
            hole.Offset(-Left, -Top);
            var shade = new Region(ClientRectangle);
            if (hole.Width > 0 && hole.Height > 0) shade.Exclude(hole);
            Region = shade;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!start.HasValue || e.Button != MouseButtons.Left) return;
            Selected = Desktop.Box(start.Value, PointToScreen(e.Location));
            start = null;
            Capture = false;
            DialogResult = DialogResult.OK;
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (Visible && DialogResult == DialogResult.None) DialogResult = DialogResult.Cancel;
        }
    }

    internal sealed class Outline : Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var options = base.CreateParams;
                options.ExStyle |= 0x08000000 | 0x00000020 | 0x00080000;
                return options;
            }
        }
        internal Outline(Rectangle box)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(21,182,156);
            Opacity = .89;
            Bounds = Rectangle.Inflate(box, 2, 2);
            var frame = new Region(ClientRectangle);
            frame.Exclude(new Rectangle(2,2,box.Width,box.Height));
            Region = frame;
        }
    }

    internal static class Capture
    {
        internal static Bitmap Read(Rectangle area)
        {
            var frame = new Bitmap(area.Width, area.Height);
            try
            {
                using (var g = Graphics.FromImage(frame))
                    g.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
                return frame;
            }
            catch { frame.Dispose(); throw; }
        }

        internal static Bitmap Enlarge(Bitmap frame)
        {
            int max = (int)Windows.Media.Ocr.OcrEngine.MaxImageDimension;
            var factor = Math.Min(max/(double)Math.Max(frame.Width,frame.Height),
                Math.Min(2.25, Math.Sqrt(3000000.0 / (frame.Width*frame.Height))));
            var output = new Bitmap(Math.Max(1,(int)(frame.Width*factor)), Math.Max(1,(int)(frame.Height*factor)));
            using (var g = Graphics.FromImage(output))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(frame, 0, 0, output.Width, output.Height);
            }
            return output;
        }
    }
}
