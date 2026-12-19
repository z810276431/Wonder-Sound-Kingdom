# 验证记录

更新日期：2026-12-19（Asia/Shanghai）；首轮离线检查于 2026-12-03 完成。工作目录：`E:/personal_file/study/Wonder-Sound-Kingdom`。

## 声音故事工坊首版验证（2026-12-19）

首页新增自由创作玩法：选择地点、动物朋友与特别声音，组成 27 种故事。新生成 9 段短语，每段有 3 套自然语音 MP3 和 1 份 Huihui WAV；所有声音在游戏运行时离线加载，不改存档、冒险进度或星星。第一次 Windows 构建因同一工程已有 Unity 实例而退出；确认锁释放后重试成功。

| 检查 | 实际结果 |
| --- | --- |
| `Tools/Test-Core.ps1` | 49 组通过，0 失败；包括 27 种卡片组合状态与选择重置 |
| `python Tools/validate_assets.py` | 27,287 项内容/资源约束通过；1,197 段离线文案，1,233 个音频资源 |
| `Tools/Unity.ps1 -Mode Test` | EditMode 46 项通过；PlayMode 25 项通过，含键盘/手柄操作、完整播放、退出、存档与星星隔离 |
| `Tools/Unity.ps1 -Mode Build -OutputDirectory Builds/Windows-story-workshop` | Windows 构建成功；游戏、版本标记与 WonderSoundUpdater 均存在；版本 0.4.5 |

构建不是正式发布；尚未进行真实儿童试玩、实体键盘/手柄、实际扬声器与耳机、发音听审及不同屏幕尺寸验收。

## 草稿查询修复及 0.4.2 正式发布（2026-12-13）

真实上传后按标签查询草稿返回 404；分页发布列表实际存在 ID 480488733 的 v0.4.2 草稿及两个完整附件。新增 `Tools/Complete-Release.ps1`，按发布列表查找唯一 tag，再用 ID 读取、校验和转正式；双击入口支持继续当前版本的已有草稿。隔离测试将草稿标签接口设为必失败，验证改用列表及 ID 后可发布；缺权、失败重试及 digest 拦截回归通过。真实附件大小和 SHA-256 与本地原包一致，随后正式发布并核对 latest 为 v0.4.2、draft=false、prerelease=false；未重新上传或覆盖附件。

## 发布推送权限修复（2026-12-13）

真实 0.4.2 发布尝试完成核心 48 组、更新器 11 组、Unity EditMode 44 项、PlayMode 23 项和 Windows 构建，但推送 main 被 GitHub 拒绝：OAuth 凭证缺少 `workflow` scope，提交包含 CI 工作流变更。未创建 0.4.2 发布标签。新增共享的权限检查，双击入口在构建前提示补充浏览器授权，非交互入口在缺权时提前停止；Git 失败信息同时写入日志和异常详情。实际 API 头检查复现当前账号缺权；隔离回归覆盖缺权时不运行测试、不修改版本，原发布和失败重试回归通过。真实授权仍需用户在 GitHub 浏览器页面完成。

## 双击发布脚本验证（2026-12-13）

新增根目录 `发布游戏.cmd` 和 `Tools/Start-Release.ps1`，复用 `Tools/Publish-Release.ps1` 完成工具准备、版本/说明输入、测试构建、源码提交推送、草稿上传校验和正式发布；窗口保留结果，日志写入忽略的 `TestResults`。修正根目录发布产物的忽略范围，避免忽略 `Documentation/Releases` 中应提交的版本说明。

`Tools/Test-Release.ps1` 使用独立临时 Git 工作区、本地 bare 远端及模拟 GitHub CLI，验证只检查不修改、版本与说明提交、测试构建顺序、main 推送、标签对应提交、打包及附件校验、草稿转正式、拒绝重复版本、测试失败阻止提交/发布、同版本重试和 digest 不符阻止发布。PowerShell 语法解析和 diff 空白检查通过。CI 接入此隔离回归。

本次未上传真实 GitHub 版本；首次官方 CLI 下载、浏览器登录及真实上传需在实际发布时执行，隔离测试不代表这些网络步骤已完成。

## 森林投递员拼音输入修复（2026-12-13）

原拼写题只判定当前单个音节，空格输入被忽略，导致完整词语拼音无法通过。现保留逐音节提交，并支持整词连写及空格分隔；主动输入的错误声调仍拒绝，错误输入保留供修改。输入面板显示当前音节与提交方式。

| 检查 | 实际结果 |
| --- | --- |
| `Tools/Test-Core.ps1` | 48 组通过，0 失败；新增全部拼写题的整词连写/空格、无调/数字声调、大小写与草稿恢复，以及错拼、错调、逐音节续答回归 |
| `Tools/Unity.ps1 -Mode Test` | EditMode 44 通过；PlayMode 23 通过；实际键盘事件完成森林投递员，覆盖空格输入、暂停恢复、逐音节与整词提交、三题记录和奖励 |
| `Tools/Unity.ps1 -Mode Build -OutputDirectory Builds/Windows-pinyin-fix` | Windows 构建成功，入口 `Builds/Windows-pinyin-fix/WonderSoundKingdom.exe`；本地修复构建，尚未发布 |

本次未进行实体键盘人工试玩或独立程序运行验收。构建日志与 Unity 测试报告位于 `TestResults`。

## 0.4.1 公开仓库自动更新验证（2026-12-05）

用户确认仓库已公开后，匿名 API 实际返回 public/private=false。运行时代码去掉登录方案，不保存 token、不附带 GitHub CLI。新增更新确认、流式下载、双重 SHA-256、ZIP 校验、独立安装/回退和新版启动确认；现有存档仍为 v3。

| 检查 | 实际结果与证据 |
| --- | --- |
| `Tools/Test-Core.ps1` | 47 检查组通过，原五区与智慧探险回归保持 |
| `Tools/Test-Updater.ps1` | 11 组通过；合法资产、损坏/重复校验、ZIP 路径与设备名、大小写冲突、不完整包、版本与取消、成功替换、启动失败回退及存档副本、异常中断恢复、目标边界与参数引用 |
| Unity EditMode | 43 通过，0 失败；新增资产 ID/URL/size/digest、双附件、重复/null 资产、版本/来源校验 |
| Unity PlayMode | 22 通过，0 失败；新增确认页、编辑器禁止安装、HTTP 流式传输、长度不符、取消、离开更新页和后台设置恢复；保留全部 19 项原回归 |
| `python Tools/validate_assets.py` | 27070 条约束通过，1188 段文案/音色，三套自然音色 3564 MP3，备用 WAV 1188，36 音效 |
| 独立更新程序交接 | 实际 WonderSoundUpdater.exe 配合夹具旧/新 EXE，验证等待旧进程退出、目录替换、启动新进程、healthy 确认与完成日志；真实用户全部存档哈希未变；`updater-handoff-result.json` |
| Windows 构建 | 成功，`Builds/Windows-0.4.1` 包含真实游戏、WonderSoundKingdom.version、UpdateTools/WonderSoundUpdater.exe |
| 真实新版启动确认 | 实际 Windows 0.4.1 无图形启动，给定模拟交接任务后生成正确 healthy 标记；用户存档哈希不变，日志无运行异常；`player-0.4.1-smoke-result.json` |
| 界面与工具 | 查看 1280×800 确认页截图（使用测试版号 v0.4.2，非实际发布）；作者文件空白、Python/PowerShell 解析、文档链接通过，无嵌入 token/私钥或 bundled 登录工具 |

独立更新进程测试中的旧/新 EXE 是夹具，真实游戏启动确认单独验证；这两项不冒充对未来尚未发布版本的一次真实用户网络升级。HTTP 流式下载使用本地 HTTP 测试服务，公开 GitHub 元数据使用真实匿名网络访问。发布包上传后另核对远端附件大小与 digest。

启动验证后仅结束对应无图形测试进程，不计作正常退出验收。更新器回退测试覆盖进程启动失败和目录交换中断；真实受限目录、第三方杀毒软件、机器断电、不同磁盘/键盘/音频设备、儿童试玩与教学发音人工审校仍待验收。

自动安装能力从本版开始。0.4.0 及之前需要先手动完整解压一次 0.4.1，后续才可从游戏中确认自动更新。运行时请求只指向公开仓库及其发布附件。

---

## 0.4.0 智慧探险篇验证（2026-12-05）

十五个进阶任务、270 个固定题目变体、六十项中文词库已接入实际游戏。Core、输入、流程、界面、内容源与 ScriptableObject、全部音色、奖励/练习记录、存档和继续入口已同步；无工程外调用方。

| 检查 | 实际结果与证据 |
| --- | --- |
| `Tools/Test-Core.ps1` | 47 个检查组通过；含十五任务×三档×两套题的 90 次完整会话、270 个题目变体通关/恢复，以及拼音声调、候选编辑、提示记录与 111 星去重；`TestResults/core-tests.txt` |
| `python Tools/validate_assets.py` | 26592 条内容/资源约束通过；每音色 1165 段文案，三套自然语音 3495 个 MP3，备用语音 1165 个 WAV，36 段音效；含题目、候选、输入、语音引用与 metadata |
| Unity EditMode | 41 通过，0 失败；含全部题目变体、真实 v2→v3 迁移/原档备份、中文草稿候选恢复、未来版本只读与内容源一致性 |
| Unity PlayMode | 19 通过，0 失败；实际页面完成全部十五个进阶任务、旧区域回归、字母/数字模式隔离、自定义字母快捷键、中文候选提交与删除、暂停草稿、手柄答题、提示记录、111 星与独立结局 |
| 教学声音与字幕回归 | PlayMode 验证 teach_ 播放固定晓晓、pitch=1，其他旁白恢复所选音色/速度；学习字幕随当前短语更新，不堆叠整段提示 |
| Windows 构建 | 成功，`Builds/Windows-0.4.0/WonderSoundKingdom.exe`；`TestResults/build-windows.log` |
| 独立程序启动 | 实际启动并初始化，原用户 v2 存档先留验证副本，新版创建 `.v2.original` 后迁移 v3；旧奖励、位置、伙伴、故事/结局、原五区检查点和设置比对一致；日志与结果为 `player-0.4.0-smoke.log` / `player-0.4.0-smoke-result.json` |
| 界面 | 渲染并查看 1280×800 数学输入、汉字候选、高对比声调页面，最后一轮确认分段字幕可见；截图位于 `TestResults/RegionScreenshots/learning-*.png` |
| 工具与源码 | Python/PowerShell 解析、作者代码空白检查、本地文档链接通过；未发现嵌入的 GitHub token 或私钥；构建产物、日志、生成缓存与临时配音不进入 Git |

启动检查为无图形模式，初始化/迁移验证后只结束该次验证进程，不计作正常退出验收；截图来自 Unity 运行态渲染，不覆盖全部屏幕尺寸和 DPI。

**尚未完成：** 165 段教学示范的专业逐项人工听审、真实儿童理解/学习效果试验、物理键盘布局/指法、真实手柄与音频设备舒适度/热插拔、系统屏幕阅读器互操作。教学音频为合成素材，`LearningPronunciationReview.json` 如实保留待听审状态。自动化通过不代表发音教学或学习效果认证。

本版包含有限词库中文编辑，不是系统通用输入法、自由作文或发音识别。每题成功以语音和进度反馈表现，数学没有新增可拖动物品模拟；复习由玩家选择第二套题，未加入自动错题调度算法。与初始规划的这些实现细节已在 AdvancedLearningDesign.md 说明。

完整包、SHA-256 与上传后校验回执位于本地 `Releases/0.4.0`。下面记录保留历史版本的测试结果。

---

## 0.3.0 五区版本验证（2026-12-04）

神秘海洋、记忆城堡、友谊乐园共十五关已接入实际运行流程。核心状态、数据配置、界面、全部配音、输入、收藏、存档与继续入口均已同步；无工程外调用方。

| 检查 | 实际结果与证据 |
| --- | --- |
| `Tools/Test-Core.ps1` | 44 通过，0 失败；含全部十五关完成/恢复、暂停输入、错误重试、66 星去重与独立进度；`TestResults/core-tests.txt` |
| `python Tools/validate_assets.py` | 12057 条约束通过；544 段文案、1632 段自然语音、544 段备用 WAV、36 段音效，输入、内容、语音引用、GUID 完整 |
| Unity EditMode | 34 通过，0 失败；新增真实 JSON 迁移/原档备份、损坏主档恢复、未来档只读、三区进度隔离、配置源一致性 |
| Unity PlayMode | 12 通过，0 失败；逐关操作完成十五关、海洋入口/长按/暂停、翻卡恢复、独立继续、领奖中断、乐园八音与结局，同时保留原六项回归 |
| Windows 构建 | 成功，`Builds/Windows-0.3.0/WonderSoundKingdom.exe`；日志 `TestResults/build-windows.log` |
| 独立程序启动与迁移 | 实际启动并初始化；用户原 v1 存档与设置预先留副本，新版生成 `.v1.original` 并迁移到 v2，星星、伙伴、位置、原玩法进度、故事和设置比对一致；日志 `player-0.3.0-smoke.log` 与结果 JSON |
| 界面检查 | 已渲染七张 1280×800 截图，人工查看海洋地图、城堡任务、乐园菜单与高对比翻页；修正海洋位置/进度截断；原图在 `TestResults/RegionScreenshots` |
| 源码与工具 | 自行编写文件无行末空白；Python 与 PowerShell 解析通过；没有发现 GitHub token 或私钥模式；本地文档链接有效 |

独立程序启动检查使用无图形模式，确认初始化与迁移后仅终止了该次验证进程；不把它算作正常退出或实机视觉验收。界面截图来自 Unity 运行态 Canvas 渲染，不能代表全部分辨率和 DPI。

真实儿童试玩、物理手柄/热插拔、实际声卡切换、耳机/扬声器舒适度与屏幕阅读器互操作仍待验收。游戏使用合成音效与自然 AI 配音，未完成真人角色录音；豆包官方音色没有调用或验证。

本次在用户要求下合并原设计的三批区域到 0.3.0。原设计文档保留具体差异说明：一段区域介绍、先听规则后开始的教学、每区一份进行中记录与六项分页。更新包、标签和上传校验结果在本地 `Releases/0.3.0` 留存。

---

## 0.2.0 功能更新验证（2026-12-04）

- 首次启动王国背景故事，四段推进、重听、跳过，完成状态持久化，主菜单可再次播放。
- 奇妙森林与音乐村庄区域入口；音乐村庄使用 1—8 和小键盘 1—8 对应完整八音阶，方向键不演奏。
- 晓晓、晓伊、云希三套自然语音，各 385 段，共 1155 段 MP3；保留 385 段慧慧 WAV。自然音色实际来源是 Microsoft，不冒充抖音/豆包。
- 手动检查 GitHub 正式版本，可信仓库地址校验、版本比较、超时与取消；私有仓库提示浏览器登录。

| 检查 | 实际结果 |
| --- | --- |
| 独立核心回归 | 27 通过，0 失败 |
| 资源与输入配置检查 | 8515 条约束通过，含三套语音完整性及 16 个数字键绑定 |
| Unity EditMode | 28 通过，0 失败；包括八音、旧存档兼容、音色完整性、更新版本/来源校验 |
| Unity PlayMode | 6 通过，0 失败；故事保存、键盘暂停、手柄通关、主键盘/小键盘八音、手柄音符不触发菜单、自然语音播放与持久化 |
| Windows 0.2.0 构建 | 成功，完整输出在 Builds/Windows-0.2.0 |
| 脚本语法 | Python 工具和全部 PowerShell 脚本通过解析检查 |
| 源码发布前检查 | 没有发现嵌入的 GitHub token 或私钥；Library/Builds/日志/个人设置/生成缓存未暂存 |

首次验证被过期的 Unity 登录阻塞，重新登录并激活后完成实际测试。手柄扳机测试使用真实的 analog trigger 字段，不把扳机错误写入按钮 bitmask；断言保持原要求。

当前 0.2.0 没有执行完整真人设备和视觉验收；既有旧版仍在运行，未替用户关闭其游戏进程。豆包官方生成工具已依据接口文档实现，但没有账户凭证，未调用该服务、未验证其端到端结果。当时等待 GitHub CLI 登录，随后授权完成并已发布 v0.2.0；源码与发布附件均已同步。

源码差异的空白检查：自行编写的 C#/Python/PowerShell 与本次说明通过；首次纳入的 Unity 原生 YAML/.meta 和 TMP 原包保留其生成格式，包含原生行尾空白，不将这些重新格式化为无关改动。

---

## Unity 安装与实际验证（2026-12-04）

- Unity Hub 4.0.2 已安装，其实际程序位置是 `D:/WindowsApps/UnityTechnologies.UnityHub_4.0.2.65535_x64__2vrhnee42bhxm/`。Windows 显示的 C 盘应用路径是指向该目录的系统连接。
- Unity 6000.0.62f1（f99f05b3e950）位于 `D:/Unity/Editors/6000.0.62f1/Editor/Unity.exe`。已在 Hub 注册并设为默认，项目也已登记；下载缓存保留在 `D:/Unity/Downloads/`。
- 官方编辑器安装包 MD5 与发布元数据一致，Windows 发布者签名有效。`unity editors verify 6000.0.62f1` 返回通过。Windows x64 Mono 构建支持随编辑器安装并已经实际构建验证。
- 编辑器启动成功，识别到 Unity Personal 许可证。无需额外安装 .NET SDK 即可运行本工程的 Unity 构建流程。

| 实际检查 | 结果 | 证据 |
| --- | --- | --- |
| `Tools/Unity.ps1 -Mode Prepare` | 通过，退出码 0 | `TestResults/prepare.log`；全部工程程序集实际编译，语音、字体、Mixer 和 TMP Essential Resources 导入完成 |
| Unity EditMode 测试 | **21 通过，0 失败** | `TestResults/EditMode.xml`；核心规则、全部地图、真实语音资源及 JSON 存档 |
| Unity PlayMode 测试 | **2 通过，0 失败** | `TestResults/PlayMode.xml`；虚拟键盘启动/暂停/恢复、虚拟手柄第一关完整通关及奖励持久化 |
| `Tools/Unity.ps1 -Mode Build` | 通过，退出码 0 | `TestResults/build-windows.log`；生成 `Builds/Windows/WonderSoundKingdom.exe` 及其运行数据 |
| Windows 独立程序启动 | 通过启动检查并正常退出，日志无运行异常 | `TestResults/player-smoke.log`；后台启动，只证明程序初始化，不等于视觉或真实设备验收 |

首次实际导入发现并修复了不存在的 `com.unity.modules.textrendering` 包声明，测试框架声明同步为该编辑器内置的 1.6.0，并保留生成的依赖锁文件。运行时代码中遮蔽旧 `Component.audio` 成员的字段已改名，调用点同步。

首次 PlayMode 检查中虚拟手柄测试通过、键盘测试失败。原因是后台测试没有获得 Game View 键盘焦点；测试环境现使用与 Input System 官方测试辅助类相同的输入路由，并在销毁时恢复原设置。补齐测试场景 AudioListener 后重新执行，两项均通过；没有修改游戏期望或跳过测试。

## 首轮离线检查（2026-12-03）

| 检查 | 结果 | 范围 |
| --- | --- | --- |
| `Tools/Test-Core.ps1` | **23 通过，0 失败** | Windows .NET Framework C# 编译器、警告视为错误；18 项核心回归及 5 张实际配置地图的全可走格可达性和完整通关 |
| `python Tools/validate_assets.py` | **3362 条约束通过** | 344 段中文语音、20 段原型音效、WAV 格式/非空/无数字削波、所有数字和音量播报、默认绑定与自定义槽、ScriptableObject 与测试数据一致、资源 GUID 引用与字体许可证 |
| `Tools/Test-References.ps1 -ReferenceRoot E:/personal_file/study/.wonder-sound-validation` | **通过，零编译警告** | 全部 13 个 Core / Runtime C# 文件针对 Unity 6 API 参考程序集补充编译，未定义 UNITY_EDITOR，不包含 Editor 脚本和 Unity 测试 |
| PowerShell 解析检查 | **4 个脚本通过** | Generate-Voice / Test-Core / Test-References / Unity 启动辅助脚本的语法 |
| 官方源码接口核对 | 已核对并修正 | Unity Input System 1.17 重绑定 API、uGUI 6000.0 的实际程序集名与 TMP API、Unity 6000.0 AudioImporter 接口、TMP Essential Resources 包内位置 |

核心测试原始输出保存在 `TestResults/core-tests.txt`。此目录为本地生成产物，已加入忽略列表。

参考程序集编译使用 NuGet `Digitalroot.References.Unity 6000.0.75` 的参考 DLL 和 `NETStandard.Library.Ref 2.1.0`，只用来额外发现语法/类型/API 接口问题。这些是公开成员处理后的第三方参考程序集，不是本工程固定的 Unity 6000.0.62f1 编辑器，也不验证原始成员可见性；没有把它们放进游戏或作为项目依赖。因而这项检查**不能替代 Unity 编译、导入或运行**。所使用的公共 API 另行对照 Unity 官方源码核查。

## 仍待验收

- 实际键盘/手柄完整体验、热插拔、真实声卡设备切换、左右声像及单声道可懂度未实测。PlayMode 使用虚拟设备，不能替代真实设备测试。
- 窗口缩放、高 DPI、高对比度视觉效果以及字幕/菜单布局未进行完整视觉验收。后台窗口截图未能捕获有效图像，因此不将其作为视觉通过证据。
- 儿童试玩、真人角色录音、正式动物录音、听觉舒适度和屏幕阅读器互操作尚未完成。

## 接口与范围

当前目录最初为空，因此没有历史调用方。新增 Bootstrap、流程管理、共享服务、三种玩法与测试的调用已经同步。Core 与 Runtime 采用单向依赖；地图、输入、音频与文案都随工程提供。

工程为首期森林原型：三个小游戏、五关寻宝、无障碍设置、奖励和存档。文档中后续四个区域、完整故事与装饰系统未实现。本次没有把原方案里的 AI 协作建议当作调用其他代理或创建聊天的授权。

编辑器导入、自动化测试与 Windows 构建已完成。后续按 `Documentation/Acceptance.md` 继续实际设备、视觉及儿童试玩验收，才能确认达到方案的最终验收目标。
