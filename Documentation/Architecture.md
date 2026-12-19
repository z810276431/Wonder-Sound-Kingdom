# 工程架构

`GameBootstrap` 只在 `00_Bootstrap` 场景初始化常驻根对象，按存档 → 音频 → 语音 → 输入 → 界面 → 更新服务 → 流程的顺序创建服务。进入 Play 或玩家启动时自动启动，不需要 Inspector 引用连接。

本期使用一个启动场景和逻辑页面，避免多个轻量菜单场景重复创建服务。森林、动物辨声、音乐会都通过同一流程协调器接入公共能力；后续可在不改核心玩法的前提下拆场景。

程序集依赖：`WonderSound.Runtime → WonderSound.Core`；`WonderSound.Editor → Runtime / Core`；测试依赖二者。Core 禁止 Unity 引用，服务不直接依赖小游戏会话。

| 模块 | 当前契约 |
| --- | --- |
| `InputService` | 统一 Navigate / GameCommand，设备事件与 BindingChanged；独占设备读取 |
| `AudioService` | 音效池、单独方向/旋律音源、背景音乐；Voice/Effects/Music Mixer 分组，语音时压低音乐 |
| `VoiceService` | Say / SayThen / Enqueue，Repeat，Pause / Resume，ClearScene；字幕及完成事件；唯一语音音源 |
| `SaveService` | Progress / Settings，实际 JSON 序列化；SaveProgress / SaveSettings 返回成功状态；SaveFailed 事件 |
| `AtomicStore<T>` | 编码器注入，原子替换、备份验证和恢复；无 Unity 依赖 |
| `ForestSession` | 网格位置、受状态约束的移动、聆听、暂停、恢复与一次性领奖 |
| `MusicSession` | 示范/演奏状态，顺序匹配、出错重试、分段保存 |
| `AnimalSession` | 当前问题、正确答案、重试与完成状态 |
| `StoryWorkshopSession` | 校验故事地点、动物朋友和声音卡片选择；自由组合，不进入奖励或存档 |
| `GameView` | 仅界面绘制、焦点和指针事件，不读键盘/手柄，不写存档 |
| `GameFlowManager` | 接收统一行为，调用玩法和服务，决定何时存档/切页/播放提示 |

控制器与服务在销毁时解除所有订阅。进入菜单会取消旧方向/旋律协程、清理旧语音，避免旧完成回调改变新页面。恢复寻宝将暂停/聆听统一回到 Playing；恢复音乐会重新播放本段。

语音按短语 ID 组织于 `VoiceCatalog.json`，中文数字、坐标和百分比采用短语拼接。源音频均位于 Resources，运行不依赖系统 TTS。音频不存在时日志明确报错；资源验证和 Unity 编辑器内容验证负责提前发现缺失。

当前进度存档 schemaVersion=3；设置仍为 schemaVersion=1。奖励账本是星星数量的唯一依据，恢复时去重并丢弃本版未知奖励；遇到更高版本存档先只读保护。寻宝保存每次有效移动，动物/音乐会保存已完成的轮次；未完成的当前音乐段从头继续。退出、暂停及设备切换不改变已完成奖励。

修改公共接口时同步 `GameFlowManager`、`GameBootstrap`、测试和本文。当前没有工程外调用方。

0.2.0 接口：InputService 增加 Note(int) 和 SetMusicMode(bool)；GameView 增加 NotePointer 和故事/八音琴键页面。Bootstrap 与所有测试调用已同步。GameFlowManager 接收 UpdateService，更新只由玩家主动请求，离开页面取消。

Settings 新增 voiceId，Progress 新增 storyCompleted；保留 schemaVersion=1，缺失字段使用默认值，奖励和进行中冒险保留。VoiceService 根据 voiceId 从 VoicePacks 加载完整音色，缺失单条时退回 Huihui 以保持可听导航。豆包仅在存在完整包清单时显示可用。

UpdatePolicy 限制稳定版本格式和仓库地址，UpdateService 负责超时、取消、HTTP 与 JSON 处理；游戏没有 GitHub token。发布脚本使用维护者自己的 GitHub CLI 会话。

## 0.3.0 区域接入

GameFlowManager 拆为原流程与 RegionFlow 两个 partial 文件，界面增加 RegionView。Core 的 RegionSession 处理三种区域共十一类明确任务状态；RegionDefinition/RegionLevel 存在 GameContent 中，Content.json 是内容源，编辑器 Prepare 同步 ScriptableObject。

声音故事工坊使用独立的 StoryWorkshopSession 与 StoryWorkshopDefinition；地点、动物和音效卡片存于 Content.json，由 Prepare 同步到 GameContent.asset。会话不写入 PlayerSaveData；播放协程按顺序调用已有离线语音和音效，切页时停止旧播放。

RegionProgress 为每区保存关卡、介绍状态与 RegionCheckpoint。检查点包含目标/步骤、坐标、配对、对话分支、线索位标志和完成标志；临时输入、未配对翻卡与未完成旋律不进入检查点。旧三种玩法新增各自进行中标志和区域继续入口。activeGame 只决定首页继续跳向哪里。

新奖励白名单共 22 项，上限 66 星。五区完成与纪念章由同一账本推导，endingSeen 独立持久化。友谊乐园使用独立 MusicSession 与 friendship-5 奖励，不修改 concertRound 或 concert 奖励。

SaveService 在 v1 升级前保留原始主/备用档的 .v1.original 副本，再写入 v2。UnsupportedSaveVersionException 不被 AtomicStore 当成损坏档吞掉，避免未来档被默认存档覆盖。迁移失败或高版本档禁止覆盖，并在游戏内播报。

InputService 仅在音乐模式实际变化时切换 ActionMap，避免地图重绘重置方向长按延迟。新任务示范期间阻止操作，暂停/退出清理协程与语音回调。页面列表分页保持文字大小与焦点同步。

## 0.4.0 学习模块

Core 增加 LearningSession、LearningQuestion/MathStep、Pinyin、LearningWord、LearningCheckpoint/Record。十五个 LearningLesson 与六十项 lexicon 存入 GameContent；JSON 为编辑器同步源，独立测试使用同源数据。数学题按配置验证算式与答案；拼音判定区分字母与声调；中文编辑仅使用明确的有限候选。

LearningFlow/LearningView 接入原 partial 流程与界面。InputService 的 LearningInput partial 接收独立 Learning ActionMap；不直接在页面读 Keyboard，不通过系统 IME 输入。Shared 的键盘命令在学习模式被屏蔽，手柄命令保留。Music、Learning 模式互斥，切页抑制当帧遗留确认。

每任务一个 LearningCheckpoint，保存三项难度、两套题之一、题目版本、轮次/小步、输入/正文、光标、提示与输入方式。LearningRecord 按题目和版本聚合记录；奖励仍由 completed 去重，十五个 advanced ID 将上限增至 111。旧 KingdomComplete 不包含新 ID，新 LearningComplete 单独触发纪念章和结尾。

SaveService 接受 v1/v2/v3；迁移旧档前按原版本保留不可滚动覆盖的 .v1.original 或 .v2.original，再写 v3。高于 3 的版本只读保护，设置格式仍为 1。各调用方、独立测试、Unity 测试、内容/输入/语音校验已同步。

VoiceService 对 teach_ 短语固定晓晓和 pitch=1，其他文案遵从音色/语速设置；学习长提示按当前短语更新字幕，避免整段串接字幕溢出。生成器临时音频放在 Temp/VoiceGeneration，避免 Unity 导入半成品。

## 0.4.1 自动更新

UpdateService 只访问公开 GitHub release/asset URL，不使用账号或 token。UpdateResult 包含经过大小、digest 与地址验证的 ZIP/校验资产；DownloadHandlerFile 流式下载后由后台任务校验。UpdateFlow 提供检查、确认、下载、安装四种页面，进入其他页面取消未完成请求，更新期间保持后台运行并在结束时恢复设置。

Core 的 UpdatePackage 负责版本包名、哈希、ZIP 路径/容量/必需文件和任务路径校验。Tools/Updater 的独立 .NET 进程编译进 Windows 输出，不依赖 Unity；它等待旧进程退出、保存存档快照、原子切换安装目录并等待启动确认。事务状态写入更新目录；失败恢复旧目录和旧存档，同时保留新版写过的存档。

GameBootstrap 在初始化成功后由 UpdateService 检查更新任务参数并写 healthy 标记。运行游戏只使用自己的安装目录和当前用户固定存档目录；测试文件夹与实机程序测试分别记录。SaveService 接口和 v3 存档格式不变。

构建脚本增加 updater 编译与版本标记，发布脚本强制核对远端 digest/大小，CI 增加独立回退回归。所有调用方、输入、配音与文档已同步。
