# GNM Digital Human · 数字人工作室

基于 Unity 和 [Google GNM](https://github.com/google/GNM) 的交互式数字人原型，支持 Windows 和 Android。三位角色使用离线转换的 GNM OpenXR 头模，可以切换场景和灯光，跟随摄像头做表情，也能通过文字或语音回答问题。

![数字人工作室启动图](UnityProject/Assets/HotFix/BusinessLogic/DigitalHuman/_Art/Branding/DigitalHumanLaunch.png)

## 先运行数字人

1. 在 Windows 上用 Unity Hub 安装 Unity **2022.3.62f1c1**。如需打包 Android，一并安装 Android Build Support、SDK、NDK 和 OpenJDK，并准备 Android API 34。
2. 用 Git 克隆仓库，在 Unity Hub 中打开 `UnityProject`，等待包和资源导入完成。
3. 打开 `Assets/HotFix/BusinessLogic/DigitalHuman/_Resources/Portrait.unity`，点击播放。可先试「表情演示」，再按需授权摄像头和麦克风。打开摄像头能同时观察实时预览和角色表情。

基础形象和面捕无需配置 API 密钥。项目已包含角色网格、字体、MediaPipe 插件、面部识别模型和 Android 语音插件。详见[形象与镜头](Tools/半身形象使用说明.md)。

## 从源码构建

在仓库根目录打开 PowerShell，按需选择目标平台。

```powershell
.\Tools\build.ps1 -Platform Windows
.\Tools\build.ps1 -Platform Android
```

也可用 `-Platform Both` 一次构建两个平台。Unity 安装位置与默认路径不同时，用 `-Unity '完整的 Unity.exe 路径'` 指定。脚本将源文件和构建模板复制到临时工程 `Studio`，请在 `UnityProject` 中开发。退出占用该目录的 Unity 后可删除临时工程。

| 目标平台 | 输出 | 注意事项 |
| --- | --- | --- |
| Windows x64 | `Builds/Windows/Prism.exe` | 运行时保留整个 Windows 目录和 VoiceService 子目录 |
| Android 8.0+ ARM64 | `Builds/Android/Prism.apk` | 横屏运行，授权时按需选择摄像头和麦克风 |

## 文字与语音对话

自由聊使用 DeepSeek，需自行设置环境变量 `DEEPSEEK_API_KEY` 并重新启动服务。可用 `PRISM_MODEL` 覆盖默认模型。请勿将密钥写入源码、文档或安装包。

- **Windows** 需要可通过 `python` 命令启动的 Python 3。语音识别使用本地 faster-whisper，朗读使用系统中文语音。首次运行前先下载识别模型。程序按需启动本机服务，也可手动运行 `Start-Chat.cmd`，在窗口按 Ctrl+C 停止。
- **Android** 使用随包提供的 Vosk 中文识别模型和系统语音引擎。在可信设备上按[手机首次配置指南](Tools/智能对话使用说明.md)导入个人密钥，导入脚本需要 Python 的 `cryptography` 包。完成后，自由聊只需手机联网。

```powershell
python -m pip install faster-whisper
python -c "from faster_whisper import download_model; download_model('small')"
```

## 本地知识库（可选）

使用支持 SQLite FTS5 的 Python 环境（开发环境为 Python 3.14）。从仓库根目录安装依赖，并下载 [BGE 中文模型](https://huggingface.co/BAAI/bge-small-zh-v1.5) 的三个文件。

```powershell
python -m pip install -r KnowledgeServer/requirements.txt
python -m pip install huggingface_hub
hf download BAAI/bge-small-zh-v1.5 config.json tokenizer.json model.safetensors --local-dir KnowledgeData/models/bge-small-zh-v1.5
```

仓库只提供空目录。将自己的 DOCX、PDF、XLSX、TXT 或 Markdown 文件放到对应目录后，双击 `Start-Knowledge.cmd`，在[本机管理页](http://127.0.0.1:18643/)同步并查原文。扫描图片需自行先转为文字。用 `Stop-Knowledge.cmd` 停止服务。

| 角色 | 问答领域 | 资料目录 |
| --- | --- | --- |
| 霜白 | 校务管理 | `KnowledgeData/documents/01_校务管理` |
| 赤铜 | 游戏开发 | `KnowledgeData/documents/02_游戏开发` |
| 靛蓝 | 就业辅导 | `KnowledgeData/documents/03_就业辅导` |

服务结合 SQLite FTS5 关键词检索和 BGE 向量检索。查原文在本机完成。智能问答会将问题、选定的上下文和相关资料片段发送给 DeepSeek 并产生 API 费用，请先确认有权发送这些内容。回答附来源，重要结论请核对原文。

本机语音服务和知识库分别使用回环端口 18642 和 18643。当前手机查库需要用 USB 连接已授权的电脑，再运行 `Connect-Android-Knowledge.cmd`。服务没有多用户访问控制，请勿直接开放至局域网或公网。详见[知识库使用指南](KnowledgeServer/README.md)。

## 开发和许可

- `UnityProject/Assets/HotFix/BusinessLogic/DigitalHuman` 包含运行逻辑、Unity 编辑器工具、场景、角色及 Android 原生源码。
- `Tools` 包含构建脚本、Windows 语音服务、模型转换工具和随包许可文件。只在重新生成资源时才需要原始模型和字体。重建 Android 语音插件时，按[第三方来源](Tools/THIRD_PARTY.md)下载 Vosk Android 0.3.47 和小型中文模型 0.22，分别存为 `Tools/AndroidChat/vosk.aar` 和 `Tools/AndroidChat/cn.zip`，再运行 `python Tools/android_chat.py`。
- 项目原创代码按 [MIT 许可证](LICENSE) 发布。GNM 衍生网格、MediaPipe、Vosk、字体及其他第三方组件保留各自许可。请查看[来源、改动及许可说明](Tools/THIRD_PARTY.md)和[随包声明](Tools/BuildTemplate/Assets/StreamingAssets)。
