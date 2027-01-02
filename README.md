# 霜翎 · Shuangling Life

霜翎是一款 Windows 桌面伙伴。她会跟随电脑时间起床、工作、休息和玩耍，头顶显示本机任务的进度。请按自己使用的软件选择一个版本。

| 版本 | Windows x64 单文件下载 | 单击霜翎 |
| --- | --- | --- |
| DeepSeek Harness 专版 | [Shuangling-Harness.exe](https://github.com/tiannanxingz/Shuangling-Life/releases/download/v3.2.1-harness/Shuangling-Harness.exe) | 查看小鲸鱼组件上次记录的余额及时间 |
| Codex 版 | [Shuangling-Life.exe](https://github.com/tiannanxingz/Shuangling-Life/releases/download/v3.1.0/Shuangling-Life.exe) | 查询 Codex 剩余额度和重置时间 |

[查看版本记录与校验值](https://github.com/tiannanxingz/Shuangling-Life/releases)

### 3.3 预览版 · 跟随应用启停

下载 [ChatGPT / Codex 版](https://github.com/tiannanxingz/Shuangling-Life/releases/download/v3.3.0-preview/Shuangling-Life.exe) 或 [DeepSeek Harness 版](https://github.com/tiannanxingz/Shuangling-Life/releases/download/v3.3.0-preview/Shuangling-Harness.exe)，将程序放在固定位置。首次打开后，右键 Windows 通知区域的霜翎图标，勾选「跟随 ChatGPT 启停」或「跟随 DeepSeek Harness 启停」。两个开关互相独立。

- 对应的桌面应用打开时，霜翎自动出现。最小化时保留，最后一个主窗口关闭或收进托盘约 3 秒后退出。网页标签和后台命令行进程不会触发跟随。
- 手动退出霜翎后，本次会话不会反复启动她。下次关闭并重新打开对应应用时恢复。若正在编辑语音设置，桌宠先隐藏，编辑窗口关闭后再退出。
- 开关默认关闭。启用后会在当前用户的 Windows 登录启动项中登记 ShuanglingFollow。这个小程序只检查当前登录会话里的应用窗口，不会启动 ChatGPT 或 Harness。取消两个版本的跟随后，登录启动项会移除，跟随程序会自行结束。
- 如果更换了桌宠程序的位置，打开新位置的程序，关闭并重新开启跟随即可更新路径。

### 3.3 预览版 · 语音设置

只想写台词时，下载并打开 [Shuangling-Voice.exe](https://github.com/tiannanxingz/Shuangling-Life/releases/download/v3.3.0-preview/Shuangling-Voice.exe) 即可。这个小工具不会启动桌宠、Codex 或 Harness。[3.3 预览版](https://github.com/tiannanxingz/Shuangling-Life/releases/tag/v3.3.0-preview) 的两个桌宠程序也内置了同一个窗口。右键霜翎，点动作册顶部的扬声器图标，或从托盘菜单选择「语音设置」。

<p align="center"><img src="docs/voice.png" width="370" alt="霜翎的语音设置窗口，包含动作姿势、台词编辑框和配音清单"></p>

1. 从日常、工作、互动或任务提醒中选择分组，点左右箭头切换。共 29 句动作台词和 4 句任务提醒。
2. 点击气泡编辑台词，勾选要配音的句子。「恢复原句」只重置当前一句。
3. 预设音量和语速，点击「保存设置」。按 Esc 或点「取消」会放弃本次修改。

目前只有文字预览，未接入合成、录音或播放。设置不会改变原有桌宠气泡。三个入口共用本机的 `%LOCALAPPDATA%\Shuangling\voice.json`，台词以明文保存在本机，不会上传。桌宠各自的位置、动作和任务设置仍分开保存。

<p align="center"><img src="docs/preview.gif" width="576" alt="早安、早餐、咖啡、飞行、冰雪魔法和抱玩偶"></p>

## 开始使用

在 Windows 10 或 11（64 位，.NET Framework 4.8）上双击下载的程序。动画已内置，首次启动时霜翎会出现在主屏右下角。程序没有数字签名，下载后可以对照发布页的 SHA-256 校验值。

升级时请从系统托盘退出旧版，再运行新版。重复启动同一版本会把霜翎带回主屏。本程序与 ChatGPT 内置 Pets 独立运行。

| 操作 | 功能 |
| --- | --- |
| 左键单击 | 查看所选版本的余额记录或额度 |
| 鼠标停在头顶任务条上 | 暂停轮换，查看各项任务的完整标题、状态、已用时间和更新时间 |
| 右键 | 打开动作册，选择动作或播放模式 |
| 按住左键拖动 | 移动霜翎 |
| 滚轮 | 调整大小 |
| 齿轮 | 调整播放速度、置顶、特效、待机视线跟随和任务标题 |
| 系统托盘 | 找回、隐藏、暂停或退出。3.3 预览版还包含语音设置和跟随开关 |

<p align="center"><img src="docs/task.png" width="258" alt="使用虚构任务标题演示两项任务轮换和计时"> <img src="docs/gallery.png" width="325" alt="动作册的互动页"></p>

## 29 套动作

| 分组 | 动作 |
| --- | --- |
| 日常 | 早安、早餐、吃饭、奶茶、咖啡、午睡、晚安、睡觉 |
| 工作 | 上班、工作、阅读、思考、记录、检查、完成任务、下班、加班 |
| 互动 | 打招呼、比心、害羞、生气、委屈、开心、玩游戏、跳舞、追蝴蝶、飞行、冰雪魔法、抱玩偶 |

选择动作卡可单套循环。顺序播放会从早安走到晚安和睡觉。自动作息按本地时间从相应时段的动作中选择。工作页还可以单独选择安静待机。

动画由角色关键姿势和插值过渡帧组成。每套保存 73、97 或 121 帧，另有待机和 16 个视线方向。实际显示帧率取决于设备和播放设置。部分大幅动作可能有短暂重影。

## DeepSeek Harness 专版

启动 `Shuangling-Harness.exe`，照常在 [DeepSeek Harness](https://www.deepseek.com/harness/) 桌面端开始一个任务。出现「第 4 步」表示当前执行到第 4 步。总步数未知，数字仅表示步骤序号。鼠标停在任务条上，可查看多项任务、工具调用、等待批准等状态。没有活动任务时显示「等待新任务」。

<p align="center"><img src="docs/harness.png" width="340" alt="两项虚构的 Harness 任务及当前步骤"></p>

- 这个独立程序只监测 Harness，保留 29 套动作和自动作息。与 Codex 版同时启动会显示两个窗口。偏好单独保存在 `%LOCALAPPDATA%\Shuangling\harness.json`。
- 已用 Windows 桌面端 0.3.0-rc.4 的 v4 会话记录验证。每 2 秒只读检查 `DSH_HOME`（默认 `~/.dsh`）下的 `sessions/*/*/`，根据 `storages/workspace.json` 排除归档会话。每次最多检查 32 个文件，最多显示 8 项，跳过子任务。记录延迟或超大单次写入可能导致漏报。
- 程序在内存里解压本地事件，按事件类型、时间、标题和步骤更新显示，不展示聊天正文或命令内容。**右键 → 齿轮 → 任务标题 → 隐藏** 可停止读取并隐藏任务条。进行中的任务超过 12 分钟无新事件会暂时移出列表，结束状态保留 45 秒。
- 单击读取可选小鲸鱼组件的 `.dshw-usage.json` 本地账本，标明记录时间。只有当天的记录才显示今日用量。缺少账本或记录不可用时会提示，任务进度仍可独立使用。余额可能有延迟，请以账户页面为准。
- 不读取密钥或登录凭据，不发起模型请求，不修改 Harness 的设置或插件。运行参数 `--harness-check` 可在当前目录的 `qa/harness-check.txt` 查看识别数量、无法读取的数量和余额记录是否过期，不输出标题或金额。

### Harness 更新后

霜翎 3.2.1 按会话文件的结构判断兼容性。只更新桌面端版本号不需要重装霜翎。它按 [Harness 会话文件命名规则](https://github.com/deepseek-ai/deepseek-harness/blob/master/packages/session/session-persistence-jsonl/src/format.ts) 识别 `session.vN.jsonl` 和 `session.vN.jsonl.zstd`，在同一会话中只选版本号最高的一代，并核对文件头。只要关键事件结构兼容，调整字段顺序、增加无关字段或更换上述两种存储方式都能继续读取。

无法读取某份记录时，霜翎会重试并提示「记录异常」或在其他任务旁标记警告。悬停可看说明。此时不会用旧版文件里的任务充当当前进度。归档索引格式无法确认时会暂时隐藏标题。余额账本异常只影响余额显示。

如果后续版本更改会话目录、事件含义、压缩方式或账本结构，仍可能需要新版适配。程序不会自行下载或安装补丁。

## Codex 版的任务标题与隐私

头顶默认显示一行任务标题、状态和已用时间。多项任务每隔 7 秒轮换，`1/2` 表示当前展示两项中的第一项。把鼠标停在任务条上可以同时查看各项进度。计时从本轮任务开始，包含等待回应的时间。本地记录没有提供可靠的完成百分比。

<p align="center"><img src="docs/tasks.png" width="320" alt="悬停任务条后展开的两项虚构任务"></p>

分享屏幕前可在 **右键 → 齿轮 → 任务标题 → 隐藏** 关闭读取和显示。

- 每 2 秒在后台检查本机 Codex 最近 8 个未归档主会话。根据事件时间判断活跃状态。即使 Windows 暂时没有更新文件修改时间，新的任务事件也能生效。
- 程序使用 Windows 自带的 SQLite 以只读模式查阅 `CODEX_HOME`（默认为用户目录下的 `.codex`）中的 `state_5.sqlite`，并检查 `sessions` 中的本地事件头。仅用会话名称、时间和事件类型，不显示对话正文、命令或工具结果，不向 GitHub 上传任务数据。未命名任务显示“Codex 任务”。
- 完成、中断或失败的记录保留约 45 秒。活动任务超过 12 分钟无新记录会暂时移出列表。没有活动记录时显示“等待新任务”，无法打开本地索引时显示“暂未连接”。此功能依赖本机 Codex 记录，无法读取纯网页会话。记录格式改变或单轮日志过大时可能漏报。
- 单击查询额度时，程序调用本机已登录的 Codex 客户端读取账号返回的额度窗口。没有对应客户端或网络不可用时，查询可能失败。动画可离线使用。
- 位置和偏好设置保存在 `%LOCALAPPDATA%\Shuangling\life.json`。跟随开关及程序路径按当前 Windows 用户分别保存。

## 本地构建

使用 Windows x64、.NET Framework 4.8 和 .NET 9 SDK。仓库包含完整播放资源，无需图像生成工具、GPU 模型或 Git LFS。请预留约 1 GB 磁盘空间。

1. 克隆本仓库，进入项目目录。
2. 使用 PowerShell 运行 `./build.ps1 -Harness` 生成 Harness 专版，运行 `./build.ps1` 生成 Codex 版，或运行 `./build.ps1 -Voice` 生成独立语音设置工具。
3. 在生成的 `bin` 目录里打开对应的单文件程序。

Harness 首次构建会从 NuGet 恢复 `dependencies.csv` 中固定版本的解压库和依赖，校验 SHA-256 后嵌入程序。运行时无需安装这些库。详见 [第三方声明](THIRD-PARTY-NOTICES.txt)。

构建独立语音设置工具时只提取 29 张动作预览帧。构建脚本会在临时配置上测试台词切换、保存、恢复和并发编辑，生成的窗口截图位于 `qa/`。测试不会启动桌宠。

每次构建 Harness 专版都会先运行独立的 `bin/SessionFormatTests.exe`。测试使用临时目录中的模拟数据，不启动桌宠，覆盖多代日志、字段顺序、时间格式、增量写入、步骤、审批、并行任务、异常恢复和过期余额。测试中的 v5 及更高代号是模拟样例。失败会中止本次构建。另可运行 `./bin/SessionFormatTests.exe --local-summary` 只读核对本机会话，结果写入 `qa/harness-check.txt`。

`src/` 包含 WPF 界面、播放控制、状态读取及测试代码。`store/` 包含 31 个动画序列文件。每个文件以小端 32 位帧数开头，随后依次存放各帧的 32 位字节长度和 PNG 数据。

用参数 `--test` 运行成品可检查帧解码和时间表。结果位于当前工作目录的 `qa/test.txt`。在项目根目录用 Python 3 运行 `tests/task_feed.py` 可验证任务状态切换，测试只使用临时目录和虚构会话。
