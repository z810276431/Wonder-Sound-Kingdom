# 输入规则

所有设备由 `InputService` 统一读取，小游戏和界面不访问 Keyboard/Gamepad。共享 WonderSound.inputactions 包含 Shared 行为和 Music 八音琴键两个 ActionMap。普通页面关闭 Music，演奏页面开启；Shared 手柄面部按钮在演奏时被阻止重复触发菜单命令，键盘帮助与暂停始终保留。

- 上下左右/十字键/左摇杆 → 离散 Navigate，最大轴优先，禁止对角移动；摇杆死区 0.6。
- Enter / South → Confirm；Space → Interact；两者在寻宝均查询位置。
- Escape / East → Cancel；Start → Pause；游戏中均暂停。
- R / West → Repeat；H / North → Help；L / LeftShoulder → Listen。
- 长按首延时 0.48 秒、重复间隔 0.32 秒；音乐会关闭方向重复。

设置提供所有行为的自定义槽位，既可添加键盘键也可添加手柄按钮。槽位 GUID 固定，绑定覆盖 JSON 写入设置文件并在启动时加载。默认导航保留不覆盖；保留导航键和其他行为已占用的按键拒绝绑定并播报。Escape / East 可取消录入；完成后有一帧输入防护，避免刚录入的按钮立即激活页面。恢复默认清除覆盖。

鼠标/触控是补充，所有按钮同时有键盘/手柄路径。EventSystem 的默认移动/确认/取消动作已关闭，由统一服务处理，防止一次输入执行两次。

真实手柄型号、热插拔与系统设备切换未在当前开发环境测试。PlayMode 的虚拟键盘/手柄集成测试已在 Unity 6000.0.62f1 中执行并通过；测试专用输入设置在结束时恢复，不改变玩家设置。

音乐村庄：数字键和数字小键盘 1—8 演奏；手柄 South/East/West/North/LeftShoulder/RightShoulder/LeftTrigger/RightTrigger 对应 1—8。方向键不弹琴。Start 暂停，LeftStickPress 重听，RightStickPress 帮助，Select 重复语音。返回普通菜单后默认按键恢复。

数字 1—8 保留给演奏，不能被重绑定到共享命令。集成测试覆盖八个数字、八个小键盘键、八个手柄输入、方向不演奏、离开音乐地图不产生音符及手柄输入不触发双重行为。

## 新区域（0.3.0）

海洋地图沿用四方向移动、Enter/空格查位置、L 聆听实际路线。其他新任务上下选择、Enter/South 确认，左右不提交；密码通过列表输入，Esc 始终暂停。卡片错配等玩家确认盖回，伙伴回合等确认，不设限时。

H 提供重听、下一步提示、伙伴引导和返回。区域演奏仍用 Music ActionMap，方向不演奏，结束后恢复共享按键。音乐模式没有变化时不重置方向长按状态。菜单每页六项，焦点跨页自动翻页；鼠标也有上一页/下一页。
