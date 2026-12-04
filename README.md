# 奇妙声音王国 · Wonder Sound Kingdom

面向 6～9 岁全盲及低视力儿童的 Windows 声音小游戏原型。依据 `Documentation/技术实施方案.md` 现有奇妙森林（寻宝、动物辨声）与音乐村庄（八音旋律挑战），首次启动介绍王国故事。没有倒计时、广告或玩家账号；仅在主动检查更新时访问 GitHub，游戏和配音可离线使用。

**当前版本为 0.2.0。** 新增首次启动故事、数字八音琴键、三种自然配音和手动检查更新。验证记录见 `Documentation/Verification.md`，发布流程见 `Documentation/Updates.md`。

## 更新与发布

主菜单的“检查游戏更新”查询 GitHub Releases 最新正式版，并提供官方下载入口。私有仓库需在浏览器登录有权限的 GitHub 账号。游戏不保存 GitHub 凭证，也不静默替换运行文件。

后续维护：更新 VERSION 和版本说明，提交推送后运行 Tools/Publish-Release.ps1，实际测试、构建、校验成功后才发布。详见 Documentation/Updates.md 与 Documentation/Voices.md。
