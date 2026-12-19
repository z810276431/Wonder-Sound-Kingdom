# 配音音色

| 游戏显示 | 实际来源 | 音色 ID |
| --- | --- | --- |
| 晓晓 · 温柔女声 | Microsoft Edge 神经语音 | zh-CN-XiaoxiaoNeural |
| 晓伊 · 活泼女声 | Microsoft Edge 神经语音 | zh-CN-XiaoyiNeural |
| 云希 · 解说男声 | Microsoft Edge 神经语音 | zh-CN-YunxiNeural |
| 慧慧 · 清晰女声 | Windows 本机语音 | huihui |

前三种是自然 AI 配音，用于短视频风格讲述；不是抖音独家音色、豆包 App 原声或真人克隆。每种覆盖完整文案。默认晓晓，设置中选择后立即试听并持久化。运行时只播放内置音频，不连接语音服务、不发送儿童数据。

开发者通过 Tools/generate_neural_voices.py 生成，依赖固定为 edge-tts 7.4.2。运行生成工具时仅发送仓库内的游戏文案；语音结果纳入 Assets/_Project/Resources/VoicePacks。哈希缓存忽略，不上传。已生成的游戏不依赖工具或网络继续可用。

生成命令：python -m pip install -r Tools/voice-requirements.txt，然后 python Tools/generate_neural_voices.py。云服务的可用性和输出使用条件由提供者决定，发行维护者需确认所用服务的条件。

## 豆包官方音色

没有完整授权音色包时，设置显示“豆包官方音色 · 待安装”，不会冒充可用。

Tools/generate_doubao_voice.py 使用火山引擎官方 HTTP Chunked API。维护者需要开通服务，选账户可用的 speaker/resource，并通过安全方式把 VOLCENGINE_API_KEY 提供给当前终端环境，不能写入脚本、游戏或仓库。

执行 python Tools/generate_doubao_voice.py --speaker <账户可用音色ID> --resource seed-tts-2.0。生成全部音频和完成标记后，重新导入、验证和构建，游戏才会提供豆包选项。

该脚本可能产生服务费用，仅在维护者明确运行且有凭证时请求。本次未提供豆包凭证，未调用其合成服务，未验证豆包端到端输出。

来源：Microsoft Speech 音色列表、rany2/edge-tts 项目、火山引擎文档 https://www.volcengine.com/docs/6561/1598757。

## 智慧探险教学素材

教学示范以中文音节、汉字或词语为合成文本，不把拉丁拼音直接当 TTS 文本。teach_ 资源固定晓晓/原速，不随旁白选择和语速变化；题干、键名、候选释义仍使用玩家所选音色。原始文本、提供者和人工听审状态见 LearningPronunciationReview.json。所有条目目前仍标为 pending-human-listening-review，尚未获得专业发音审校或教学效果验收。

新增文案后先更新目录，再运行自然配音生成和 Generate-Voice.ps1。-MissingOnly 仅适用于新增且已存在音频文本未改动的短语；修改已有文本需重新生成对应备用音频。临时自然语音写入 Temp/VoiceGeneration，避免把 .part 导入资源。

0.4.1 新增 23 段更新确认、下载/校验/安装进度、失败与成功提示；声音故事工坊另增加 9 段菜单、教学、故事与操作语音。当前每种音色共 1197 段，三套自然语音 3591 个 MP3、Huihui 1197 个 WAV。历史版本的数量说明保留。
