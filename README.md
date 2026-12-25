<h1 align="center">🐾 哈基米猫娘桌宠 · Gemini / Antigravity 桌面宠物</h1>
<p align="center"><b>Antigravity Hakimi Pet</b> — Windows 零依赖 Live2D 级全桌面联动桌宠</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11-5B8CFF?style=flat-square" alt="Windows" />
  <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.x-9B72CB?style=flat-square" alt="Runtime" />
  <img src="https://img.shields.io/badge/Dependencies-Zero%20External-4FD1A5?style=flat-square" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/Frames-175%20Live2D%20Frames-FF8EC3?style=flat-square" alt="175 Frames" />
</p>

<p align="center">
  零外部依赖的原生 C# WPF Windows 桌面宠物，与 <b>Google Antigravity</b> 及<b>全桌面应用/音乐/硬件负载</b>实时联动，内置 <b>35 张高清透明插画立绘 + 5 套 28 帧 Live2D 级逐帧视频动效（共 175 帧）</b> 与 <b>纯内存轻音效</b>。<br/>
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

### 1. Antigravity 深度同步 + 全桌面级实时联动
- **AGY 低开销增量同步 + 等待确认强提醒**：通过 `FileSystemWatcher` 增量监听本地日志 + 进程监控 + 可选 `ConversationService` API，实时区分 **思考中 / 敲代码 / 跑构建测试 / 生图渲染 / 查资料 / 影分身子任务 / 🔔 等待你确认或审批（敲玻璃响铃强提醒）/ 小报错皱眉 / 连续报错哈气 / 长任务完成强提醒 / 空闲打盹**。
- **60Hz 贴边探头 + 任意窗口趴窗 + 屏幕边缘磁吸**：内置左/右/顶三向专用扒边探头立绘，支持 60Hz 实时锁死窗口边框；支持一键**趴在浏览器、VS Code、终端、Blender 等任意活跃窗口顶部**；拖近屏幕左/右边缘松手即可**自动磁吸半身探头**不挡视线，并支持一键**锁定位置（防误拖、不乱跑，但保留点击互动与菜单）**。
- **听歌节拍热舞（Core Audio）**：通过 Windows Core Audio `IAudioMeterInformation` 60Hz 采集系统音频峰值，网易云 / QQ 音乐 / Spotify / B 站 / YouTube 放歌时自动切入 28 帧猫爪热舞，**帧率随实时音量动态变速**。
- **全应用感知 & 硬件负载感应**：自动感应游戏退出问战绩、刷视频摸鱼吐槽、创作软件围观加油、凌晨护肝催睡；低开销采样 CPU / 内存占用，CPU ≥ 85% 或内存 ≥ 88% 时触发冒汗扇风提醒。
- **拖拽文件/便签 & 本地报错雷达**：把图片/代码/文件拖到猫猫身上自动播报分辨率或行数并复制路径，拖入文字/网址存为随身小便签；支持手动开启纯本地剪贴板报错雷达（默认关闭，不联网不落盘）。

<p align="center">
  <img src="docs/border-peek-demo.png" alt="Border Peek Demo" width="100%" />
</p>

### 2. 5 套 28 帧 Live2D 级视频动效 + 三段式「起势→循环→收势」
- **真·逐帧高清动效（14.5~20 FPS）**：**待机呼吸摇尾 / 狂敲发光水晶键盘 / 蜷缩打盹吐睡泡 / 摸头完工举爪欢呼 / 音乐节拍猫爪热舞** 全部采用全局统一裁切框打包为 5 张 28 帧高清雪碧图，内存 `CroppedBitmap` 切片渲染，零帧间抖动。
- **三段式状态机自然衔接**：每个视频动效均保留平静起势帧，播放遵循 `起势 (Intro) → 无缝往返循环 (Loop) → 柔和收势归位 (Outro)`，结束时不再半空硬切。
- **双向 4 帧真·侧面走路 & 35 张全统一立绘**：向左/向右均为 4 帧连续侧面迈步循环（绝不镜像左玫红右金黄异瞳与右耳四角星发夹）。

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
- **实用小助手 & 暗夜紫星空菜单**：自定义深紫圆角主题右键菜单（一级高频直达 + 4 大清晰分组），内置 **今日战绩与免 Key 本地天气仪表盘卡片**、**15 / 25 / 45 分钟多档番茄钟**、可自定义 **喝水/伸懒腰提醒间隔**、随身小便签，以及 **专注防误触模式**（半透明 + 鼠标穿透，右键系统托盘图标随时关闭）。
- **轻量内置 AI 闲聊浮窗（可选，兼容 Gemini / DeepSeek / OpenAI / Ollama）**：右键一键呼出迷你聊天条，带好感度语气变化与短期记忆；API Key 仅存本地 `settings.json` 不上传，不填 Key 时默认可爱离线陪聊、零强制联网。
- **外置皮肤包热加载（`skins/`）**：在同目录创建 `skins/<皮肤名>/` 并放入任意同名 PNG 或 28 帧雪碧图，即可在右键 **外观与偏好 → 切换皮肤包** 中免编译实时换装或更换角色。
- **长按拖动 + 全屏避让 + 联动启停**：轻点 / 双击 / 长按拖动互不冲突，松手柔和落脚；全屏游戏/视频自动隐藏；支持随 Antigravity 同步启停（无开机自启）。

---

## 快捷交互速查

| 操作 | 效果 |
| :--- | :--- |
| **轻点头 / 脸 / 尾巴** | 摸头顺毛、害羞捂脸、尾巴炸毛（高好感解锁撒娇反加好感） |
| **鼠标滚轮** | 投喂小鱼饼干 / 金黄鲷鱼烧（吃撑硬塞会掉好感） |
| **双击猫娘** | 360° 华丽转圈跳 |
| **长按拖动** | 自由移动；拖近屏幕左/右边缘自动磁吸探头；松手就近柔和落脚 |
| **拖拽文件/文字到猫娘** | 速报图片分辨率或代码行数并复制路径；纯文字自动存随身小便签 |
| **点击完工/等待确认状态** | 一键激活切回 Antigravity 窗口 |

---

## 快速使用

### 方式一：直接下载运行（推荐）
1. 前往本仓库右侧 [**Releases**](https://github.com/VernalLin/antigravity-hakimi-pet/releases) 页面下载单文件 `HakimiPet.exe`。
2. 双击即可运行（Windows 10 / 11 系统自带 `.NET Framework 4.x`，无需安装任何额外运行库）。
   > 💡 **Windows SmartScreen 提示说明**：由于个人开源程序未购买商业代码签名证书，首次双击可能弹出蓝色“Windows 已保护你的电脑”拦截窗，点击 **「更多信息」→「仍要运行」** 即可（项目完全开源，亦可直接用下方命令从源码本地编译）。
3. 右键猫娘打开深紫星空分类菜单（**高频直达** / **互动与表演** / **联动与感知** / **实用小助手** / **外观与偏好**），系统托盘图标同样支持快捷操控。

### 方式二：从源码一键编译
无需安装 Visual Studio 或 .NET SDK，直接使用 Windows 自带 `csc.exe` 编译：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

编译后会自动将 `assets/*.png` 与 `hakimi.ico` 全部内嵌打包为单文件 `HakimiPet.exe`。
