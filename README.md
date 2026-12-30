# ScreenLingo

在 Windows 桌面框选一块区域，持续识别文字，用置顶小窗显示原文和译文。适合看外语字幕、读图片里的说明，或翻译不能直接复制的界面文字。

[下载 Windows x64 便携版](https://github.com/Kaw0ru1/ScreenLingo/releases/latest/download/ScreenLingo-win-x64.zip) · [查看发布记录](https://github.com/Kaw0ru1/ScreenLingo/releases) · [反馈问题](https://github.com/Kaw0ru1/ScreenLingo/issues)

<img src="docs/window.png" alt="ScreenLingo 主窗口。上方选择语种，中间显示原文和译文，下方切换服务并控制框选。" width="390">

## 第一次翻译

1. 在 Windows 10 或 11 x64 上解压下载包，运行 `ScreenLingo.exe`。需要 .NET Framework 4.8。程序免安装，当前版本没有代码签名。
2. 选择语言，默认从英语翻译到简体中文。使用在线模式时先阅读发送文字的提示。也可以先在底部切换到本机模式。
3. 按 **Ctrl + Alt + Q** 或点击「框选区域」，拖过要读的文字，放开鼠标。绿色边框内是当前选区，**Esc** 或右键可取消框选。
4. 原文变化时自动更新译文。按 **Ctrl + Alt + P** 暂停或继续。可拖动标题栏、切换置顶，或分别复制原文和译文。

选区固定在屏幕坐标上。移动目标窗口后请重新框选。最小化、切换语言或服务、系统会话变化时会暂停。翻译窗口挡住选区时，请把它移开再继续。

## 翻译方式与隐私

| 选项 | 使用条件 | 数据流向 |
| --- | --- | --- |
| 在线 · MyMemory | 无需密钥，受第三方免费额度和网络状况限制 | 经本人同意后，识别文字和语言对经 HTTPS 发给 [MyMemory](https://mymemory.translated.net/) |
| 本机 · Ollama | 自行安装 [Ollama](https://ollama.com/) 并准备本地模型 | 仅请求本机地址 `127.0.0.1:11434/api/generate`，不自动切换到在线服务 |

截图只在内存中由 Windows OCR 处理，程序不保存截图、翻译历史或账号凭据。重复内容在一次监看期间复用内存中的译文。在线请求包含原文，服务提供方可能保存这些内容。**请避开密码、聊天记录和敏感资料，暂停后再切换到隐私窗口。** 选区显示的任何新文字都可能被处理。

使用本机模式时先在终端执行 `ollama pull qwen2.5:3b`，确认 Ollama 正在运行。首次下载模型需要网络。也可以在同一个 PowerShell 窗口指定已有的本地模型并启动程序。

```powershell
$env:SCREENLINGO_MODEL = 'qwen2.5:3b'
.\ScreenLingo.exe
```

## 识别效果和限制

- 提供中、英、日、韩、法、德、西班牙语选项。原文识别取决于系统已安装的 [Windows OCR 语言组件](https://learn.microsoft.com/uwp/api/windows.media.ocr.ocrengine)。在 Windows 设置的「时间和语言 → 语言和区域」中添加原文语言和基本键入等可选语言功能。
- 英语包缺失时会尝试使用已有的中文或日文识别引擎，字母和数字可能混淆。安装匹配的英语 OCR 组件通常会更准确。
- 尽量只框文字。每轮识别及翻译完成后约 760 毫秒再次采样，快速变化的字幕可能跳过。单次文字上限为 2400 个 UTF-8 字节。受保护的视频和部分独占全屏程序可能显示黑屏。
- 热键冲突时可直接点按钮。服务限流或网络超时时会暂停，排除问题后点击「继续」。

## 构建与测试

在 Windows x64 上用 PowerShell 进入仓库根目录。构建脚本调用本机 .NET Framework 编译器并引用系统自带的 WinRT 元数据，无需 NuGet 包。

```powershell
.\build.ps1
.\build.ps1 -Test
```

程序输出到 `build\ScreenLingo.exe`。默认测试使用生成的文字图片，检查选区几何、分段、服务响应、取消请求和界面状态。没有可用识别包时会跳过 OCR 测试。

还可以在生成 `build\Checks.exe` 后按需运行两项独立检查。

- `.\build\Checks.exe --desktop` 在交互式桌面短暂展示测试字幕，使用模拟翻译器检查框选、真实截屏、文字变化、去重和暂停。请勿遮挡测试窗。
- `.\build\Checks.exe --online` 只向 MyMemory 发送固定示例 `Hello world!`，验证联网翻译。

## 许可证

[MIT](LICENSE) 适用于本仓库代码。第三方服务和本地模型按各自条款使用。
