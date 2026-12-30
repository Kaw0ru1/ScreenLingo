using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Controls;
using Forms = System.Windows.Forms;

namespace ScreenLingo
{
    // Opt-in only. Capture a caption drawn by this test. Never log or send the OCR result.
    internal static class DesktopCheck
    {
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr key, IntPtr point);
        static void Mouse(Picker picker, int message, Point pt)
        {
            var p = picker.PointToClient(pt);
            SendMessage(picker.Handle, message, (IntPtr)(message == 0x202 ? 0 : 1), (IntPtr)((p.Y << 16) | (p.X & 65535)));
        }
        static void Click(System.Windows.Window window, string name)
        {
            ((Button)window.FindName(name)).RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
        }
        internal static int Run()
        {
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            int calls = 0, code = 1;
            var window = new Program((text,from,to,local,ct) => {
                calls++;
                return Task.FromResult(text.ToLowerInvariant().Contains("screen") ? "first" :
                    (text.ToLowerInvariant().Contains("second") ? "second" : "unknown"));
            }).MainWindow;
            using (var test = new Forms.Form { FormBorderStyle = Forms.FormBorderStyle.None, ShowInTaskbar = false,
                StartPosition = Forms.FormStartPosition.Manual, Bounds = new Rectangle(42,90,440,92),
                TopMost = true, BackColor = Color.White })
            using (var timer = new Forms.Timer { Interval = 240 })
            using (var font = new Font("Arial",19))
            {
                var label = "Screen translation test";
                test.Paint += (s,e) => e.Graphics.DrawString(label,font,Brushes.Black,20,21);
                window.ContentRendered += async (s,e) => {
                    if (test.Visible) return;
                    try
                    {
                        test.Show();
                        await Task.Delay(250);
                        ((ComboBox)window.FindName("Provider")).SelectedIndex = 1;
                        timer.Tick += delegate {
                            var picker = Forms.Application.OpenForms.OfType<Picker>().FirstOrDefault();
                            if (picker == null) return;
                            timer.Stop();
                            var r = test.Bounds;
                            Mouse(picker,0x201,new Point(r.Left+6,r.Top+6));
                            Mouse(picker,0x200,new Point(r.Right-6,r.Bottom-6));
                            Mouse(picker,0x202,new Point(r.Right-6,r.Bottom-6));
                        };
                        timer.Start();
                        Click(window,"Select");
                        var result = (TextBox)window.FindName("Result");
                        var status = (TextBlock)window.FindName("Status");
                        for (int i=0; i<30 && result.Text != "first"; i++) await Task.Delay(100);
                        if (result.Text!="first") throw new Exception("Initial frame not recognized. " + status.Text);
                        await Task.Delay(1040);
                        if (calls!=1) throw new Exception("Duplicate translation");
                        label = "Second subtitle";
                        test.Refresh();
                        for (int i=0; i<30 && result.Text!="second"; i++) await Task.Delay(100);
                        if (result.Text!="second") throw new Exception("Live refresh failed. " + status.Text);
                        SendMessage(new System.Windows.Interop.WindowInteropHelper(window).Handle,0x312,(IntPtr)2,IntPtr.Zero);
                        await Task.Delay(200);
                        if (Forms.Application.OpenForms.OfType<Outline>().Any() || !status.Text.Contains("暂停"))
                            throw new Exception("Pause failed");
                        Console.WriteLine("PASS desktop selection, capture, OCR, refresh, deduplication and pause");
                        code = 0;
                    }
                    catch (Exception ex) { Console.Error.WriteLine(ex); }
                    finally { window.Close(); test.Close(); app.Shutdown(); }
                };
                app.Run(window);
            }
            return code;
        }
    }
}
