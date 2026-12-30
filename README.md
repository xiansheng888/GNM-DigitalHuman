# GNM Digital Human · 数字人工作室

[![License: MITNC-1.1](https://img.shields.io/badge/License-MITNC--1.1-blue.svg)](./LICENSE)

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

**语音草稿与隐私**　配置密钥后默认开启 [DeepSeek 语义纠错](KnowledgeServer/README.md#deepseek-语义纠错)。即使选择「先确认」，有疑点的草稿文字、领域和候选词也可能在发送问题前交给 DeepSeek 校对，消耗 API 额度。校对最多等待 2 秒，超时即返回原草稿，随后 30 秒使用本地结果。设置服务器环境变量 `PRISM_ASR_SEMANTIC=0` 并重启可单独关闭这项功能。

两端都向同一个知识库服务发送问题。自由聊走 `/api/chat`，携带当前问题及最近六轮文字，不检索文档。专家问答走 `/api/ask`，可展示原文出处。只有服务器调用 DeepSeek。请在**服务器**设置环境变量 `DEEPSEEK_API_KEY` 并重启服务，可用 `PRISM_MODEL` 指定模型。

- **Windows** 客户端优先使用知识库服务器的 FunASR。离线备用方案用 Silero VAD 检测人声、whisper.cpp 识别中文，C# 调用系统 SAPI 朗读。需要 AVX2 和简体中文桌面语音包。客户端无需 Python。首次构建会下载并校验约 191 MB 的模型。在 Unity 编辑器中使用识别前，先从仓库根目录运行 `.\Tools\WindowsVoice\prepare.ps1`。
- **Android** 默认把对话录音发往自己的知识库服务器，用 FunASR 和当前角色的热词识别。服务器不可用或超时后，手机会用随包的 Vosk 识别同一段录音。朗读使用手机系统语音引擎。无需导入 DeepSeek 密钥。配置局域网后手机和 Windows 客户端可直接通过 HTTPS 访问服务器，无需 USB。

首次启用 FunASR，请在 Windows 服务器上按[安装说明](KnowledgeServer/README.md#windows-本地语音识别)运行 `KnowledgeServer/Setup-ASR.cmd` 并重启知识库。服务器在内存中处理录音，不保存音频，也不把录音发送给 DeepSeek。同步文档后，服务器自动提取各角色的术语，结合拼音和本机资料检查语音草稿，有疑点时用动态热词再识别一次。两端都在客户端朗读。用户可以先确认识别文字再发送。收到文字回答后客户端异步朗读，口型跟随播放音量。详见[智能对话使用说明](Tools/智能对话使用说明.md)。

## 启动知识库服务

自由聊和专家问答都需要启动此服务。只使用自由聊时，可以保留三个空资料目录，仍需准备服务启动时加载的 BGE 模型。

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

默认仅开放本机管理及开发接口，手机本机调试可使用 `Connect-Android-Knowledge.cmd` 进行 USB 转发。若要在同一局域网内使用，请先按[配置指南](KnowledgeServer/README.md#局域网客户端)生成本地证书和客户端配置，再打包 Windows 和 Android。安装包包含共享访问凭据，只分发给可信用户。服务器地址更换后请按[更换 IP 步骤](KnowledgeServer/README.md#服务器更换-ip)保留配对并更新地址。PC 和 Android 可在「服务器设置」输入新 IP，Android 还可扫描管理页提供的二维码，验证并保存后无需重新打包。

## 开发和许可

- `UnityProject/Assets/HotFix/BusinessLogic/DigitalHuman` 包含运行逻辑、Unity 编辑器工具、场景、角色及 Android 原生源码。
- `Tools` 包含构建脚本、Windows 语音组件、模型转换工具和随包许可文件。只在重新生成资源时才需要原始模型和字体。重建 Android 语音插件时，按[第三方来源](Tools/THIRD_PARTY.md)下载 Vosk Android 0.3.47 和小型中文模型 0.22，分别存为 `Tools/AndroidChat/vosk.aar` 和 `Tools/AndroidChat/cn.zip`，再运行 `python Tools/android_chat.py`。
- 项目原创代码按 **MIT + No Capture License (MITNC-1.1)**（SPDX: `LicenseRef-MITNC-1.1`）发布，完整条款见 [`LICENSE`](./LICENSE)。
- 该许可证属于 **Source-Available License**，不是 OSI 认证的开源许可证；它在 MIT 风格宽松授权基础上，增加了针对特定 AI 模型提供方的“No Capture”排除条款。
- GNM 衍生网格、MediaPipe、Vosk、字体及其他第三方组件保留各自许可，不受本项目原创代码许可证替代。请查看[来源、改动及许可说明](Tools/THIRD_PARTY.md)和[随包声明](Tools/BuildTemplate/Assets/StreamingAssets)。

## 许可证

本项目原创代码采用 **MIT + No Capture License (MITNC-1.1)**（SPDX: `LicenseRef-MITNC-1.1`）。

该许可证在 MIT 风格授权基础上增加“No Capture”排除条款：其“Excluded Party”按行为定义，针对在训练/后训练通用或基础模型后，实施“不对称研究限制”或“不对称 VIP 门控”的实体；并包含安全港、30 天连续整改后恢复、独立用户临时会话推理等条款。完整定义、排除范围和恢复条件以根目录 [`LICENSE`](./LICENSE) 为准。

**注意**：MITNC-1.1 是源代码可用许可证，不是 OSI 认证的开源许可证。第三方组件仍按各自许可证发布，详见 [`Tools/THIRD_PARTY.md`](Tools/THIRD_PARTY.md)。
