<h1 align="center">Antigravity Hakimi Pet 🐾（哈基米猫娘桌宠）</h1>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11-5B8CFF?style=flat-square" alt="Windows" />
  <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.x-9B72CB?style=flat-square" alt="Runtime" />
  <img src="https://img.shields.io/badge/Dependencies-Zero%20External-4FD1A5?style=flat-square" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/Sprites-31%20Chibi%20Poses-FF8EC3?style=flat-square" alt="31 Sprites" />
</p>

<p align="center">
  零外部依赖的原生 C# WPF Windows 桌面宠物，与 <b>Google Antigravity</b> 进程及工作状态实时同步，内置 <b>31 张高清透明插画立绘</b> 与 <b>纯内存轻音效</b>。<br/>
  <a href="https://github.com/VernalLin/antigravity-hakimi-pet/releases"><b>👉 前往 Releases 下载单文件 HakimiPet.exe（双击即玩）</b></a>
</p>

<p align="center">
  <img src="docs/demo.gif" alt="Antigravity Hakimi Pet Live Demo" width="90%" />
</p>

---

## 核心特性

<p align="center">
  <img src="docs/hero-banner.png" alt="Antigravity Hakimi Pet Overview" width="100%" />
</p>

### 1. Antigravity 深度同步 + 专属边框探头 + 窗口顶栏趴窗
- **低开销增量同步**：通过 `FileSystemWatcher` 增量监听本地日志 + 进程监控 + 可选 `ConversationService` API，实时区分 **思考中 / 敲代码 / 跑构建测试 / 生图渲染 / 查资料 / 影分身子任务 / 小报错皱眉 / 连续报错哈气 / 长任务完成强提醒 / 空闲打盹**。
- **专属扒边探头立绘**：内置左/右/顶三向专用探头贴图（双爪扒住窗口边缘悄悄偷看），按当前好感度概率随机触发；鼠标靠近（低好感时）还会心虚缩头；长按拎出后乖乖留在原地不弹回。
- **窗口顶栏趴窗陪聊**：支持一键让猫娘坐/趴在 Antigravity 窗口顶部标题栏上晃腿陪伴，跟随窗口移动。
- **一键切回窗口**：任务完成（尤其是长耗时任务）时气泡提示并伴随轻快提示音，点击猫娘直接激活切回 Antigravity 窗口。

<p align="center">
  <img src="docs/border-peek-demo.png" alt="Border Peek Demo" width="100%" />
</p>

### 2. 31 张全彩立绘 + 左右双向 4 帧侧面走路 + 高频动作双帧动态化
- **核心动作活起来**：敲水晶键盘（`coding` ↔ `coding_2`）、啃小鱼干（`eating` ↔ `eating_2`）、打盹吐睡泡（`sleepy` ↔ `sleepy_2`）、举爪欢呼（`happy` ↔ `happy_2`）全部双帧动态循环。
- **双向 4 帧真·侧面走路 & 自然眨眼**：向左/向右均为 4 帧连续侧面迈步循环（绝不镜像左玫红右金黄异瞳与右耳四角星发夹），配合待机自然眨眼、全彩矢量粒子与预烘焙软阴影。

<p align="center">
  <img src="docs/expressions-showcase.png" alt="18 Showcase Poses" width="100%" />
</p>

### 3. 4 档好感度升降系统 + 解锁专属光效/挂件（Lv.1 ～ Lv.4）
- **4 档称号**：`Lv.1 戒备小猫 (0-24)` → `Lv.2 熟悉搭档 (25-59)` → `Lv.3 贴心粘人精 (60-119)` → `Lv.4 灵魂共鸣猫娘 (120-200)`。
- **可视化好感奖励**：Lv.2 解锁悬浮四角星光、Lv.3 解锁金色小鱼干挂件、Lv.4 解锁星芒光环（菜单可自由开关）。
- **涨好感**：摸头顺毛、滚轮喂小鱼饼干、双击 360° 转圈跳、共同完成任务。
- **掉好感**：吃撑还硬塞、狂戳惹她哈气、偷袭尾巴/小脚（Lv.3 以上解锁害羞撒娇反加好感）、狂甩转晕。

### 4. 轻音效、实用小助手与贴心桌面物理
- **纯内存轻音效（可静音）**：零外部音频文件，代码实时合成低音量可爱提示音（摸头、吃饼干、哈气、探头、升级、完工、提醒）。
- **实用小助手**：内置 **25 分钟番茄钟**（状态角标实时倒计时）、可自定义 **喝水/伸懒腰提醒间隔**（关闭 / 30 / 50 / 60 分钟）、以及 **专注防误触模式**（半透明 + 鼠标穿透，右键系统托盘图标随时关闭）。
- **长按拖动 + 全屏避让 + 联动启停**：轻点 / 双击 / 长按拖动互不冲突，松手柔和落脚；全屏游戏/视频自动隐藏；支持随 Antigravity 同步启停（无开机自启）。

---

## 快速使用

### 方式一：直接下载运行（推荐）
1. 前往本仓库右侧 [**Releases**](https://github.com/VernalLin/antigravity-hakimi-pet/releases) 页面下载单文件 `HakimiPet.exe`。
2. 双击即可运行（Windows 10 / 11 系统自带 `.NET Framework 4.x`，无需安装任何额外运行库）。
3. 右键猫娘或系统托盘图标可打开完整分类菜单：**和猫猫玩** / **Antigravity 联动** / **实用小助手** / **外观与偏好**。

### 方式二：从源码一键编译
无需安装 Visual Studio 或 .NET SDK，直接使用 Windows 自带 `csc.exe` 编译：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

编译后会自动将 `assets/*.png` 与 `hakimi.ico` 全部内嵌打包为单文件 `HakimiPet.exe`。
