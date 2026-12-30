# 数字人本地知识库

## 日常使用

1. 在项目根目录双击 `Start-Knowledge.cmd`，首次同步大文件时请等索引完成。已启动时再次双击会直接打开 [本机查询页面](http://127.0.0.1:18643/)。
2. 选择校务管理、游戏开发或就业辅导。各库只查询自己的子目录。点击示例问题可填入编辑框，仍需选择查原文或智能问答。
3. **查原文**只在本机检索，支持 Ctrl + Enter。**智能问答**会把问题、选中的上一问和最多 4 条相关文字片段及章节名传给 DeepSeek，会使用 API 额度。检索和索引不需要联网。没有配置密钥时仍可查原文。
4. 追问时勾选「追问时带上上一问」，再把输入框内容换成新问题。页面仅保留上一问，不保存聊天记录。切换库会清空上一问。
5. 双击 `Stop-Knowledge.cmd` 停止服务，或在启动窗口按 Ctrl+C。关闭网页不会停止服务。重启电脑后需要重新启动。

## 局域网客户端

启动服务后，本机管理页顶部显示局域网客户端地址。若显示「仅本机」，请核对服务器 IPv4 地址、端口占用和启动日志。局域网入口与本机管理入口共用 TCP 18643，但协议和绑定的网卡地址不同。

- 已配置的电脑只需运行 `Start-Knowledge.cmd`。将配套的整个 `Builds/Windows` 目录或 `Builds/Android/Prism.apk` 提供给可信用户。PC、手机和服务器需要在允许的同一 IPv4 子网，网络需允许设备互访。使用校园 Wi-Fi 时请确认没有无线客户端隔离。服务器需开机，配置 DeepSeek 的服务端还需能访问云端。
- 新部署先安装 `KnowledgeServer/requirements.txt`，在项目根目录运行 `python -B KnowledgeServer/lan.py 10.0.0.20/24`，用有网关的物理网卡地址和实际前缀长度替换示例。建议在路由器固定地址。随后重启服务并运行 `.\Tools\build.ps1 -Platform Both`。编辑器进入运行模式时读取本机配置，打包时仅写入构建副本。若主机防火墙限制入站，仅放行对应本地地址、Python 程序、TCP 18643 和指定来源子网。
- 局域网使用 `https://服务器IP:18643`，客户端核对打包时固定的证书。仅开放精简的 `GET /api/health` 和需要应用凭据的 `POST /api/ask`、`/api/chat`、`/api/transcribe`。浏览器不会自动信任该自签证书，客户端不需要手工安装证书。管理、文档清单、全文检索、同步和停服仅在服务器本机使用。
- `KnowledgeData/lan` 是私有部署目录，禁止提交或外发。其中服务端私钥和 DeepSeek 密钥均不打包。客户端携带共享应用凭据，可从安装包提取，不能替代个人登录和角色权限。只在受信任的局域网试用，所有获准客户端共享资料访问范围和 API 额度。不要把该版本的安装包公开发布或设置公网端口转发。
- 证书有效期两年。更换地址、更新证书或撤销旧安装包权限时，先停止服务器并安全移走原 `KnowledgeData/lan`，重新生成配置、启动服务和打包分发。如需恢复本机开发模式，移走配置后重启并重新打包。

### 服务器更换 IP

只改一处配置来源即可。服务器的 `KnowledgeServer/app.py` 调用 `lan.py` 读取 `KnowledgeData/lan/client.json` 中的 `interface` 来绑定网卡。客户端用同一文件的 `url`、`certificate` 和 `access`。证书包含服务器 IP，所以要重新生成整套配置，不能只编辑 URL。手机或其他客户端自己的 IP 在允许的子网内变化时无需重新打包。

1. 在服务器上运行 `ipconfig`，确认新地址已分配给正确的网卡。子网掩码 `255.255.255.0` 对应 `/24`。先双击根目录的 `Stop-Knowledge.cmd`，等待服务退出。若 Unity 正在播放，请退出播放模式。
2. 在项目根目录打开 PowerShell。将下面示例地址换成实际 IPv4 和前缀长度。备份目录内含密钥，应保密。

   ```powershell
   $backup = 'lan-backup-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
   Rename-Item -LiteralPath .\KnowledgeData\lan -NewName $backup -ErrorAction Stop
   python -B .\KnowledgeServer\lan.py 10.0.0.20/24
   ```

3. 仅在生成成功后双击 `Start-Knowledge.cmd`。检查本机管理页顶部显示的新 HTTPS 地址。若生成失败，保留备份，检查网卡及前缀后再操作。回退时需恢复原地址和原配置目录。
4. 在项目根目录执行 `.\Tools\build.ps1 -Platform Both`。分发新的整个 `Builds/Windows` 文件夹，并覆盖安装新的 `Builds/Android/Prism.apk`。之前生成的 ZIP 需重新压缩。若打包机与服务器分开，只将新 `client.json` 安全复制到打包机相同相对位置，私钥留在服务器。

Unity 端可在 `DigitalHuman/GameLogic/PortraitStudio.cs` 的 `LocalProfile()` 查看读取位置，在 `DigitalHuman/Editor/PortraitBuilder.cs` 的 `PortraitConnection` 查看构建时的写入逻辑，在 `DigitalHuman/GameLogic/UI/StudioKnowledge.cs` 的 `ConfigureKnowledge()` 查看运行时连接逻辑。编辑器重新进入播放模式即可读取新配置。保留脚本中的 `127.0.0.1` 用于本机管理及无局域网配置时的开发模式。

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
2. 安卓安装 `Builds/Android/Prism.apk`。局域网版本使用构建时写入的 HTTPS 地址，无需 USB 转发。只有未配置局域网的本机开发版才使用 `Connect-Android-Knowledge.cmd`。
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

音频识别使用本机 CPU。服务通过内存管道将音频交给常驻进程，依次进行 FSMN 语音检测、Contextual Paraformer 中文识别和 CT-Transformer 标点恢复。服务器不保存录音，不记录请求正文和转写文字。可选的 DeepSeek 语义纠错只接收文字，先于用户确认和问答发送。管理页面只在服务器本机提供，局域网客户端使用单独的 HTTPS 入口。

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

### DeepSeek 语义纠错

配置了服务器环境变量 `DEEPSEEK_API_KEY` 后，默认开启第四步。查看 [健康检查](http://127.0.0.1:18643/api/health) 中的 `asr.semantic_enabled` 判断是否启用。该字段表示配置状态，不代表云端当前能及时回复。在启动服务的环境里设置 `PRISM_ASR_SEMANTIC=0` 并重启，可单独关闭语义纠错，仍能使用前三步和 DeepSeek 问答。

- Windows 和 Android 共用此功能。专家问答和自由聊都适用。即使选择「先确认」，有疑点的草稿也可能在点击「发送」前发给 DeepSeek，消耗一次 API 额度。取消操作不能撤回已送出的文字。
- 一轮最多请求一次，只发领域、当前文字草稿、最多 6 个候选替换及位置，不上传音频、文档正文或对话历史。包含常见账号、联系方式或连续长数字等线索的草稿跳过云端检查。过滤并非完整脱敏，敏感场景请关闭此功能。
- 服务器从当前角色的内置词和自动词典中找同音、近音和少量英文拼写候选。模型只能返回候选编号或 0。只在原句中替换一处，保留其他内容。静音、未指定角色、本地已经纠正、没有候选或草稿不在 4 至 180 字范围内时跳过。没有进入候选表的术语无法通过本步骤纠正。
- 云端语义纠错最多等待 2 秒，与本地纠错共享自请求开始计时的 4.8 秒预算。超时立即返回提交给 DeepSeek 前的本地草稿，迟到的回复不会覆盖草稿。时间不足、服务异常、限流或返回格式不符时也保留本地结果。云端超时、异常或结果无效后暂停 30 秒。客户端原有 6 秒超时、离线备用机制和正常问答的等待时间保持不变。

管理页刷新后可查看最近一次云端校对状态，也可查看健康检查中的 `asr.last_semantic`。重启后从 `none` 开始，只保留状态，不记录问题。跳过校对时不会清除上次状态。

### 语音接口

向 `http://127.0.0.1:18643/api/transcribe` 发送 POST 请求，Content-Type 为 `application/json`，请求结构为 `{"audio":"<Base64 编码的 PCM 数据>","base":"game"}`。可省略 base，指定时只支持 school、game、career。响应中的 `base` 和 `hotword_count` 表示本次选择的角色和加载的有效词数，并非识别命中的词数。使用标准 Base64，不加前缀或换行。音频为 16000 Hz、单声道、有符号 16 位小端 PCM 裸数据，时长 0.3 至 21 秒。请在客户端先转换采样率及声道，裸数据本身不含这些信息。不要传 WAV 文件头、压缩音频或 multipart 表单。

响应的 `semantic_status` 中，`corrected` 表示采用了云端建议，`kept` 表示模型选择保留原文，`skipped` 或 `disabled` 表示跳过或关闭。其他状态沿用本地结果，包括 `timeout`、`cooldown`、`busy`、`limited`、`unavailable`、`invalid` 和索引已更新的 `stale`。

成功返回 `transcript`、音频长度 `duration_ms` 和服务端识别总耗时 `processing_ms`。首轮的 `hint_count` 表示有效词表与自动候选的重合数，`dynamic_hint_count` 表示第二轮与动态候选的重合数。`passes` 为有效识别轮数，`corrected` 表示上下文纠错是否改动了首轮文字。未听清或静音时仍返回 HTTP 200，`transcript` 为空且带 `error` 提示，此时不要提交问答。本机模型一次只识别一段录音，等待云端时不占用识别进程。HTTP 错误消息在 `detail` 字段中。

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

管理及文档操作只监听本机回环地址。下面的接口表适用于本机。局域网只提供前文列出的客户端接口。

- SQLite 数据库位于 `KnowledgeData/database/knowledge.sqlite`，含原文片段及向量，按内部文件管理。使用 jieba 分词、中文双字组合与 FTS5 BM25，配合 BGE 512 维向量余弦相似度，根据排名和命中词覆盖率合并结果。暂未在数百份资料上压测。
- 迁移时备份 documents 和 models，无需复制本机的 runtime 或 database。新电脑用支持 SQLite FTS5 的 Python 3.14 新建虚拟环境，在项目根目录运行 `python -m pip install -r KnowledgeServer/requirements.txt`。需保留三个资料目录。旧版 CentOS 的系统库与 Python 包兼容性尚未验证。
- 模型目录 `KnowledgeData/models/bge-small-zh-v1.5/` 需要 config.json、tokenizer.json 和 model.safetensors。当前使用 BAAI/bge-small-zh-v1.5，NumPy 在 CPU 上运行，采用 CLS 归一化和近似 GELU。更换模型时应同步修改编码器和 library.py 的 VERSION，并重建索引。
- `DEEPSEEK_API_KEY` 由服务进程从环境读取，`PRISM_MODEL` 可选。修改后重启。不要把密钥写入源代码或知识文档。本地资料、模型、索引和运行日志已排除在 Git 之外，请单独备份。
- 冷启动失败时先查看启动窗口，检查 Python、模型文件、端口和三个目录。若需要重建索引，先停止服务，将 database 整个目录改名备份，再重新启动。不要删除 documents 或 models。

## 本地接口

POST 需使用 application/json。自由聊用 `POST /api/chat`，请求体示例为 `{"avatar":0,"turns":["你好"]}`。avatar 为 0、1 或 2。turns 为前六轮问答与当前问题组成的字符串数组，长度为 1 到 13 的奇数。问题最多 500 字，旧回答最多 1200 字。响应含 reply 或 error。服务器负责角色提示、模型、密钥和限流，自由聊生成回答时不检索资料。问答和语义纠错共用每分钟 12 次的云端请求额度。最近一分钟已有 6 次云端请求时跳过语义纠错，为问答保留容量。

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
