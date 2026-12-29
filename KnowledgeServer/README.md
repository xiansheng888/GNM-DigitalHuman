# 数字人本地知识库

## 日常使用

1. 在项目根目录双击 `Start-Knowledge.cmd`，首次同步大文件时请等索引完成。已启动时再次双击会直接打开 [本机查询页面](http://127.0.0.1:18643/)。
2. 选择校务管理、游戏开发或就业辅导。各库只查询自己的子目录。点击示例问题可填入编辑框，仍需选择查原文或智能问答。
3. **查原文**只在本机检索，支持 Ctrl + Enter。**智能问答**会把问题、选中的上一问和最多 4 条相关文字片段及章节名传给 DeepSeek，会使用 API 额度。检索和索引不需要联网。没有配置密钥时仍可查原文。
4. 追问时勾选「追问时带上上一问」，再把输入框内容换成新问题。页面仅保留上一问，不保存聊天记录。切换库会清空上一问。
5. 双击 `Stop-Knowledge.cmd` 停止服务，或在启动窗口按 Ctrl+C。关闭网页不会停止服务。重启电脑后需要重新启动。

## 资料更新

将可信的本地文档放在项目根目录下的对应目录中，也可创建子目录。修改后点击「同步文档」，或重启服务。新增或修改的文件会重建索引，移走的文件会从索引中移除，未变化的文件会跳过。服务不会写入原文件。同步时查询可能需要等待。

| 目录（相对 KnowledgeData/documents） | 库标识 | 建议提问 |
| --- | --- | --- |
| 01_校务管理 | school | 教师调课需要提交哪些信息？ |
| 02_游戏开发 | game | 如何优化 UI 绘制性能？ |
| 03_就业辅导 | career | 面试时怎样介绍项目经历？ |

网页和数字人均使用默认检索范围。文件名以 `示例_` 开头的文档保留在清单中，不参与默认检索。填入例题只会填充输入框，不改变检索范围。

**切换正式资料时**，把示例和其他临时文件移出整个 documents 目录，放入正式文档并同步，通过「文档清单」确认旧文件消失。当前没有制度审核、生效日或新旧版自动判定，请人工保留适用版本，注明适用对象和日期。

- PDF 以文件实际页码定位。DOCX 按章节与正文段落起点或表格行号定位，段号与排版页号不同。
- XLSX 按可见工作表处理，首个非空行作为列名，公式取文件缓存值。Markdown 支持带首尾竖线的简单表格。复杂合并表头请先整理成单行表头。表头、空值和空白行会影响结果。
- TXT 和 Markdown 优先使用 UTF-8，也尝试 GB18030。扫描页、截图和插图未做 OCR。传统 DOC、XLS 请另存为 DOCX、XLSX。页面清单会提示解析失败、部分图片和文字过少的页面。
- 解析与检索可能漏掉内容。引文校验检查编号、原文子串和部分数字，不能保证回答语义正确。涉及制度或招聘时请核对原文。

## 数字人专家问答

1. 双击项目根目录的 `Start-Knowledge.cmd`，确认网页可用。Windows 运行 `Builds/Windows/Prism.exe` 或在 UnityProject 中运行 Portrait 场景。自由聊和知识库共用服务器，Windows 和 Android 都优先使用服务器识别，两端均在客户端朗读，关闭数字人窗口不会停止知识库。
2. 安卓安装 `Builds/Android/Prism.apk`。通过 USB 连接一台已授权调试的手机，双击 `Connect-Android-Knowledge.cmd` 将手机本机的 18643 端口转到电脑。插拔后需要重新连接。仅在可信手机上启用，转发期间手机上的其他程序也可能访问该服务。拔线或运行 `.\Connect-Android-Knowledge.cmd disconnect` 可断开。断开后手机自由聊和查库都不可用。新版无需在手机端配置密钥。
3. 选择霜白、赤铜或靛蓝，打开「智能对话」，默认分别进入校务管理、游戏开发和就业辅导。点击「填入例题」后可编辑，再点「发送」。也可点「说话」，结束后确认识别文字并发送。查库问题最长 360 字。
4. 回答下方显示资料文件名和位置，朗读只读正文，最长 320 字。无依据时会提示。若生成服务不可用或引文未通过校验，可能仅展示本机检索片段。可在网页查阅原文。
5. 「追问关」点亮后下一问会带上该角色上一次有出处的问题，用完自动关闭。「切自由聊」进入原有通用聊天。切换形象或模式都会清空当前记录和草稿，停止播放。已提交给云端的请求无法撤回。
6. 校务文件仍需人工核对。含模拟教务平台的资料即使移除了示例文件名前缀，也可能被标为模拟流程。识别企业制度与模拟内容使用文字线索，正式使用前请移除全部试用文件。

## Windows 本地语音识别

FunASR 作为知识库的可选组件运行。已安装的电脑仍用根目录下的 `Start-Knowledge.cmd` 和 `Stop-Knowledge.cmd` 启停。启动后会在后台加载模型，打开 [健康检查](http://127.0.0.1:18643/api/health) 看 `asr.ready`，为 true 表示加载成功。外层 `ready` 只表示文字服务就绪。

Windows 客户端、Windows Unity 编辑器和 Android 客户端在「智能对话」录音结束后请求此接口。若服务忙、未连接或 6 秒内未收到结果，Windows 使用本地 Whisper，Android 使用内置 Vosk，继续识别同一段录音。FunASR 明确返回静音时提示重说，不启动备用识别。下一次录音仍会优先尝试 FunASR。问答仍需连接知识库。

首次安装或修复时，先停止服务。确认 Windows 已安装 Python、uv 和 curl.exe，在项目根目录运行以下命令。

```powershell
.\KnowledgeServer\Setup-ASR.cmd
.\Start-Knowledge.cmd
```

安装脚本使用 uv 创建独立的 Python 3.11 环境，从 PyPI 安装 FunASR ONNX 运行库，并从 ModelScope 下载模型，按 `asr-models.json` 中的 SHA-256 校验。文件在 `KnowledgeData/asr/` 下，不进入 Git。下载中断可重新运行安装脚本，已校验的文件会跳过。模型加载失败时，可在项目根目录运行 `.\KnowledgeData\asr\.venv\Scripts\python.exe -B -u KnowledgeServer\asr_worker.py` 查看启动错误。看到 ready 后按 Ctrl+C 退出。

识别时只使用本机 CPU。服务通过内存管道将音频交给常驻进程，依次进行 FSMN 语音检测、Contextual Paraformer 中文识别和 CT-Transformer 标点恢复。识别接口不调用 DeepSeek，不写录音文件，也不记录请求正文或转写文本。发送识别后的文字到问答接口是单独的操作。服务只监听本机，勿将整个管理端口直接开放至校园网。

### 三个角色的热词

Windows 和 Android 使用当前角色对应的词表。切换角色后，下一段录音自动使用新词表。专家问答和自由聊的语音草稿都可在本机检索同角色资料来判断术语。自由聊生成回答时仍然不查库。旧客户端不提供角色时仍能使用无热词识别。离线 Whisper 和 Vosk 不使用服务器词表。

1. 在管理网页点击「同步文档」或重启服务。系统从标题、问题行和多段正文中提取候选词，按角色存入本机知识库的 SQLite 表 `voice_index`，每个角色最多 2000 个。新增、替换、删除文档会刷新受影响的角色。跳过文件名以「示例_」开头的资料、未成功解析的文件和校务库中标为企业制度的片段。其他临时文档仍会影响结果。
2. 首轮识别在内置词和手工词之后补充最多 20 个靠前的自动术语。服务器用首轮草稿检索对应资料，核对拼音、同句中其他主题词和文档中的搭配。例如资料中有「值类型与引用类型」时，问题中出现「值类型和饮用类型」可提示纠错。独立的「饮用水」缺少依据，会保留原样。
3. 只有发现可疑术语且时间充足时，才把候选词和相关搭配放到热词前面，对内存中的同一段语音再识别一次。每次最多修正一处。强同音证据允许两轮都听错时按上下文纠正，近音需要第二轮确认。若两轮出现其他文字分歧、检索忙或超时，保留首轮。建议重要问题使用「先确认」。

查看 [健康检查](http://127.0.0.1:18643/api/health) 中的 `asr.auto_terms` 可了解各角色候选词数。`asr.pinyin` 为 false 表示缺少拼音依赖，首轮热词仍可使用。旧版环境可停止服务后重新运行 `KnowledgeServer/Setup-ASR.cmd`，它会为知识库主进程补装 pypinyin，然后重新启动知识库即可。自动提词不会改写以下手工词表。

| 角色 | base | 可自行维护的文件（相对项目根目录） |
| --- | --- | --- |
| 霜白 · 校务管理 | school | `KnowledgeData/asr/hotwords/school.txt` |
| 赤铜 · 游戏开发 | game | `KnowledgeData/asr/hotwords/game.txt` |
| 靛蓝 · 就业辅导 | career | `KnowledgeData/asr/hotwords/career.txt` |

通用词表在 `KnowledgeServer/hotwords.py`。请在服务器上按需创建上表目录和本地文件，填入组织专用词，文件不进入 Git，迁移服务器时单独备份。使用 UTF-8 纯文本，每行一个词，不加权重、序号或空格。保存后下一次识别生效，无需重启或更新 APK。文件不存在或不可读时继续使用通用词表。

每个词限 2 至 10 个模型词表内的字符。英文字母转为小写，重复、过长和含未知字符的词会跳过。每个角色含内置词最多取前 80 个有效词。比如 C# 用 csharp 提示，识别后再规范为 C#。热词只为模型提供提示，不保证每次命中。优先添加辨识度高的短语，避免为常用同音词添加过多近似写法。

### 语音接口

向 `http://127.0.0.1:18643/api/transcribe` 发送 POST 请求，Content-Type 为 `application/json`，请求结构为 `{"audio":"<Base64 编码的 PCM 数据>","base":"game"}`。可省略 base，指定时只支持 school、game、career。响应中的 `base` 和 `hotword_count` 表示本次选择的角色和加载的有效词数，并非识别命中的词数。使用标准 Base64，不加前缀或换行。音频为 16000 Hz、单声道、有符号 16 位小端 PCM 裸数据，时长 0.3 至 21 秒。请在客户端先转换采样率及声道，裸数据本身不含这些信息。不要传 WAV 文件头、压缩音频或 multipart 表单。

成功返回 `transcript`、音频长度 `duration_ms` 和服务端识别总耗时 `processing_ms`。首轮的 `hint_count` 表示有效词表与自动候选的重合数，`dynamic_hint_count` 表示第二轮与动态候选的重合数。`passes` 为有效识别轮数，`corrected` 表示上下文纠错是否改动了首轮文字。未听清或静音时仍返回 HTTP 200，`transcript` 为空且带 `error` 提示，此时不要提交问答。每次只识别一段录音。HTTP 错误消息在 `detail` 字段中。

| HTTP 状态 | 处理方式 |
| --- | --- |
| 400 / 413 / 415 | 检查编码、时长和请求类型 |
| 408 / 429 | 上传超时或识别忙，稍后重试 |
| 503 | 检查模型和进程，必要时重跑安装脚本并重启 |

## 本机运行与迁移

请先按照[仓库首页](../README.md)安装依赖并准备模型。手动启动可在项目根目录执行以下命令。

```powershell
python -B -u KnowledgeServer/app.py
```

Python FastAPI 服务只监听 127.0.0.1 的 18643 端口，无需开放防火墙。它面向单人试用，无用户权限区分，本机其他程序也可以访问。请勿将其直接开放给学校网络或公网。Windows 和 Android 的两种对话模式共用此服务。

- SQLite 数据库位于 `KnowledgeData/database/knowledge.sqlite`，含原文片段及向量，按内部文件管理。使用 jieba 分词、中文双字组合与 FTS5 BM25，配合 BGE 512 维向量余弦相似度，根据排名和命中词覆盖率合并结果。暂未在数百份资料上压测。
- 迁移时备份 documents 和 models，无需复制本机的 runtime 或 database。新电脑用支持 SQLite FTS5 的 Python 3.14 新建虚拟环境，在项目根目录运行 `python -m pip install -r KnowledgeServer/requirements.txt`。需保留三个资料目录。旧版 CentOS 的系统库与 Python 包兼容性尚未验证。
- 模型目录 `KnowledgeData/models/bge-small-zh-v1.5/` 需要 config.json、tokenizer.json 和 model.safetensors。当前使用 BAAI/bge-small-zh-v1.5，NumPy 在 CPU 上运行，采用 CLS 归一化和近似 GELU。更换模型时应同步修改编码器和 library.py 的 VERSION，并重建索引。
- `DEEPSEEK_API_KEY` 由服务进程从环境读取，`PRISM_MODEL` 可选。修改后重启。不要把密钥写入源代码或知识文档。本地资料、模型、索引和运行日志已排除在 Git 之外，请单独备份。
- 冷启动失败时先查看启动窗口，检查 Python、模型文件、端口和三个目录。若需要重建索引，先停止服务，将 database 整个目录改名备份，再重新启动。不要删除 documents 或 models。

## 本地接口

POST 需使用 application/json。自由聊用 `POST /api/chat`，请求体示例为 `{"avatar":0,"turns":["你好"]}`。avatar 为 0、1 或 2。turns 为前六轮问答与当前问题组成的字符串数组，长度为 1 到 13 的奇数。问题最多 500 字，旧回答最多 1200 字。响应含 reply 或 error。服务器负责角色提示、模型、密钥和限流，自由聊生成回答时不检索资料。两种问答共用每分钟 12 次的云端请求额度。

知识库问答和检索共用请求结构，例如 `{"base":"game","question":"如何减少 Unity 的 GC 分配？","previous":"","include_examples":false}`。后两个字段可省略，问题最多 360 字。客户端仅在同一知识库追问时传入 previous。

| 方法 | 路径 | 用途 |
| --- | --- | --- |
| GET | /api/health | 服务是否就绪 |
| POST | /api/transcribe | 本机语音转文字，返回 transcript |
| GET | /api/status | 库、文件、片段数、解析提示和密钥是否已配置 |
| POST | /api/sync | 请求体为 {}，同步并返回变更统计 |
| POST | /api/search | 本地检索，返回 sources |
| POST | /api/chat | 自由聊，返回 reply 或 error |
| POST | /api/ask | 检索并请求 DeepSeek，返回 answer、sources 和 notice |

sources 内含相对路径 path、位置 location、章节 section、正文 body、示例标记 example，智能回答还附 quote。检索分数仅用于排序。只有 status 为 answered 才表示有校验过引文的生成回答。found 表示仅有检索结果，insufficient 表示资料不足，unverified 表示引文校验未通过，local_only 表示云端未启用、请求失败或触发限流。
