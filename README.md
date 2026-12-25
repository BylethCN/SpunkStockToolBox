# SpunkStockToolBox

[English](#english) | [简体中文](#简体中文)

A **BepInEx 5** AutoPlay, multi-language control panel, modifier ban list, and bug-fix toolbox for *SpunkStock: Music Festival* (**v1.9.0**).

*SpunkStock: Music Festival* 的 **BepInEx 5** 自动打歌、多语言控制面板、选卡禁用与原版问题修复工具箱（**v1.9.0**）。

---

## English

### Download & Installation

1. Install **BepInEx 5.x (x64)** into your *SpunkStock: Music Festival* game folder.
2. Download `SpunkStockToolBox.dll` from the [Releases](https://github.com/BylethCN/SpunkStockToolBox/releases/latest) page.
3. Place `SpunkStockToolBox.dll` into `<GameFolder>/BepInEx/plugins/`.
4. Launch the game:
   - Press **`F1`** to open / close the built-in control panel (draggable, customizable hotkeys).
   - Press **`F2`** to toggle the **AutoPlay Master Switch** anytime.

### Features

#### 1. Built-In Control Panel & Automatic 6-Language Support
- Automatically follows the in-game language (`Unity.Localization`) with full translations for all 6 supported languages: **English**, **简体中文**, **Русский**, **Português (BR)**, **Français**, and **Polski** (manual language override is also available in the panel).
- Top-left live status badge during rhythm stages and Haunted Hall (click to toggle the panel).

#### 2. AutoPlay & Full Stage Automation
All rhythm-stage automations are unified under the **AutoPlay Master Switch** (`F2`) — turning it OFF pauses AutoPlay, auto card/charm selection, auto-start, and all stage loops immediately.

- **High-Precision AutoPlay**:
  - Handles normal notes, Fission clones, Gravity flips, Hold notes, and Nammi combo notes while automatically dodging Mines.
  - Supports **Force Perfect**, millisecond timing offset tuning, manual input blocking (prevents accidental misses/Doom while clicking UI), background execution (`runInBackground`), hit SFX, and stage visual effects.
- **General Pre-Song & Loop Automation**:
  - **3-Tier Modifier Card Selection**: `Off` / `Highest Mult` (`x2 > x1.5 > x1.2 > x1`) / `Random`.
  - **Starting Lucky Charm**: `Off` / `Random Unlocked` / any of the 11 official charms (`Yin and Yang`, `Ritual`, `Perception`, `Barrier`, `Sap`, `Needle`, `Glass`, `Guardian`, `Retribution`, `Stamina`, `Seer`) / `Skip (None)`.
  - **Auto 'Ready!' & Start Song**: Automatically dismisses pre-song mechanic popups and starts the song once cards are chosen.
  - **Endurance & Nammi Auto Next Round**: Automatically clicks `Climax!` → `Again!` for Endurance (stops at `Finish` after 3 rounds) and Nammi (loops until crowd satisfaction is full). Normal 1-round stages and final score screens remain manual.
- **Stage-Specific Automation**:
  - **Fufu**: Auto position branch choice (`Off` / `Random` / `Vaginal` / `Anal`, safely falls back if Anal is not unlocked yet).
  - **Samga 2**: Auto clicks `Climax`, plays configurable full pull-out → thrust-in cycles before clicking `Hit` at peak depth for guaranteed `+10` on all 5 presses, and auto clicks `Continue` if stamina > 0.
  - **Eran**: Auto Corruption / Purification route locking (`Off` / `Random Lock` / `Corruption` / `Purification`), always picks the highest unlocked tier, and loops `Climax!` → `Again!` until the bar is full.
  - **Yu & Mei**: Prioritizes the stage-exclusive **Blessing** card; automatically swaps to Mei right before Yu's bar touches a negative modifier when at 0 Blessings, rescues Yu if Yu's bar decays low, swaps back once Blessings are collected, and loops Mei's bar automatically.
  - **Samga 3**: Unified Sub (`1★`) / Dom (`≥2★`) route filtering across all 3 rounds (`Off` / `Manual 1st` / `Random Lock` / `Dom Only` / `Sub Only`).

#### 3. Modifier Card Ban System
- Dedicated **Ban Mods** tab covering all **23** selectable modifiers, grouped by rarity (**Red 4★**, **Gold 3★**, **Silver 2★**, **White 1★**) with per-group `Ban All` / `Clear` and `Clear All Bans`.
- Intercepts `ModRoll.RollMod` directly so banned modifiers **never appear** across all 3 card tiers, tier rerolls, multi-round replays, or Gauntlet gold modifier rolls (works even when AutoPlay is OFF).

#### 4. Overworld, Minigame & Vanilla Bug Fixes
- **Haunted Hall God Mode**: Prevents Igor from chasing, killing you, or draining salt, and grants immunity to tentacle and slime traps while keeping all pickups and exit keys working normally.
- **Overworld Sprint & Gold Reputation**: Configurable sprint key, keyboard speed multiplier, mouse pathing speed, and optional `GoldRep` lock.
- **Vanilla Bug Fixes**:
  - Fixes the vanilla `TempoUp!` string typo that caused duplicate Mini icons on the left modifier bar and missing red modifier icons.
  - Fixes the shop localization race condition where already-purchased items and drinks reverted to displaying *"Not Enough"* until clicked again.

### Building from Source

Requires **.NET SDK** (targeting `netstandard2.0`) and a local installation of the game with BepInEx 5 installed:

```powershell
dotnet build SpunkStockToolBox.csproj -c Release -p:GameDir="C:\Path\To\SpunkStock Music Festival"
```

After building, `SpunkStockToolBox.dll` is automatically copied to `$(GameDir)\BepInEx\plugins\`.

---

## 简体中文

### 下载与安装

1. 为游戏安装 **BepInEx 5.x (x64)**。
2. 前往 [Releases](https://github.com/BylethCN/SpunkStockToolBox/releases/latest) 页面下载 `SpunkStockToolBox.dll`。
3. 将 `SpunkStockToolBox.dll` 放入 `<游戏目录>/BepInEx/plugins/` 文件夹内。
4. 启动游戏后：
   - 按 **`F1`** 打开/关闭内置控制面板（支持拖拽与热键自定义）。
   - 按 **`F2`** 随时一键开关 **「自动打歌总开关」**。

### 主要功能

#### 1. 内置控制面板与 6 国语言自动同步
- 自动跟随游戏内语言（`Unity.Localization`），完整支持 **简体中文 / English / Русский / Português (BR) / Français / Polski** 全部 6 种语言，也可在面板中手动固定语言。
- 打歌或鬼屋场景时左上角显示实时状态徽标（点击可开关控制面板）。

#### 2. 自动打歌与全流程自动化
所有打歌、选卡与续轮功能均整合在 **「自动打歌总开关」**（`F2`）下，关闭总开关后全部自动流程立即暂停。

- **高精度自动打歌**：
  - 支持普通音符、分身（Fission）、重力翻转（Gravity）、长按（Hold）与娜美连击音符，自动躲避地雷。
  - 支持 **强制完美判定**、判定偏移毫秒微调、屏蔽手动误触、后台挂机运行、按键音效与舞台特效。
- **通用开局与续轮**：
  - **自动选择 3 层道具卡**：`关闭` / `按最高倍率`（×2 > ×1.5 > ×1.2 > ×1）/ `随机选择`。
  - **自动选择开局幸运符**：`关闭` / `随机已解锁` / 全部 11 种官方幸运符（阴阳、仪式、感知、障碍、消音、针、玻璃、守护者、报应、耐力、先知）/ `不选（跳过）`。
  - **自动点击「准备好！」与开歌**：自动确认开局机制说明弹窗，选完道具卡后自动触发开歌。
  - **耐力模式与娜美自动续轮**：耐力模式自动点 `高潮！` → `再次！` 打满 3 轮并停在 `完成`；娜美场景自动续轮直到群众满意度拉满；普通单轮与最终结算保留手动。
- **特定角色关卡自动化**：
  - **福福（Fufu）**：姿势分支自动选择（`关闭` / `随机` / `阴道` / `肛门`，肛门未解锁时自动安全回退阴道）。
  - **萨姆加 2（Samga 2）**：自动点击「高潮」、保留可调次数的完整抽插动画后拿满 5 次 `+10` 深击、耐力未归零自动点击「继续」。
  - **伊兰（Eran）**：腐败 / 净化路线自动锁定（`关闭` / `随机锁定` / `固定腐败` / `固定净化`），自动选择已解锁最高档位并自动续轮直到进度条拉满。
  - **余与阿美（Yu & Mei）**：选卡优先选择专用「祝福」道具；无祝福且余进度条快碰到负面道具时自动切换至阿美，余进度告急时自动切回防失败，拿到祝福后自动切回推进，并自动续轮阿美高潮/再次。
  - **萨姆加 3（Samga 3）**：服从（1★）/ 支配（≥2★）统一路线选卡（`关闭` / `手选首张` / `随机锁定` / `固定支配` / `固定服从`）。

#### 3. 选卡道具禁用系统（Ban）
- 独立 **「道具禁用」** 标签页，覆盖全部 **23** 个可选道具（按红 / 金 / 银 / 白稀有度分组，支持单选、按组全禁/全清与一键清空）。
- 直接在底层抽卡逻辑拦截，被禁用道具不会在 3 层翻牌、重新滚动、多轮续局及车轮战关间金卡中出现（手动选卡时同样生效）。

#### 4. 探索、小游戏与原版问题修复
- **鬼屋走廊（Haunted Hall）主角无敌开关**：免疫伊戈追击与抓捕、免疫触手与史莱姆陷阱，钥匙与道具拾取正常。
- **营地移动加速 & 黄金声誉锁定**：可自定义加速键、移动倍率、鼠标寻路速度及黄金声誉数值。
- **原版问题修复**：
  - 修复加速道具（`TempoUp!`）名称多出感叹号导致左侧道具图标重复错乱及红卡缺失图标的原版 Bug。
  - 修复商店已购买商品与饮料被本地化组件异步覆盖回「不足够」的原版 Bug。

### 从源码编译

需要 **.NET SDK**（支持 `netstandard2.0`）以及已安装 BepInEx 5 的游戏目录：

```powershell
dotnet build SpunkStockToolBox.csproj -c Release -p:GameDir="你的游戏安装目录"
```

编译成功后会自动将 `SpunkStockToolBox.dll` 部署到 `$(GameDir)\BepInEx\plugins\`。
