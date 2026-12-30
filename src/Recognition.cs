using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using System.Text;

namespace ScreenLingo
{
    internal sealed class Recognition
    {
        private readonly OcrEngine engine;
        private readonly bool latin;
        internal string Language { get { return engine.RecognizerLanguage.LanguageTag; } }

        internal Recognition(string source)
        {
            latin = source == "en";
            var languages = OcrEngine.AvailableRecognizerLanguages;
            var match = languages.FirstOrDefault(l =>
                l.LanguageTag.StartsWith(source, StringComparison.OrdinalIgnoreCase));
            if (match == null && source == "en") match = languages.FirstOrDefault(l =>
                l.LanguageTag.StartsWith("zh") || l.LanguageTag.StartsWith("ja"));
            if (match == null) throw new InvalidOperationException("请在 Windows 语言设置中安装对应语言的 OCR 组件。");
            engine = OcrEngine.TryCreateFromLanguage(match);
            if (engine == null) throw new InvalidOperationException("无法加载 Windows 文字识别组件。");
        }

        private string Line(OcrLine line)
        {
            if (latin && Language.StartsWith("en")) return line.Text;
            var text = new StringBuilder();
            OcrWord last = null;
            foreach (var word in line.Words)
            {
                if (last != null)
                {
                    var a = last.BoundingRect;
                    var b = word.BoundingRect;
                    var gap = b.X - a.Right;
                    if (gap > .23 * Math.Max(a.Height, b.Height) &&
                        (latin || (last.Text.Last() < 128 && word.Text.First() < 128)))
                        text.Append(' ');
                }
                text.Append(word.Text);
                last = word;
            }
            return text.ToString();
        }

        internal async Task<string> ReadAsync(Bitmap image)
        {
            var area = new Rectangle(0, 0, image.Width, image.Height);
            var data = image.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] pixels;
            try
            {
                pixels = new byte[data.Stride * area.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            }
            finally { image.UnlockBits(data); }
            // Windows 10/11 ships split .winmd files, the Framework extension targets Windows.winmd.
            var wrap = typeof(WindowsRuntimeBufferExtensions).GetMethod("AsBuffer", new[] { typeof(byte[]) });
            var buffer = (IBuffer)wrap.Invoke(null, new object[] { pixels });
            using (var input = SoftwareBitmap.CreateCopyFromBuffer(buffer,
                BitmapPixelFormat.Bgra8, area.Width, area.Height, BitmapAlphaMode.Ignore))
            {
                var result = new TaskCompletionSource<OcrResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                var operation = engine.RecognizeAsync(input);
                operation.Completed = (job, status) =>
                {
                    try { result.TrySetResult(job.GetResults()); }
                    catch (Exception ex) { result.TrySetException(ex); }
                };
                var output = await result.Task;
                return string.Join("\n", output.Lines.Select(Line)).Trim();
            }
        }
    }
}
