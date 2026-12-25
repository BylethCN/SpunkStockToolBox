# SpunkStockToolBox

**English** | [简体中文](README_zh.md)

A **BepInEx 5** AutoPlay, multi-language control panel, modifier ban list, and bug-fix toolbox for *SpunkStock: Music Festival* (**v1.9.0**).

---

## Download & Installation

1. Install **BepInEx 5.x (x64)** into your *SpunkStock: Music Festival* game folder.
2. Download `SpunkStockToolBox.dll` from the [Releases](https://github.com/BylethCN/SpunkStockToolBox/releases/latest) page.
3. Place `SpunkStockToolBox.dll` into `<GameFolder>/BepInEx/plugins/`.
4. Launch the game:
   - Press **`F1`** to open / close the built-in control panel (draggable, customizable hotkeys).
   - Press **`F2`** to toggle the **AutoPlay Master Switch** anytime.

---

## Features

### 1. Built-In Control Panel & Automatic 6-Language Support
- Automatically follows the in-game language (`Unity.Localization`) with full translations for all 6 supported languages: **English**, **简体中文**, **Русский**, **Português (BR)**, **Français**, and **Polski** (manual language override is also available in the panel).
- Top-left live status badge during rhythm stages and Haunted Hall (click to toggle the panel).

### 2. AutoPlay & Full Stage Automation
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

### 3. Modifier Card Ban System
- Dedicated **Ban Mods** tab covering all **23** selectable modifiers, grouped by rarity (**Red 4★**, **Gold 3★**, **Silver 2★**, **White 1★**) with per-group `Ban All` / `Clear` and `Clear All Bans`.
- Intercepts `ModRoll.RollMod` directly so banned modifiers **never appear** across all 3 card tiers, tier rerolls, multi-round replays, or Gauntlet gold modifier rolls (works even when AutoPlay is OFF).

### 4. Overworld, Minigame & Vanilla Bug Fixes
- **Haunted Hall God Mode**: Prevents Igor from chasing, killing you, or draining salt, and grants immunity to tentacle and slime traps while keeping all pickups and exit keys working normally.
- **Overworld Sprint & Gold Reputation**: Configurable sprint key, keyboard speed multiplier, mouse pathing speed, and optional `GoldRep` lock.
- **Vanilla Bug Fixes**:
  - Fixes the vanilla `TempoUp!` string typo that caused duplicate Mini icons on the left modifier bar and missing red modifier icons.
  - Fixes the shop localization race condition where already-purchased items and drinks reverted to displaying *"Not Enough"* until clicked again.

---

## Building from Source

Requires **.NET SDK** (targeting `netstandard2.0`) and a local installation of the game with BepInEx 5 installed:

```powershell
dotnet build SpunkStockToolBox.csproj -c Release -p:GameDir="C:\Path\To\SpunkStock Music Festival"
```

After building, `SpunkStockToolBox.dll` is automatically copied to `$(GameDir)\BepInEx\plugins\`.
