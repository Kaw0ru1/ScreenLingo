using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("ScreenLingo")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace ScreenLingo
{
    internal sealed class Program
    {
        readonly Window win;
        readonly Func<string,string,string,bool,CancellationToken,Task<string>> translate;
        internal Window MainWindow { get { return win; } }
        readonly ComboBox source, target, provider;
        readonly Button pause;
        readonly TextBox original, result;
        readonly string[] codes = { "en", "zh-CN", "ja", "ko", "fr", "de", "es" };
        readonly string[] names = { "英语", "简体中文", "日语", "韩语", "法语", "德语", "西班牙语" };
        IntPtr hwnd;
        Rectangle box;
        Outline outline;
        CancellationTokenSource session;
        bool busy, consent, closed;

        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var controller = new Program(Translation.Translate);
            app.Run(controller.win);
        }

        internal static Window LoadWindow()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ScreenLingo.Window.xaml"))
                return (Window)XamlReader.Load(stream);
        }

        T Find<T>(string name) where T : FrameworkElement { return (T)win.FindName(name); }
        Button Btn(string name) { return Find<Button>(name); }
        TextBlock Label(string name) { return Find<TextBlock>(name); }
        bool Local { get { return provider.SelectedIndex == 1; } }

        internal Program(Func<string,string,string,bool,CancellationToken,Task<string>> translator)
        {
            translate = translator;
            win = LoadWindow();
            double scale = Math.Min(1, Math.Min((SystemParameters.WorkArea.Height-12)/win.Height,
                (SystemParameters.WorkArea.Width-12)/win.Width));
            if (scale > 0 && scale < 1)
            {
                ((FrameworkElement)win.Content).LayoutTransform = new ScaleTransform(scale,scale);
                win.Height *= scale;
                win.Width *= scale;
            }
            source = Find<ComboBox>("Source");
            target = Find<ComboBox>("Target");
            provider = Find<ComboBox>("Provider");
            original = Find<TextBox>("Original");
            result = Find<TextBox>("Result");
            pause = Btn("Pause");
            source.ItemsSource = names;
            target.ItemsSource = names;
            source.SelectedIndex = 0;
            target.SelectedIndex = 1;
            provider.ItemsSource = new[] { "在线 · MyMemory", "本机 · Ollama" };
            provider.SelectedIndex = 0;
            source.SelectionChanged += Changed;
            target.SelectionChanged += Changed;
            provider.SelectionChanged += Changed;
            Btn("Swap").Click += delegate {
                busy = true;
                int a = source.SelectedIndex;
                source.SelectedIndex = target.SelectedIndex;
                target.SelectedIndex = a;
                busy = false;
                Changed(null,null);
            };
            Btn("Pin").Click += delegate {
                win.Topmost = !win.Topmost;
                Btn("Pin").Content = win.Topmost ? "已置顶" : "置顶";
                Btn("Pin").Background = win.Topmost ? Brush("#DDF4EE") : Brush("#E1E7EC");
            };
            Btn("Quit").Click += delegate { win.Close(); };
            Btn("Minimize").Click += delegate { win.WindowState = WindowState.Minimized; };
            Btn("CopyOriginal").Click += delegate { Copy(original.Text); };
            Btn("CopyResult").Click += delegate { Copy(result.Text); };
            Btn("Select").Click += delegate { Choose(); };
            pause.Click += delegate { Toggle(); };
            Find<DockPanel>("TitleBar").MouseLeftButtonDown += (s,e) => {
                if (e.ButtonState == MouseButtonState.Pressed) win.DragMove();
            };
            win.StateChanged += delegate {
                if (win.WindowState == WindowState.Minimized) Stop("已暂停 · 恢复后请点击继续");
            };
            win.SourceInitialized += Attach;
            win.Closed += delegate {
                closed = true;
                Stop("");
                SystemEvents.SessionSwitch -= SessionChanged;
                Desktop.UnregisterHotKey(hwnd,1);
                Desktop.UnregisterHotKey(hwnd,2);
            };
        }

        static SolidColorBrush Brush(string hex)
        {
            return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
        }

        void Attach(object sender, EventArgs args)
        {
            hwnd = new WindowInteropHelper(win).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            SystemEvents.SessionSwitch += SessionChanged;
            if (!Desktop.RegisterHotKey(hwnd,1,0x4003,0x51))
            {
                Label("Shortcut").Text = "";
                Status("框选热键被占用，请点击框选按钮。",false);
            }
            if (!Desktop.RegisterHotKey(hwnd,2,0x4003,0x50)) pause.ToolTip = "暂停热键被占用";
        }

        void SessionChanged(object sender, SessionSwitchEventArgs args)
        {
            win.Dispatcher.BeginInvoke(new Action(() => { if (!closed) Stop("系统会话已切换，翻译已暂停"); }));
        }

        IntPtr Hook(IntPtr handle, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x007E) {
                Stop("显示设置已改变，请重新框选");
                box = Rectangle.Empty;
                pause.IsEnabled = false;
            }
            if (msg == 0x0312 && !busy && win.IsEnabled)
            {
                handled = true;
                win.Dispatcher.BeginInvoke(new Action(() => {
                    if (closed || busy) return;
                    if (w.ToInt32() == 1) Choose();
                    else if (w.ToInt32() == 2 && !box.IsEmpty) Toggle();
                }));
            }
            return IntPtr.Zero;
        }

        void Copy(string value)
        {
            try { Clipboard.SetText(value); Status("已复制到剪贴板",session != null); }
            catch (System.Runtime.InteropServices.ExternalException) { Status("剪贴板忙，请重试。",false); }
        }

        void Status(string value, bool live)
        {
            Label("Status").Text = value;
            Find<System.Windows.Shapes.Ellipse>("Lamp").Fill = live ? Brush("#02977F") : Brush("#8599AC");
        }

        void ShowText(string text, string translation)
        {
            original.Text = text;
            result.Text = translation;
            Label("SourceHint").Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Label("ResultHint").Visibility = translation.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Btn("CopyOriginal").IsEnabled = text.Length > 0;
            Btn("CopyResult").IsEnabled = translation.Length > 0;
        }

        void Changed(object sender, SelectionChangedEventArgs args)
        {
            if (busy) return;
            Stop(box.IsEmpty ? "准备就绪" : "设置已切换 · 点击继续");
            ShowText("","");
            Label("Privacy").Text = Local ? "需启动 Ollama 并安装本地模型" : "仅发送识别文字，截图留在本机";
        }

        bool Ready()
        {
            if (source.SelectedIndex == target.SelectedIndex)
            {
                Status("请选择两种不同的语言。",false);
                return false;
            }
            try { new Recognition(codes[source.SelectedIndex].Split('-')[0]); }
            catch (Exception) { Status("缺少" + names[source.SelectedIndex] + "识别包，请在 Windows 语言设置中安装 OCR。",false); return false; }
            if (Local || consent) return true;
            consent = MessageBox.Show(win,
                "实时翻译会把框内识别出的文字通过网络发送给 MyMemory，第三方可能保留这些文字。截图只在本机处理。\n\n请避开密码、聊天记录和保密资料。点击“否”可返回选择本机翻译。\n\n本次运行期间允许在线翻译吗？",
                "允许发送识别文字？", MessageBoxButton.YesNo, MessageBoxImage.Information,
                MessageBoxResult.No) == MessageBoxResult.Yes;
            return consent;
        }

        void Choose()
        {
            if (closed || busy) return;
            busy = true;
            Stop("已暂停");
            win.WindowState = WindowState.Normal;
            try
            {
                if (!Ready()) return;
                win.Hide();
                using (var picker = new Picker())
                {
                    if (picker.ShowDialog() != Forms.DialogResult.OK)
                    {
                        Status(box.IsEmpty ? "已取消框选" : "已取消框选 · 可继续原选区",false);
                        return;
                    }
                    var region = picker.Selected;
                    if (region.Width < 24 || region.Height < 12 || (long)region.Width*region.Height > 16000000)
                    {
                        Status("选区过小或过大，请只框住文字。",false);
                        return;
                    }
                    box = region;
                }
                win.Show();
                var desk = Forms.Screen.FromRectangle(box).WorkingArea;
                var point = Desktop.Beside(box,desk,Desktop.Bounds(hwnd).Size);
                Desktop.SetWindowPos(hwnd,IntPtr.Zero,point.X,point.Y,0,0,0x15);
                ShowText("","");
                Label("SelectLabel").Text = "重新框选";
                Start();
            }
            finally
            {
                if (!win.IsVisible && !closed) win.Show();
                busy = false;
            }
        }

        void Toggle()
        {
            if (busy || box.IsEmpty) return;
            if (session != null) { Stop("已暂停 · 选区已保留"); return; }
            win.WindowState = WindowState.Normal;
            if (Ready()) Start();
        }

        void Stop(string message)
        {
            if (session != null) { session.Cancel(); session = null; }
            if (outline != null) { outline.Close(); outline.Dispose(); outline = null; }
            pause.Content = "继续";
            pause.IsEnabled = !box.IsEmpty;
            Status(message,false);
        }

        async void Start()
        {
            var active = new CancellationTokenSource();
            session = active;
            pause.Content = "暂停";
            pause.IsEnabled = true;
            var ct = active.Token;
            try
            {
                var from = codes[source.SelectedIndex];
                var to = codes[target.SelectedIndex];
                var local = Local;
                var reader = new Recognition(from.Split('-')[0]);
                string note = from == "en" && !reader.Language.StartsWith("en") ? " · 建议安装英语 OCR" : "";
                outline = new Outline(box);
                outline.Show();
                var selected = box;
                var cache = new Dictionary<string,string>();
                string last = null;
                await Task.Delay(220,ct);
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    if (Desktop.Bounds(hwnd).IntersectsWith(selected))
                        throw new InvalidOperationException("窗口遮挡了选区，请拖开窗口再继续。");
                    string text;
                    using (var bitmap = Capture.Read(selected))
                    {
                        text = await Task.Run(async () => {
                            using (var resized = Capture.Enlarge(bitmap))
                                return await reader.ReadAsync(resized);
                        },ct);
                    }
                    ct.ThrowIfCancellationRequested();
                    if (text != last)
                    {
                        last = text;
                        ShowText(text,"");
                        if (text.Length > 0)
                        {
                            string translated;
                            if (!cache.TryGetValue(text,out translated))
                            {
                                Status("正在翻译" + note,true);
                                translated = await translate(text,from,to,local,ct);
                                ct.ThrowIfCancellationRequested();
                                if (string.IsNullOrWhiteSpace(translated)) throw new InvalidOperationException("译文为空，请重试。");
                                if (cache.Count >= 80) cache.Clear();
                                cache[text] = translated;
                            }
                            ShowText(text,translated);
                        }
                    }
                    Status((text.Length == 0 ? "等待选区出现文字" : "实时翻译中") +
                        " · " + selected.Width + " × " + selected.Height + note,true);
                    await Task.Delay(760,ct);
                }
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested && session == active)
                    Stop(ex is InvalidOperationException ? ex.Message :
                        (Local ? "请检查本机 Ollama 服务与模型，然后继续。" : "识别或联网失败，请检查选区和网络后继续。"));
            }
            finally { active.Dispose(); }
        }
    }
}
