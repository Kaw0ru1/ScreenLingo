using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Windows.Media.Ocr;

namespace ScreenLingo
{
    internal static class Checks
    {
        static void Require(bool ok, string name)
        {
            if (!ok) throw new Exception("Failed: " + name);
            Console.WriteLine("PASS " + name);
        }

        static void Layout(string photo)
        {
            var ui = new Program(Translation.Translate).MainWindow;
            var select = (Button)ui.FindName("Select");
            var target = (ComboBox)ui.FindName("Target");
            var source = (ComboBox)ui.FindName("Source");
            var content = (System.Windows.FrameworkElement)ui.Content;
            content.Measure(new System.Windows.Size(ui.Width,ui.Height));
            content.Arrange(new System.Windows.Rect(0,0,ui.Width,ui.Height));
            content.UpdateLayout();
            Require(select.ActualWidth > 220 && source.SelectedIndex == 0 && target.SelectedIndex == 1, "window and defaults");
            if (photo != null)
            {
                var image = new RenderTargetBitmap(690,825,144,144,System.Windows.Media.PixelFormats.Pbgra32);
                image.Render(content);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using (var file = File.Create(photo)) encoder.Save(file);
            }
            ((Button)ui.FindName("Swap")).RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
            Require(source.SelectedIndex == 1 && target.SelectedIndex == 0, "swap languages");
            ((ComboBox)ui.FindName("Provider")).SelectedIndex = 1;
            Require(((TextBlock)ui.FindName("Privacy")).Text.Contains("Ollama"), "local mode");
            ui.Close();
        }

        static void OCR()
        {
            if (!OcrEngine.AvailableRecognizerLanguages.Any(l => new[] {"zh","ja","en"}.Contains(l.LanguageTag.Split('-')[0])))
            {
                Console.WriteLine("SKIP English OCR (no suitable language installed)");
                return;
            }
            var engine = new Recognition("en");
            using (var img = new Bitmap(480,62))
            using (var g = Graphics.FromImage(img))
            using (var font = new Font("Arial", 18))
            {
                g.Clear(Color.White);
                g.DrawString("Screen translation test", font, Brushes.Black, 10,10);
                using (var big = Capture.Enlarge(img))
                {
                    var result = engine.ReadAsync(big).GetAwaiter().GetResult();
                    Console.WriteLine(engine.Language + " :: " + result);
                    Require(result.ToLowerInvariant().Contains("screen") || result.ToLowerInvariant().Contains("test"), "recognize synthetic caption");
                }
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (args.Contains("--desktop")) return DesktopCheck.Run();
                var region = Desktop.Box(new Point(-10,55),new Point(-450,35));
                Require(region == new Rectangle(-450,35,440,20), "reverse drag on left monitor");
                var size = new Size(460,550);
                var pos = Desktop.Beside(region,new Rectangle(-1920,0,1920,1080),size);
                Require(!new Rectangle(pos,size).IntersectsWith(region), "avoid selected region");
                var text = string.Concat(Enumerable.Repeat("简体中文。英文字幕 👋 example text\n",50));
                var parts = Translation.Parts(text).ToArray();
                Require(parts.Length > 1 && string.Concat(parts) == text && parts.All(p=>Encoding.UTF8.GetByteCount(p)<=480), "UTF-8 chunking");
                Require(Translation.Parse("{\"responseData\":{\"translatedText\":\"one &amp; two\"},\"responseStatus\":200}",false) == "one & two", "MyMemory output");
                Require(Translation.Parse("{\"response\":\" 本地 \"}",true) == "本地", "Ollama output");
                bool rejected = false;
                try { Translation.Parse("{\"responseStatus\":429}",false); }
                catch (InvalidOperationException) { rejected = true; }
                Require(rejected, "quota errors");
                using (var cts = new CancellationTokenSource())
                {
                    cts.Cancel();
                    bool cancelled = false;
                    try { Translation.Translate("stop","en","zh-CN",false,cts.Token).GetAwaiter().GetResult(); }
                    catch (OperationCanceledException) { cancelled = true; }
                    Require(cancelled, "cancel before transmission");
                }
                OCR();
                Layout(args.FirstOrDefault(s=>s.EndsWith(".png")));
                if (args.Contains("--online"))
                {
                    System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
                    var sample = Translation.Translate("Hello world!", "en", "zh-CN",false,CancellationToken.None).GetAwaiter().GetResult();
                    Console.WriteLine(sample);
                    Require(sample.Contains("世界"),"live translation of public example");
                }
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.ToString()); return 1; }
        }
    }
}
