# 更新与发布

仓库：git@github.com:z810276431/Wonder-Sound-Kingdom.git。

## 玩家更新

主菜单 → 检查游戏更新 → 检查新版本。仅在主动点击后请求 GitHub latest release API，最多等待 15 秒；离开页面会取消请求。按数字比较版本，排除草稿、预发布版本、畸形标签和其他仓库链接。结果通过语音说明。

有新版时打开官方更新页，下载 Windows ZIP，解压到新文件夹启动。先确认新版正常，再决定是否删除旧文件夹。存档位于当前用户的 AppData/LocalLow/WonderSound/奇妙声音王国，更换安装文件夹不会清除星星、伙伴、故事状态或设置。

此版本提供检查与引导下载，不自动覆盖正在运行的程序。私有仓库不能匿名查询 API，游戏会提示打开页面并在浏览器登录有权限的 GitHub 账号。仓库可见性维持原状；游戏内不保存访问令牌。

## 维护者发布

1. 使用已激活的 Unity 6000.0.62f1。
2. 更新 VERSION，例如 0.2.1，并编写 Documentation/Releases/0.2.1.md。
3. 文案变化时重新生成语音。检查并提交改动，推送 main。
4. GitHub CLI 完成个人账号登录。SSH 可以推代码，创建 Releases 和上传附件另需 GitHub API 授权。
5. 运行 Tools/Publish-Release.ps1；可通过 -GitHubCli 指定 gh.exe 的绝对路径。

发布脚本要求工作区干净，当前提交已在 origin/main，版本标签不存在。先运行 Unity EditMode 和 PlayMode，再构建到 Builds/Windows-<版本>，压缩完整运行目录，计算 SHA-256。创建并推送标签、上传草稿附件成功后才发布。任一步失败就停止，不跳过检查，不覆盖已有标签或包。

生成附件位于 Releases/<版本>/。游戏 ZIP 必须包含 EXE、Data、UnityPlayer.dll 和其他运行库，不能只分发 EXE。

.github/workflows/validate.yml 在 main 推送和 PR 上运行核心回归与资源检查。此 CI 不冒充 Unity 构建；完整 Unity 检查由本机发布脚本完成。

源码、资源、元数据、配置和文档进入 Git；Library、Builds、TestResults、Releases、凭证、个人设置、语音生成缓存不进入 Git。

## 0.2.0 升级到 0.3.0

首次读入旧存档会在原存档旁保留 save.json.v1.original（必要时还会保存备用档原始副本），再转换到 schemaVersion=2。星星、伙伴、设置、故事状态与原玩法进度保留。新版识别到将来的更高版本存档时禁止覆盖并提示。

0.2.0 不支持 v2 存档。升级后继续使用新版；如需回退，先另存新版进度，再用原始副本，不能直接让旧程序覆盖新存档。

## 0.3.0 升级到 0.4.0

新版先保留 save.json.v2.original（备用档存在时也保留），再把进度转为 schemaVersion=3。旧五区、66 星账本、伙伴、故事/旧结局、音色与绑定保持。新增十五个任务的草稿独立保存；升级后继续使用新版，不要用 0.3.0 写回新版存档。若原始备份已经存在且内容不同，使用新的唯一后缀，不覆盖旧副本。
