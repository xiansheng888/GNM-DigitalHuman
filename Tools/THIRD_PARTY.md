# 第三方来源与修改

* 手机扫码使用 [ZXing.Net 0.16.11](https://www.nuget.org/packages/ZXing.Net/0.16.11)（Apache-2.0），原包 lib/netstandard2.0/zxing.dll。管理页使用 [qrcode 8.2](https://pypi.org/project/qrcode/8.2/)（BSD）本地生成 SVG。

* 可选的语音识别服务使用 [FunASR ONNX 0.4.13](https://pypi.org/project/funasr-onnx/0.4.13/) 和 ONNX Runtime。安装脚本从 ModelScope 下载 FSMN-VAD、Contextual Paraformer 和 CT-Transformer，仓库标识与 SHA-256 见 [模型清单](../KnowledgeServer/asr-models.json)。这三个模型不随 APK 或源码分发，使用前请核对各模型的许可。
* Google GNM 源码（Apache-2.0）来自 https://github.com/google/GNM ，参考提交 69a73d4e70c0daacdb2af9e71cc8e52260868781。
* Google GNM v4 OpenXR Head 权重来自 https://huggingface.co/google/gnm-v4/resolve/main/v4_0/gnm_openxr_head.npz 。SHA256 为 92b12b276fa9612c529ff58ff68847691ba31ec3551f498f8f7e32a5dc544229。离线转换包括三组身份、镜像坐标、翻转三角形绕序、移除外层眼球面片、添加顶点色、表情法线。包内只使用转换后的网格。GNM 及随附的舌部模型许可见 BuildTemplate/Assets/StreamingAssets/GNM-LICENSE.txt。
* Google MediaPipe Face Landmarker float16 v1 来自 https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task 。SHA256 为 64184e229b263107bc2b804c6625db1341ff2bb731874b0bcc2fe6544e0bc9ff。
* MediaPipe Unity Plugin v0.16.3 来自 https://github.com/homuler/MediaPipeUnityPlugin/releases/tag/v0.16.3 。发行包 SHA256 为 cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79。使用 Runtime 中 C# 和 Windows / Android 原生依赖，排除其他平台二进制、样例和无关模型。封装许可见 UnityProject/Packages/com.github.homuler.mediapipe/LICENSE.md。底层依赖包括 MediaPipe、OpenCV、Protobuf、Android NDK libc++。
* 当前为本机原型。对外分发前需根据目标平台、二进制依赖和素材逐项复核许可、告知及隐私要求。

* Prism UI 由 Google Fonts Noto Sans SC 裁剪并固定为 500 字重，SIL OFL 1.1 见 BuildTemplate/Assets/StreamingAssets/PrismUI-OFL.txt。
* Android C++ 共享运行库取自 Google NDK r28c (28.2.13676358) 的 ARM64 目录，原始库 SHA256 为 ab4e6c71b96b851de45a8a9bd86369e7dbc2130a44b3b4520564be94847910f2，见 Tools/ndk_runtime.py。Unity 本身继续使用随附的 NDK 编译。

* Android 本地语音使用Vosk Android 0.3.47（https://repo.maven.apache.org/maven2/com/alphacephei/vosk-android/0.3.47/）中的 arm64-v8a/libvosk.so 和 Vosk 中文小模型 vosk-model-small-cn-0.22（https://alphacephei.com/vosk/models/vosk-model-small-cn-0.22.zip）。Vosk 项目及该模型许可为 Apache-2.0，参见 https://github.com/alphacep/vosk-api 和 https://alphacephei.com/vosk/models 。本项目自行实现 JNI 绑定和界面。系统语音由操作系统提供。DeepSeek 密钥仅在知识库服务器上配置。

* Windows 使用 [whisper.cpp v1.8.2](https://github.com/ggml-org/whisper.cpp/tree/v1.8.2) 静态链接的 CPU 识别插件，关闭 OpenMP，在构建副本中隐藏断言的绝对路径。使用 [Whisper Small 多语言 Q5_1 模型](https://huggingface.co/ggerganov/whisper.cpp/blob/main/ggml-small-q5_1.bin)，SHA-256 为 ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb。许可文本在 WindowsVoice/LICENSE.txt，随 Windows 版一同分发。

* [Silero VAD 5.1.2](https://huggingface.co/ggml-org/whisper-vad) 用于客户端本地人声检测，模型校验见 WindowsVoice/prepare.ps1，MIT 许可随 Windows 版提供。

* 下列文本随构建副本一起放入 StreamingAssets。MediaPipe、Vosk 和模型使用 Apache-2.0，附 MediaPipe 许可文本及通知。Google.Protobuf.dll 3.20.0 及 System.Runtime.CompilerServices.Unsafe.dll 的许可文本分别取自 https://github.com/protocolbuffers/protobuf/blob/v3.20.0/LICENSE 和 https://github.com/dotnet/corefx/blob/v2.1.0/LICENSE.TXT 。
