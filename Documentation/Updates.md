# 检查、下载与自动安装更新（0.4.4）

客户端从 0.4.4 起匿名读取 Gitee 仓库 Raw 分支的 `Updates/latest.json`，并通过公开 Release 直链下载附件；不调用有共享请求频率限制的 Gitee Release API，也不需要保存令牌。Gitee 单附件按 90 MiB 分卷上传，客户端逐片校验 SHA-256 后重组完整 ZIP，再校验整包及 SHA256SUMS.txt；更新安装与回滚流程不变。发布用 Gitee API token 仅供维护者使用，不会进入客户端或安装包。正式发布并校验附件后，公开更新清单会提交到 Gitee `main`。

## 旧版迁移

0.4.2 及更早版本仍使用 GitHub 更新源；0.4.4 同时发布到 GitHub 和 Gitee，旧客户端可按原方式从 GitHub 自动更新到 0.4.4，之后改走 Gitee。0.4.3 是早期过渡构建，检查更新仍可能遇到 Gitee Release API 限流；若已安装 0.4.3，请从 Gitee 手动安装 0.4.4。若 GitHub 不可访问，也可从 Gitee Release 下载全部 `.partNNN` 分卷和 `SHA256SUMS.txt`，在分卷目录用 PowerShell 按名称顺序合并，再将生成的 ZIP SHA-256 与 `SHA256SUMS.txt` 对照：

```powershell
$zip = 'WonderSoundKingdom-0.4.4-Windows-x64.zip'
$parts = Get-ChildItem "$zip.part*" | Sort-Object Name
if ($parts.Count -eq 0 -or (Test-Path $zip)) { throw 'Missing parts or output ZIP already exists; inspect the folder first.' }
$output = [IO.File]::Create($zip)
try { foreach ($part in $parts) { $sourceStream = [IO.File]::OpenRead($part.FullName); try { $sourceStream.CopyTo($output) } finally { $sourceStream.Dispose() } } }
finally { $output.Dispose() }
Get-FileHash $zip -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

核对哈希一致后再安装；不要只下载其中一片。

## 玩家操作

1. 主菜单选择“检查游戏更新”，再选择“检查新版本”。
2. 有新版时选择“查看并确认更新”，查看版本、包大小和分页更新说明。
3. 选择“确认更新：下载并安装”。游戏自动下载完整 Windows ZIP 和 SHA256SUMS.txt，显示并播报进度。
4. 校验成功后再次保存进度，独立更新程序在旁边目录解压，准备好后游戏自动退出。
5. 更新程序保留原目录备份，将新版放回原位置并启动。新版完成初始化后回报成功，播报更新完成。

下载与解压准备期间可按 Esc 或选择“取消更新”。安装实际开始后等待新版启动。网络中断、超时、校验失败、空间不足或无写权限时不替换旧游戏；可以稍后重试或打开官方发布页。游戏目录应放在当前用户可写的本地磁盘位置。

**首次启用：** 0.4.0 及更旧版本只支持打开发布页，不能自行获得不存在的安装器。需要先下载并完整解压一次 0.4.1，运行其中的 WonderSoundKingdom.exe；从 0.4.1 更新到以后版本才可全程自动完成。

公开发布页：`https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom/releases`。Raw 清单和 Release 附件下载均公开读取，不需要仓库登录。Gitee 社区版仓库附件总量有限，发布工具会根据可查询的 Release 附件估算剩余额度；仓库其他类型附件也可能占用配额，Gitee 服务端最终校验为准。若上传因超配额失败，先清理旧附件，再运行发布脚本即可续传已验证的部分。

## 备份与恢复

安装仅操作游戏安装目录，不把解压文件写入 AppData 存档。更新工作目录为游戏目录旁的 `.wsk-update-<唯一ID>`；上一版目录为 `<游戏目录>.previous-<唯一ID>`。成功后保留旧版和更新记录，便于排查；不会自动清理用户文件。

更新程序先等旧进程完全退出，再快照用户 save.json、settings.json 及其原始/滚动备份。若新版进程启动失败或 75 秒内未确认初始化，停止该次新版进程，恢复旧目录和更新前的存档；新版写过的存档另存 `.update-failed-<ID>`，避免丢掉迁移结果。程序故障恢复不承诺处理所有系统断电/硬盘故障；出现异常中断时，可关闭相关游戏后重新运行对应工作目录里的更新器，并将同目录 job.json 作为唯一参数，让事务日志恢复旧目录。

新版正常启动后的长时间运行错误不由更新器持续监控。保留上一版目录与存档快照，真实设备验收仍需继续。

更新前后原五区、进阶任务、111 星账本、伙伴、音色与绑定不变，进度格式仍为 schemaVersion=3。本版不进行新的存档格式迁移。

## 校验与边界

- 只读取固定 Gitee Raw 分支的公开更新清单，比较数字版本，并验证固定发布页与每个附件的 HTTPS 直链；拒绝预发布、其他仓库和不可信地址。
- 包名必须是 `WonderSoundKingdom-<版本>-Windows-x64.zip`，同时存在 `SHA256SUMS.txt`。分卷名称、直链、大小和 SHA-256、总包清单及 checksum 均验证；每个附件控制在 90 MiB 以内。
- 流式写入文件，不把整个 ZIP 常驻内存；检查总时限、120 秒无进度超时、超出预期大小和可用空间。
- ZIP 与 SHA256SUMS 双重匹配后检查必要运行文件；拒绝目录穿越、绝对路径、盘符/NTFS 数据流、设备文件名、链接、大小写重名、文件目录冲突和异常膨胀包。
- 同盘目录重命名保存旧版，独立进程不尝试覆盖仍运行的游戏。进程 ID、启动时间、路径、同目录互斥和第二游戏进程检查防止交叉安装。
- 新版通过 `--wsk-update-job` 回传启动结果，确认当前版本、安装路径、用户存档路径与 job 一致后才写入 healthy 标记。
- 固定 Gitee Raw HTTPS 清单、Gitee Release HTTPS 直链和 SHA-256 用于传输完整性与来源限制；这些不等同于开发者 Authenticode 代码签名。

## 维护者发布

1. 保存当前项目修改，关闭打开此项目的 Unity 编辑器，然后双击根目录的 [发布游戏.cmd](../发布游戏.cmd)。需要 PowerShell 7、Git、Python 和 Unity 6000.0.62f1；Unity 默认路径为 `D:\Unity\Editors\6000.0.62f1\Editor\Unity.exe`。新文案仍需预先生成全部离线音色。
2. 首次运行自动下载并校验 GitHub 官方便携 CLI，保存在忽略的 `TestResults/ReleaseTools`。未登录时按浏览器提示授权拥有仓库写权限的 GitHub 账号。Git 推送使用同一 CLI 凭证，无需另外配置 SSH 密钥。发布前检查 OAuth 的 `workflow` 权限，缺少时在构建前提示浏览器补充授权，避免包含 CI 修改的提交被 GitHub 拒绝；授权完成后可继续使用未发布的当前版本号。
3. 输入版本号（回车接受默认补丁版本）和逐行更新说明，空行结束；已有对应版本说明时可直接空行复用。测试失败留下未发布版本时，默认继续该版本。版本号不能降低，已有标签不能覆盖。
4. 脚本自动运行核心回归、更新器回归、Gitee 分卷清单回归、资源校验、Unity EditMode / PlayMode 和 Windows 构建，检查包内版本标记及更新器；然后将**当前项目全部未忽略改动**提交为版本提交并推送 main。请在运行前保存并检查准备发布的改动。远端 main 领先时停止，需先合并远端修改。
5. 完整游戏压缩包及 SHA-256 写入 `Releases/<版本>`。先创建 GitHub 草稿以兼容旧客户端，再推送 Gitee 源码、以 90 MiB 分卷上传 Gitee 附件并从公开直链逐个下载校验；Gitee Release 完整后，生成 `Updates/latest.json` 并推送到 Gitee 主线，最后正式发布 GitHub 版本。旧版客户端从 GitHub 过渡更新；Gitee 新版客户端读取 Raw 清单发现新版。

6. Gitee 发布需要有该仓库写权限的个人令牌（Gitee API 的 `projects` 是推荐授权范围）。维护者可将 `GITEE_TOKEN` 配置为自己的 Windows 用户环境变量，或在发布窗口出现安全输入提示时输入；令牌不会显示，也不会写入项目文件、命令行参数或发布日志。Gitee Git 如弹出凭据管理器，请使用 Gitee 用户名和该令牌完成 HTTPS 认证。玩家读取 Raw 清单和下载附件均匿名进行。

窗口在成功或失败后保留，日志位于 `TestResults/publish-<时间>.log`。失败时按日志修复；测试或构建失败可用同一版本重试。若当前版本已有上传草稿，再次双击会读取原始 ZIP 和校验文件，验证远端附件的大小与 SHA-256 后继续正式发布，不重新构建、提交或上传。草稿从分页列表查找，再按发布 ID 访问，避免按标签查询草稿返回 404。缺少原始文件或校验不一致时停止；只有标签或 ZIP 而没有草稿时仍需检查之前的操作。

命令行可运行 `pwsh -File Tools/Start-Release.ps1 -CheckOnly`，只检查现有工具、登录、版本和仓库状态，不测试、构建、提交或发布；该模式不自动下载 CLI 或发起登录。Unity 安装位置不同时用 `-UnityPath <路径>` 指定。原 `Tools/Publish-Release.ps1` 保留已手动提交并推送源码的维护者用法；双击入口通过 `-PrepareSource` 启用自动版本、说明、提交与推送。

CI 在 main/PR 上执行核心测试、更新器路径/校验/回退测试和资源检查；Unity 测试与 Windows 构建由本机执行。生成附件、更新测试目录、日志与用户存档不进入 Git。

## 历史存档升级

0.3.0 将 v1 升级为 v2 前保留 `.v1.original`；0.4.0 将 v1/v2 升级为 v3 前保留对应原始副本。旧版不能理解更高版本存档，不能直接使用旧程序覆盖新版进度。0.4.1 的安装回退会一并恢复更新前存档快照。
