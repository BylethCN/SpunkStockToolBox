using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace SpunkStockToolBox;

public enum PluginLanguage
{
    Auto,
    ZhHans,
    En,
    Ru,
    PtBr,
    Fr,
    Pl
}

internal enum ResolvedLang
{
    ZhHans,
    En,
    Ru,
    PtBr,
    Fr,
    Pl
}

internal static class ToolBoxLoc
{
    private static ResolvedLang _gameLang = DetectSystemFallback();
    private static bool _subscribed;
    private static float _nextPollTime;

    internal static ResolvedLang Current
    {
        get
        {
            PluginLanguage pref = ToolBoxPlugin.UiLanguage != null
                ? ToolBoxPlugin.UiLanguage.Value
                : PluginLanguage.Auto;

            switch (pref)
            {
                case PluginLanguage.ZhHans: return ResolvedLang.ZhHans;
                case PluginLanguage.En: return ResolvedLang.En;
                case PluginLanguage.Ru: return ResolvedLang.Ru;
                case PluginLanguage.PtBr: return ResolvedLang.PtBr;
                case PluginLanguage.Fr: return ResolvedLang.Fr;
                case PluginLanguage.Pl: return ResolvedLang.Pl;
                default:
                    PollGameLocaleIfNeeded();
                    return _gameLang;
            }
        }
    }

    internal static void Initialize()
    {
        TrySubscribe();
        RefreshFromGameLocale();
    }

    internal static void Dispose()
    {
        if (_subscribed)
        {
            try
            {
                LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
            }
            catch
            {
                // Ignore shutdown exceptions if Unity Localization is already torn down.
            }

            _subscribed = false;
        }
    }

    private static void TrySubscribe()
    {
        if (_subscribed)
        {
            return;
        }

        try
        {
            LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
            _subscribed = true;
        }
        catch
        {
            // LocalizationSettings may not be ready yet; polling will retry.
        }
    }

    private static void OnSelectedLocaleChanged(Locale locale)
    {
        if (locale != null)
        {
            _gameLang = ParseLocaleCode(locale.Identifier.Code);
        }
    }

    private static void PollGameLocaleIfNeeded()
    {
        if (Time.unscaledTime < _nextPollTime)
        {
            return;
        }

        _nextPollTime = Time.unscaledTime + 0.5f;
        if (!_subscribed)
        {
            TrySubscribe();
        }

        RefreshFromGameLocale();
    }

    internal static void RefreshFromGameLocale()
    {
        try
        {
            if (LocalizationSettings.HasSettings)
            {
                Locale locale = LocalizationSettings.SelectedLocale;
                if (locale != null && !string.IsNullOrEmpty(locale.Identifier.Code))
                {
                    _gameLang = ParseLocaleCode(locale.Identifier.Code);
                }
            }
        }
        catch
        {
            // Keep last known language on early startup frames.
        }
    }

    private static ResolvedLang ParseLocaleCode(string code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return ResolvedLang.En;
        }

        string lower = code.Trim().ToLowerInvariant();
        if (lower.StartsWith("zh")) return ResolvedLang.ZhHans;
        if (lower.StartsWith("ru")) return ResolvedLang.Ru;
        if (lower.StartsWith("pt")) return ResolvedLang.PtBr;
        if (lower.StartsWith("fr")) return ResolvedLang.Fr;
        if (lower.StartsWith("pl")) return ResolvedLang.Pl;
        return ResolvedLang.En;
    }

    private static ResolvedLang DetectSystemFallback()
    {
        switch (Application.systemLanguage)
        {
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return ResolvedLang.ZhHans;
            case SystemLanguage.Russian:
                return ResolvedLang.Ru;
            case SystemLanguage.Portuguese:
                return ResolvedLang.PtBr;
            case SystemLanguage.French:
                return ResolvedLang.Fr;
            case SystemLanguage.Polish:
                return ResolvedLang.Pl;
            default:
                return ResolvedLang.En;
        }
    }

    internal static string Get(string key)
    {
        ResolvedLang lang = Current;
        if (Tables.TryGetValue(lang, out Dictionary<string, string> dict) &&
            dict.TryGetValue(key, out string val))
        {
            return val;
        }

        if (Tables.TryGetValue(ResolvedLang.En, out Dictionary<string, string> fallback) &&
            fallback.TryGetValue(key, out string enVal))
        {
            return enVal;
        }

        return key;
    }

    internal static string Format(string key, params object[] args)
    {
        string template = Get(key);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }

    internal static string FormatLuckyCharm(LuckyCharmOption option)
    {
        return Get("charm_" + option);
    }

    internal static string FormatModifierName(string modName)
    {
        if (string.IsNullOrEmpty(modName))
        {
            return string.Empty;
        }

        string modKey = "mod_" + modName;
        ResolvedLang lang = Current;
        if (Tables.TryGetValue(lang, out Dictionary<string, string> dict))
        {
            if (dict.TryGetValue(modKey, out string mv)) return mv;
            if (dict.TryGetValue("charm_" + modName, out string cv)) return cv;
        }

        if (Tables.TryGetValue(ResolvedLang.En, out Dictionary<string, string> fb))
        {
            if (fb.TryGetValue(modKey, out string mv)) return mv;
            if (fb.TryGetValue("charm_" + modName, out string cv)) return cv;
        }

        return modName;
    }

    internal static string FormatPluginLanguage(PluginLanguage lang)
    {
        return lang switch
        {
            PluginLanguage.Auto => Get("lang_auto"),
            PluginLanguage.ZhHans => "简体中文",
            PluginLanguage.En => "English",
            PluginLanguage.Ru => "Русский",
            PluginLanguage.PtBr => "Português (BR)",
            PluginLanguage.Fr => "Français",
            PluginLanguage.Pl => "Polski",
            _ => lang.ToString()
        };
    }

    internal static string FormatResolvedLanguage(ResolvedLang lang)
    {
        return lang switch
        {
            ResolvedLang.ZhHans => "简体中文",
            ResolvedLang.En => "English",
            ResolvedLang.Ru => "Русский",
            ResolvedLang.PtBr => "Português (BR)",
            ResolvedLang.Fr => "Français",
            ResolvedLang.Pl => "Polski",
            _ => "English"
        };
    }

    internal static string FormatKeyCode(KeyCode key)
    {
        return key switch
        {
            KeyCode.None => Get("key_none"),
            KeyCode.LeftShift => Get("key_lshift"),
            KeyCode.RightShift => Get("key_rshift"),
            KeyCode.LeftControl => Get("key_lctrl"),
            KeyCode.RightControl => Get("key_rctrl"),
            KeyCode.LeftAlt => Get("key_lalt"),
            KeyCode.RightAlt => Get("key_ralt"),
            KeyCode.Space => Get("key_space"),
            KeyCode.Return => Get("key_return"),
            KeyCode.Backspace => Get("key_backspace"),
            KeyCode.Tab => "Tab",
            _ => key.ToString()
        };
    }

    private static readonly Dictionary<ResolvedLang, Dictionary<string, string>> Tables =
        new Dictionary<ResolvedLang, Dictionary<string, string>>
        {
            [ResolvedLang.ZhHans] = new Dictionary<string, string>
            {
                ["window_title"] = "音乐节工具箱  v{0}",
                ["tab_auto"] = "自动打歌",
                ["tab_ban"] = "道具禁用",
                ["tab_misc"] = "加速/小游戏",
                ["tab_fixes"] = "修复与设置",

                ["btn_save"] = "保存配置",
                ["btn_reset_all"] = "恢复默认",
                ["btn_reset"] = "重置",
                ["btn_clear"] = "清除",
                ["btn_on"] = "已开启",
                ["btn_off"] = "已关闭",
                ["btn_disable"] = "关闭",

                ["status_saved"] = "配置已保存到磁盘",
                ["status_reset"] = "已恢复默认参数",
                ["status_key_updated"] = "快捷键已更新",
                ["key_listening"] = "请按键（ESC取消）",
                ["key_none"] = "未设置",
                ["key_lshift"] = "左 Shift",
                ["key_rshift"] = "右 Shift",
                ["key_lctrl"] = "左 Ctrl",
                ["key_rctrl"] = "右 Ctrl",
                ["key_lalt"] = "左 Alt",
                ["key_ralt"] = "右 Alt",
                ["key_space"] = "空格",
                ["key_return"] = "回车",
                ["key_backspace"] = "退格",

                ["toast_auto_on"] = "自动打歌：已开启",
                ["toast_auto_off"] = "自动打歌：已关闭",
                ["toast_s3_manual"] = "萨姆加3: 请手选第1张道具决定服从/支配路线",
                ["toast_s3_locked_dom"] = "萨姆加3已锁定: 支配路线",
                ["toast_s3_locked_sub"] = "萨姆加3已锁定: 服从路线",

                ["hud_panel"] = " | 面板[{0}]",
                ["hud_auto_on"] = "自动打歌{0}: 开{1}",
                ["hud_auto_off"] = "自动打歌{0}: 关{1}",
                ["hud_haunted_on"] = "鬼屋无敌: 开{0}",
                ["hud_haunted_off"] = "鬼屋无敌: 关{0}",

                ["auto_master_title"] = "自动打歌总开关",
                ["auto_master_desc"] = "总开关：同时控制自动打歌、自动选卡/幸运符、自动开歌及各关卡自动续轮；关闭后全部暂停",
                ["flow_paused_hint"] = "※ 当前「自动打歌总开关」已关闭，下方自动选道具与自动下一步均已暂停",
                ["tele_none"] = "当前不在打歌场景",
                ["tele_grav_flip"] = "翻转 ↑",
                ["tele_grav_norm"] = "正向 ↓",
                ["tele_paused"] = "已暂停",
                ["tele_won"] = "已通关",
                ["tele_playing"] = "进行中",
                ["tele_ready"] = "准备中",
                ["tele_line1"] = "状态: {0}  |  节拍: {1}  |  倍速: ×{2}",
                ["tele_line2"] = "流速: {0}  |  重力: {1}  |  活跃长按: {2}",
                ["tele_line3"] = "统计: 完美 {0}  /  良好 {1}  /  失误 {2}  |  倍率 ×{3}",

                ["sec_flow"] = "通用开局与续轮",
                ["sec_stages"] = "特定角色关卡自动化",
                ["auto_card_title"] = "自动选择道具卡",
                ["auto_card_desc"] = "选卡阶段自动完成 3 层道具卡片选择",
                ["card_mode_label"] = "选卡方案",
                ["card_mode_mult"] = "按最高倍率",
                ["card_mode_rand"] = "随机选择",
                ["card_mode_off_desc"] = "已关闭：3 层道具卡片改为手动选择",
                ["card_mode_mult_desc"] = "优先选择倍率最高（×2 > ×1.5 > ×1.2 > ×1）的道具，同倍率随机挑一个",
                ["card_mode_rand_desc"] = "在当前层所有可选道具中完全随机选择一个",

                ["charm_toggle_title"] = "自动选择开局幸运符",
                ["charm_toggle_desc"] = "已购买「幸运符」时，开局自动选择多选一道具并进入选卡",
                ["charm_pref_label"] = "幸运符",
                ["charm_off_desc"] = "已关闭：开局幸运符界面改为手动选择",
                ["charm_pref_desc"] = "已购买「幸运符」时自动选择此项（未解锁则自动回退随机）",
                ["charm_Random"] = "随机已解锁",
                ["charm_YinAndYang"] = "阴阳",
                ["charm_Ritual"] = "仪式",
                ["charm_Perception"] = "感知",
                ["charm_Barrier"] = "障碍",
                ["charm_Sap"] = "消音",
                ["charm_Needle"] = "针",
                ["charm_Glass"] = "玻璃",
                ["charm_Guardian"] = "守护者",
                ["charm_Retribution"] = "报应",
                ["charm_Stamina"] = "耐力",
                ["charm_Seer"] = "先知",
                ["charm_None"] = "不选（跳过）",

                ["pos_title"] = "福福自动选择姿势",
                ["pos_desc"] = "选完 3 层道具后若出现姿势分支（如福福的阴道/肛门），在可选项中随机选择",
                ["pos_rand"] = "随机",
                ["pos_vaginal"] = "阴道",
                ["pos_anal"] = "肛门",
                ["pos_off_desc"] = "已关闭：福福选完 3 层道具后的姿势分支改为手动选择",
                ["pos_rand_desc"] = "在福福已解锁的姿势选项（阴道/肛门）中随机选择",
                ["pos_vaginal_desc"] = "福福场景固定选择「阴道」姿势",
                ["pos_anal_desc"] = "福福场景固定选择「肛门」姿势（若肛门未解锁则自动回退阴道）",
                ["card_delay_title"] = "选卡延迟 (秒)",
                ["card_delay_desc"] = "卡片或幸运符就绪后等待多久自动点击",
                ["fmt_sec2"] = "0.00 秒",
                ["fmt_sec1"] = "0.0 秒",
                ["fmt_ms"] = "0.# 毫秒",
                ["fmt_mult"] = "0.0 倍",
                ["fmt_thrust"] = "{0} 次抽插",
                ["fmt_hold_auto"] = "自动 (原版)",
                ["fmt_hold_count"] = "{0} 次",

                ["start_title"] = "自动点击「准备好」与开歌",
                ["start_desc"] = "自动确认开局「准备好！」弹窗，并在选完道具后自动触发开歌",
                ["start_delay_title"] = "自动开歌延迟 (秒)",
                ["start_delay_desc"] = "选完道具后等待多久自动进入演奏",

                ["endur_title"] = "耐力 / 娜美多轮自动续轮 (高潮 → 再次)",
                ["endur_desc"] = "耐力模式自动打满 3 轮停在「完成」；娜美场景自动续轮直到群众满意度拉满；普通单轮与最终结算手动",
                ["endur_delay_title"] = "耐力续轮延迟 (秒)",
                ["endur_delay_desc"] = "出现「高潮！」或「再次！」按钮后等待多久自动点击",

                ["s2_title"] = "萨姆加 2 全流程自动 (高潮/深击/继续)",
                ["s2_desc"] = "回合结束自动点「高潮」→ 保留抽插动画拿满 5 次 +10 → 耐力未归零时自动点「继续」",
                ["s2_cycles_title"] = "萨姆加 2 间隔抽插次数",
                ["s2_cycles_desc"] = "第 2~5 轮「击中」出现后播放几次完整抽出→插入动画再点击",

                ["eran_title"] = "伊兰全流程自动 (路线/高潮/再次)",
                ["eran_desc"] = "自动沿同一路线选已解锁最高档位，并自动点「高潮！」→「再次！」直到进度条拉满",
                ["eran_label"] = "伊兰路线",
                ["eran_rand"] = "随机锁定",
                ["eran_corrupt"] = "固定腐败",
                ["eran_purify"] = "固定净化",
                ["eran_off_desc"] = "已关闭：伊兰路线选择与回合续轮改为手动操作",
                ["eran_corrupt_desc"] = "始终走腐败路线（+1 / +1.5 / +2），自动选择已解锁最高档位并续轮",
                ["eran_purify_desc"] = "始终走净化路线（-1 / -1.5 / -2），自动选择已解锁最高档位并续轮",
                ["eran_rand_desc"] = "首轮随机选腐败或净化，后续回合锁定同向并自动选最高档位与续轮",

                ["yumei_title"] = "余与阿美全流程自动 (优先祝福/避障切换)",
                ["yumei_desc"] = "选卡优先选专用「祝福」；余无祝福且快到负面道具时自动切到阿美，拿到祝福或余进度告急时自动切回，并自动点阿美「高潮」与「再次」",

                ["s3_title"] = "萨姆加 3 统一路线选卡 (服从/支配)",
                ["s3_desc"] = "按所选路线自动过滤 1 星(服从) / ≥2 星(支配)道具，3 轮全程统一分支",
                ["s3_label"] = "萨姆加3",
                ["s3_manual"] = "手选首张",
                ["s3_rand"] = "随机锁定",
                ["s3_dom"] = "固定支配",
                ["s3_sub"] = "固定服从",
                ["s3_off_desc"] = "已关闭：萨姆加 3 按上方通用选卡方案选卡，不强制统一路线",
                ["s3_manual_desc"] = "第 1 张卡片等你亲手选择（1星=服从 / ≥2星=支配），选定后余下 3 轮全自动统一同路线",
                ["s3_dom_desc"] = "3 轮全程优先选择 ≥2 星（银/金/红）道具，稳定进入支配路线",
                ["s3_sub_desc"] = "3 轮全程优先选择 1 星（白）道具，稳定进入服从路线",
                ["s3_rand_desc"] = "第 1 张卡片随机决定服从或支配，后续 3 轮自动锁定同一路线",

                ["sec_core"] = "核心判定与保护",
                ["bg_title"] = "后台运行",
                ["bg_desc"] = "切出游戏窗口后继续打歌挂机",
                ["block_title"] = "屏蔽手动误触",
                ["block_desc"] = "自动打歌开启时屏蔽按键与鼠标，防止点菜单或切屏误判失误",
                ["perf_title"] = "强制完美判定",
                ["perf_desc"] = "始终按完美/暴击结算，无视缩小道具与掉帧影响",
                ["sfx_title"] = "按键音效",
                ["sfx_desc"] = "自动击中音符时播放按键音效",
                ["vfx_title"] = "按键动画与特效",
                ["vfx_desc"] = "触发判定点弹跳及舞台脉冲视觉特效",
                ["hud_title"] = "左上角状态徽标",
                ["hud_desc"] = "打歌或鬼屋时在左上角显示状态徽标（点击可开关本面板）",

                ["sec_timing"] = "时机与长按参数",
                ["offset_title"] = "判定偏移 (毫秒)",
                ["offset_desc"] = "正数提前、负数延后；默认 0 自动匹配当前帧率最近帧",
                ["hold_timeout_title"] = "长按超时兜底 (秒)",
                ["hold_timeout_desc"] = "仅非暂停时计时，防止异常卡住",
                ["hold_hits_title"] = "长按收尾补判次数",
                ["hold_hits_desc"] = "0 = 自动按长条实际长度结算原版次数（推荐）；大于 0 为固定次数",

                ["sec_hotkeys"] = "快捷键设置",
                ["hk_auto"] = "自动打歌开关",
                ["hk_panel"] = "控制面板开关",

                ["sec_sprint"] = "场景移动加速",
                ["sprint_title"] = "启用移动加速",
                ["sprint_desc"] = "在营地/地图中按住加速键提高移动速度",
                ["sprint_key"] = "加速按键",
                ["sprint_mult_title"] = "移动速度倍率",
                ["sprint_mult_desc"] = "键盘移动速度的倍率",
                ["sprint_mouse_title"] = "鼠标寻路速度",
                ["sprint_mouse_desc"] = "加速时鼠标点击寻路的移动速度（原配置项：镜头灵敏度）",

                ["sec_gold"] = "黄金声誉",
                ["gold_title"] = "启用黄金声誉锁定",
                ["gold_desc"] = "开启后游戏读取到的黄金声誉固定为下方数值",
                ["gold_val_label"] = "设定数值",
                ["gold_max"] = "最大",

                ["sec_haunted"] = "鬼屋走廊小游戏",
                ["haunted_title"] = "主角无敌开关",
                ["haunted_desc"] = "开启后怪物（伊戈）不会主动追击，触碰鬼怪不死亡也不消耗盐，同时免疫触手与史莱姆陷阱；钥匙与道具拾取正常",

                ["sec_lang"] = "插件语言",
                ["lang_label"] = "界面语言",
                ["lang_auto"] = "跟随游戏语言",
                ["lang_desc"] = "当前生效：{0}（设为「跟随游戏语言」时，切换游戏语言插件会自动同步）",

                ["sec_fixes"] = "游戏原版问题修复",
                ["fix_icon_title"] = "修复左侧道具图标错乱",
                ["fix_icon_desc"] = "修复加速道具名称多出感叹号导致复用上一个道具图标（如出现两个缩小图标），以及红卡道具缺失图标的原版问题",
                ["fix_shop_title"] = "修复商店已购买显示为“不足够”",
                ["fix_shop_desc"] = "修复商店已购商品与饮料被本地化组件异步覆盖回“不足够”，必须再点一次才显示“已购买”的原版问题",

                ["sec_help"] = "使用说明",
                ["help_1"] = "• 按 {0} 打开/关闭本控制面板，拖动顶部标题栏可移动窗口。",
                ["help_2"] = "• 按 {0} 可在打歌过程中随时一键开关自动打歌。",
                ["help_3"] = "• 所有参数调整均即时生效，点击底部「保存配置」可立即写入配置文件。",

                ["sec_ban_header"] = "选卡道具禁用列表 (Ban)",
                ["ban_desc"] = "点击下方任意道具即可禁用/取消禁用（红色 = 已禁用）。被禁用的道具在选卡时不会出现，若某稀有度全部禁用将自动回退其他稀有度。",
                ["ban_count"] = "已禁用: {0} / {1}",
                ["ban_clear_all"] = "清空全部禁用",
                ["ban_group_all"] = "全禁",
                ["ban_group_clear"] = "全清",
                ["ban_group_red"] = "红卡 ★★★★ (×2)",
                ["ban_group_gold"] = "金卡 ★★★ (×1.5)",
                ["ban_group_silver"] = "银卡 ★★ (×1.2)",
                ["ban_group_white"] = "白卡 ★ (×1)",
                ["mod_Doom"] = "厄运",
                ["mod_Double"] = "双倍",
                ["mod_Fission"] = "裂变",
                ["mod_Gravity"] = "重力",
                ["mod_Ghost"] = "鬼",
                ["mod_Hold"] = "保持",
                ["mod_TempoUp"] = "节奏加快",
                ["mod_Mini"] = "迷你",
                ["mod_Mine"] = "地雷",
                ["mod_Nitros"] = "硝基",
                ["mod_Whip"] = "鞭子",
                ["mod_Blast"] = "爆破"
            },

            [ResolvedLang.En] = new Dictionary<string, string>
            {
                ["window_title"] = "SpunkStock ToolBox  v{0}",
                ["tab_auto"] = "AutoPlay",
                ["tab_ban"] = "Ban Mods",
                ["tab_misc"] = "Sprint / Mini",
                ["tab_fixes"] = "Fixes / Lang",

                ["btn_save"] = "Save Config",
                ["btn_reset_all"] = "Reset Defaults",
                ["btn_reset"] = "Reset",
                ["btn_clear"] = "Clear",
                ["btn_on"] = "ON",
                ["btn_off"] = "OFF",
                ["btn_disable"] = "Off",

                ["status_saved"] = "Configuration saved to disk",
                ["status_reset"] = "Restored default settings",
                ["status_key_updated"] = "Hotkey updated",
                ["key_listening"] = "Press key (ESC cancel)",
                ["key_none"] = "None",
                ["key_lshift"] = "Left Shift",
                ["key_rshift"] = "Right Shift",
                ["key_lctrl"] = "Left Ctrl",
                ["key_rctrl"] = "Right Ctrl",
                ["key_lalt"] = "Left Alt",
                ["key_ralt"] = "Right Alt",
                ["key_space"] = "Space",
                ["key_return"] = "Enter",
                ["key_backspace"] = "Backspace",

                ["toast_auto_on"] = "AutoPlay: ON",
                ["toast_auto_off"] = "AutoPlay: OFF",
                ["toast_s3_manual"] = "Samga 3: Pick 1st card to set Sub/Dom route",
                ["toast_s3_locked_dom"] = "Samga 3 locked: Dom route",
                ["toast_s3_locked_sub"] = "Samga 3 locked: Sub route",

                ["hud_panel"] = " | Menu[{0}]",
                ["hud_auto_on"] = "AutoPlay{0}: ON{1}",
                ["hud_auto_off"] = "AutoPlay{0}: OFF{1}",
                ["hud_haunted_on"] = "God Mode: ON{0}",
                ["hud_haunted_off"] = "God Mode: OFF{0}",

                ["auto_master_title"] = "AutoPlay Master Switch",
                ["auto_master_desc"] = "Master switch for AutoPlay, auto card/charm selection, auto start & all stage automations; turning OFF pauses all",
                ["flow_paused_hint"] = "* AutoPlay Master Switch is OFF — all auto card/next-step features below are paused",
                ["tele_none"] = "Not currently in a rhythm stage",
                ["tele_grav_flip"] = "Flipped ↑",
                ["tele_grav_norm"] = "Normal ↓",
                ["tele_paused"] = "Paused",
                ["tele_won"] = "Cleared",
                ["tele_playing"] = "Playing",
                ["tele_ready"] = "Ready",
                ["tele_line1"] = "State: {0}  |  BPM: {1}  |  Pitch: x{2}",
                ["tele_line2"] = "Speed: {0} u/s  |  Gravity: {1}  |  Holds: {2}",
                ["tele_line3"] = "Hits: Perfect {0}  /  Good {1}  /  Miss {2}  |  Mult x{3}",

                ["sec_flow"] = "General Pre-Song & Loop",
                ["sec_stages"] = "Stage-Specific Automation",
                ["auto_card_title"] = "Auto Select Modifier Cards",
                ["auto_card_desc"] = "Automatically picks all 3 tiers of modifier cards",
                ["card_mode_label"] = "Strategy",
                ["card_mode_mult"] = "Highest Mult",
                ["card_mode_rand"] = "Random",
                ["card_mode_off_desc"] = "Off: Pick all 3 modifier card tiers manually",
                ["card_mode_mult_desc"] = "Picks the highest multiplier (x2 > x1.5 > x1.2 > x1); breaks ties randomly",
                ["card_mode_rand_desc"] = "Picks a completely random card from the current tier",

                ["charm_toggle_title"] = "Auto Select Lucky Charm",
                ["charm_toggle_desc"] = "When Lucky Charm is owned, auto-picks a starting charm and opens cards",
                ["charm_pref_label"] = "Charm",
                ["charm_off_desc"] = "Off: Pick starting Lucky Charm manually",
                ["charm_pref_desc"] = "Auto-picks this charm when owned (falls back to random unlocked if locked)",
                ["charm_Random"] = "Random Unlocked",
                ["charm_YinAndYang"] = "Yin and Yang",
                ["charm_Ritual"] = "Ritual",
                ["charm_Perception"] = "Perception",
                ["charm_Barrier"] = "Barrier",
                ["charm_Sap"] = "Sap",
                ["charm_Needle"] = "Needle",
                ["charm_Glass"] = "Glass",
                ["charm_Guardian"] = "Guardian",
                ["charm_Retribution"] = "Retribution",
                ["charm_Stamina"] = "Stamina",
                ["charm_Seer"] = "Seer",
                ["charm_None"] = "Skip (None)",

                ["pos_title"] = "Fufu Auto Position Choice",
                ["pos_desc"] = "Randomly picks between unlocked position branches after 3 tiers (e.g. Fufu)",
                ["pos_rand"] = "Random",
                ["pos_vaginal"] = "Vaginal",
                ["pos_anal"] = "Anal",
                ["pos_off_desc"] = "Off: Pick Fufu's Vaginal/Anal branch manually",
                ["pos_rand_desc"] = "Randomly picks between Fufu's unlocked Vaginal/Anal choices",
                ["pos_vaginal_desc"] = "Always picks Vaginal on Fufu's stage",
                ["pos_anal_desc"] = "Always picks Anal on Fufu's stage (falls back to Vaginal if locked)",
                ["card_delay_title"] = "Card Select Delay (s)",
                ["card_delay_desc"] = "Wait time after cards or charms are ready before clicking",
                ["fmt_sec2"] = "0.00 s",
                ["fmt_sec1"] = "0.0 s",
                ["fmt_ms"] = "0.# ms",
                ["fmt_mult"] = "0.0x",
                ["fmt_thrust"] = "{0} cycles",
                ["fmt_hold_auto"] = "Auto (Vanilla)",
                ["fmt_hold_count"] = "{0} hits",

                ["start_title"] = "Auto 'Ready!' & Start Song",
                ["start_desc"] = "Dismisses intro 'Ready!' popups and starts the song automatically after cards",
                ["start_delay_title"] = "Auto Start Delay (s)",
                ["start_delay_desc"] = "Wait time after finishing cards before starting the song",

                ["endur_title"] = "Endurance / Nammi Auto Next Round",
                ["endur_desc"] = "Auto-clicks Climax & Again up to 3 rounds (stops at Finish) and loops Nammi until bar fills",
                ["endur_delay_title"] = "Next Round Delay (s)",
                ["endur_delay_desc"] = "Wait time before clicking Climax / Again buttons",

                ["s2_title"] = "Samga 2 Full Automation",
                ["s2_desc"] = "Auto Climax, full-depth +10 Hits with thrust animations, and Continue until stamina hits 0",
                ["s2_cycles_title"] = "Samga 2 Thrust Cycles",
                ["s2_cycles_desc"] = "Full pull-out -> thrust-in cycles to play before clicking Hit on rounds 2-5",

                ["eran_title"] = "Eran Full Automation",
                ["eran_desc"] = "Locks route, picks highest unlocked tier, and auto-clicks Climax -> Again until full",
                ["eran_label"] = "Eran Route",
                ["eran_rand"] = "Random Lock",
                ["eran_corrupt"] = "Corruption",
                ["eran_purify"] = "Purification",
                ["eran_off_desc"] = "Off: Handle Eran's route selection and rounds manually",
                ["eran_corrupt_desc"] = "Always picks highest unlocked Corruption tier (+1 / +1.5 / +2) & loops",
                ["eran_purify_desc"] = "Always picks highest unlocked Purification tier (-1 / -1.5 / -2) & loops",
                ["eran_rand_desc"] = "Randomly picks Corruption or Purification on round 1, then locks & loops",

                ["yumei_title"] = "Yu & Mei Full Automation",
                ["yumei_desc"] = "Prioritizes Blessing cards; swaps to Mei before negative mods when at 0 Blessings, rescues Yu, and loops Mei",

                ["s3_title"] = "Samga 3 Unified Route Cards",
                ["s3_desc"] = "Filters 1-star (Sub) vs 2-4-star (Dom) cards so all 3 rounds follow one route",
                ["s3_label"] = "Samga 3",
                ["s3_manual"] = "Manual 1st",
                ["s3_rand"] = "Random Lock",
                ["s3_dom"] = "Dom Only",
                ["s3_sub"] = "Sub Only",
                ["s3_off_desc"] = "Off: Uses normal card strategy on Samga 3 without forcing a route",
                ["s3_manual_desc"] = "Pauses on card 1 for you to pick Sub or Dom, then auto-locks all remaining cards",
                ["s3_dom_desc"] = "Always prefers 2-4 star (silver/gold/red) cards for the Dom route",
                ["s3_sub_desc"] = "Always prefers 1-star (white) cards for the Sub route",
                ["s3_rand_desc"] = "Randomly picks Sub or Dom on card 1, then locks all 3 rounds to that route",

                ["sec_core"] = "Core Judgement & Safety",
                ["bg_title"] = "Run In Background",
                ["bg_desc"] = "Keep running when the game window loses focus",
                ["block_title"] = "Block Manual Input",
                ["block_desc"] = "Ignores manual key/mouse hits while AutoPlay is on to avoid accidental misses",
                ["perf_title"] = "Force Perfect Hits",
                ["perf_desc"] = "Always scores Perfect/Critical regardless of Mini or frame drops",
                ["sfx_title"] = "Hit Sound Effects",
                ["sfx_desc"] = "Play vanilla hit sounds on AutoPlay hits",
                ["vfx_title"] = "Hit Animations & VFX",
                ["vfx_desc"] = "Trigger hit indicator bounce and stage pulse effects",
                ["hud_title"] = "Top-Left Status Badge",
                ["hud_desc"] = "Shows status badge during songs & Haunted Hall (click to toggle panel)",

                ["sec_timing"] = "Timing & Hold Notes",
                ["offset_title"] = "Timing Offset (ms)",
                ["offset_desc"] = "Positive = earlier, Negative = later; 0 auto-matches closest frame",
                ["hold_timeout_title"] = "Hold Safety Timeout (s)",
                ["hold_timeout_desc"] = "Max unpaused hold duration fallback",
                ["hold_hits_title"] = "Hold Release Bonus Hits",
                ["hold_hits_desc"] = "0 = vanilla hold-length scoring (recommended); >0 = fixed count",

                ["sec_hotkeys"] = "Hotkeys",
                ["hk_auto"] = "Toggle AutoPlay",
                ["hk_panel"] = "Toggle Control Panel",

                ["sec_sprint"] = "Overworld Sprint",
                ["sprint_title"] = "Enable Sprint",
                ["sprint_desc"] = "Hold sprint key in camp/maps to move faster",
                ["sprint_key"] = "Sprint Key",
                ["sprint_mult_title"] = "Move Speed Multiplier",
                ["sprint_mult_desc"] = "Keyboard walking speed multiplier while sprinting",
                ["sprint_mouse_title"] = "Mouse Pathing Speed",
                ["sprint_mouse_desc"] = "Click-to-move speed while sprinting",

                ["sec_gold"] = "Gold Reputation (GoldRep)",
                ["gold_title"] = "Lock Gold Reputation",
                ["gold_desc"] = "Overrides GoldRep read by the game with the value below",
                ["gold_val_label"] = "Amount",
                ["gold_max"] = "Max",

                ["sec_haunted"] = "Haunted Hall Minigame",
                ["haunted_title"] = "Player God Mode",
                ["haunted_desc"] = "Igor stops chasing and cannot kill you or drain salt; immune to tentacle & slime traps; pickups work normally",

                ["sec_lang"] = "Plugin Language",
                ["lang_label"] = "UI Language",
                ["lang_auto"] = "Follow Game Language",
                ["lang_desc"] = "Active: {0} (when set to Follow Game Language, switching game language updates this panel automatically)",

                ["sec_fixes"] = "Vanilla Game Bug Fixes",
                ["fix_icon_title"] = "Fix Modifier Icon Overlap",
                ["fix_icon_desc"] = "Fixes TempoUp! typo causing duplicate Mini icons and missing red modifier icons",
                ["fix_shop_title"] = "Fix Shop 'Not Enough' Display",
                ["fix_shop_desc"] = "Fixes purchased shop items/drinks being overwritten back to 'Not Enough' by localization",

                ["sec_help"] = "Quick Guide",
                ["help_1"] = "• Press {0} to open/close this panel; drag the title bar to move.",
                ["help_2"] = "• Press {0} anytime during a song to toggle AutoPlay.",
                ["help_3"] = "• All changes apply immediately; click 'Save Config' to write to disk.",

                ["sec_ban_header"] = "Modifier Card Ban List",
                ["ban_desc"] = "Click any modifier below to ban/unban it (Red = Banned). Banned modifiers will never appear during card selection; banning an entire rarity falls back safely.",
                ["ban_count"] = "Banned: {0} / {1}",
                ["ban_clear_all"] = "Clear All Bans",
                ["ban_group_all"] = "Ban All",
                ["ban_group_clear"] = "Clear",
                ["ban_group_red"] = "Red ★★★★ (×2)",
                ["ban_group_gold"] = "Gold ★★★ (×1.5)",
                ["ban_group_silver"] = "Silver ★★ (×1.2)",
                ["ban_group_white"] = "White ★ (×1)",
                ["mod_Doom"] = "Doom",
                ["mod_Double"] = "Double",
                ["mod_Fission"] = "Fission",
                ["mod_Gravity"] = "Gravity",
                ["mod_Ghost"] = "Ghost",
                ["mod_Hold"] = "Hold",
                ["mod_TempoUp"] = "Tempo Up",
                ["mod_Mini"] = "Mini",
                ["mod_Mine"] = "Mine",
                ["mod_Nitros"] = "Nitros",
                ["mod_Whip"] = "Whip",
                ["mod_Blast"] = "Blast"
            },

            [ResolvedLang.Ru] = new Dictionary<string, string>
            {
                ["window_title"] = "SpunkStock Инструменты  v{0}",
                ["tab_auto"] = "Автоигра",
                ["tab_ban"] = "Бан карт",
                ["tab_misc"] = "Бег / Игры",
                ["tab_fixes"] = "Фиксы / Язык",

                ["btn_save"] = "Сохранить",
                ["btn_reset_all"] = "Сброс",
                ["btn_reset"] = "Сброс",
                ["btn_clear"] = "Очист.",
                ["btn_on"] = "ВКЛ",
                ["btn_off"] = "ВЫКЛ",
                ["btn_disable"] = "Выкл",

                ["status_saved"] = "Настройки сохранены",
                ["status_reset"] = "Сброшено по умолчанию",
                ["status_key_updated"] = "Клавиша обновлена",
                ["key_listening"] = "Нажмите (ESC отмена)",
                ["key_none"] = "Нет",
                ["key_lshift"] = "Левый Shift",
                ["key_rshift"] = "Правый Shift",
                ["key_lctrl"] = "Левый Ctrl",
                ["key_rctrl"] = "Правый Ctrl",
                ["key_lalt"] = "Левый Alt",
                ["key_ralt"] = "Правый Alt",
                ["key_space"] = "Пробел",
                ["key_return"] = "Enter",
                ["key_backspace"] = "Backspace",

                ["toast_auto_on"] = "Автоигра: ВКЛ",
                ["toast_auto_off"] = "Автоигра: ВЫКЛ",
                ["toast_s3_manual"] = "Самга 3: выберите 1-ю карту для маршрута",
                ["toast_s3_locked_dom"] = "Самга 3: маршрут Доминация",
                ["toast_s3_locked_sub"] = "Самга 3: маршрут Подчинение",

                ["hud_panel"] = " | Меню[{0}]",
                ["hud_auto_on"] = "Автоигра{0}: ВКЛ{1}",
                ["hud_auto_off"] = "Автоигра{0}: ВЫКЛ{1}",
                ["hud_haunted_on"] = "Бессмертие: ВКЛ{0}",
                ["hud_haunted_off"] = "Бессмертие: ВЫКЛ{0}",

                ["auto_master_title"] = "Автоигра (общий)",
                ["auto_master_desc"] = "Общий переключатель: автоигра, автовыбор карт/талисманов и автопереход; при выкл. всё на паузе",
                ["flow_paused_hint"] = "* Автоигра выключена — автовыбор карт и авто-раунды ниже приостановлены",
                ["tele_none"] = "Не в ритм-сцене",
                ["tele_grav_flip"] = "Перевёрн. ↑",
                ["tele_grav_norm"] = "Обычная ↓",
                ["tele_paused"] = "Пауза",
                ["tele_won"] = "Пройдено",
                ["tele_playing"] = "Играет",
                ["tele_ready"] = "Готово",
                ["tele_line1"] = "Статус: {0}  |  BPM: {1}  |  Темп: ×{2}",
                ["tele_line2"] = "Скорость: {0}  |  Гравит.: {1}  |  Зажатий: {2}",
                ["tele_line3"] = "Идеал: {0} / Хорошо: {1} / Промах: {2} | ×{3}",

                ["sec_flow"] = "Общая автоматизация",
                ["sec_stages"] = "Автоматизация сцен",
                ["auto_card_title"] = "Автовыбор карт",
                ["auto_card_desc"] = "Автоматически выбирает карты на всех 3 уровнях",
                ["card_mode_label"] = "Режим",
                ["card_mode_mult"] = "Макс. множ.",
                ["card_mode_rand"] = "Случайно",
                ["card_mode_off_desc"] = "Выкл: ручной выбор всех 3 уровней карт",
                ["card_mode_mult_desc"] = "Выбирает карту с наибольшим множителем (×2 > ×1.5 > ×1.2 > ×1)",
                ["card_mode_rand_desc"] = "Случайная карта на текущем уровне",

                ["charm_toggle_title"] = "Автовыбор Очарования удачи",
                ["charm_toggle_desc"] = "Автоматически выбирает стартовый талисман, если он куплен",
                ["charm_pref_label"] = "Талисман",
                ["charm_off_desc"] = "Выкл: ручной выбор стартового талисмана",
                ["charm_pref_desc"] = "Автовыбор талисмана (если закрыт — случайный открытый)",
                ["charm_Random"] = "Случайный открытый",
                ["charm_YinAndYang"] = "Инь и Янь",
                ["charm_Ritual"] = "Ритуал",
                ["charm_Perception"] = "Восприятие",
                ["charm_Barrier"] = "Барьер",
                ["charm_Sap"] = "Смазка",
                ["charm_Needle"] = "Игла",
                ["charm_Glass"] = "Стекло",
                ["charm_Guardian"] = "Страж",
                ["charm_Retribution"] = "Возмездие",
                ["charm_Stamina"] = "Стамина",
                ["charm_Seer"] = "Провидец",
                ["charm_None"] = "Пропустить",

                ["pos_title"] = "Фуфу: автовыбор позы",
                ["pos_desc"] = "Случайно выбирает доступную позу после 3 уровней карт (напр. Фуфу)",
                ["pos_rand"] = "Случайно",
                ["pos_vaginal"] = "Вагинально",
                ["pos_anal"] = "Анально",
                ["pos_off_desc"] = "Выкл: ручной выбор позы Фуфу",
                ["pos_rand_desc"] = "Случайный выбор доступной позы Фуфу",
                ["pos_vaginal_desc"] = "Всегда выбирать вагинальную позу Фуфу",
                ["pos_anal_desc"] = "Всегда выбирать анальную позу Фуфу (если закрыта — вагинально)",
                ["card_delay_title"] = "Задержка выбора (сек)",
                ["card_delay_desc"] = "Ожидание после открытия карт перед кликом",
                ["fmt_sec2"] = "0.00 с",
                ["fmt_sec1"] = "0.0 с",
                ["fmt_ms"] = "0.# мс",
                ["fmt_mult"] = "0.0×",
                ["fmt_thrust"] = "{0} цикл.",
                ["fmt_hold_auto"] = "Авто (ориг.)",
                ["fmt_hold_count"] = "{0} раз",

                ["start_title"] = "Авто «Готово!» и старт песни",
                ["start_desc"] = "Автоматически закрывает окно «Готово!» и начинает песню",
                ["start_delay_title"] = "Задержка старта (сек)",
                ["start_delay_desc"] = "Ожидание после выбора карт",

                ["endur_title"] = "Авто-раунды (Выносливость / Намми)",
                ["endur_desc"] = "Автоматически жмёт кульминацию и «Ещё раз» (остановка на финале)",
                ["endur_delay_title"] = "Задержка раунда (сек)",
                ["endur_delay_desc"] = "Ожидание перед нажатием кнопок",

                ["s2_title"] = "Автоматизация Самги 2",
                ["s2_desc"] = "Авто-кульминация, макс. +10 в мини-игре и кнопка продолжения",
                ["s2_cycles_title"] = "Циклы анимации Самги 2",
                ["s2_cycles_desc"] = "Сколько полных циклов проиграть перед кликом на 2–5 ударах",

                ["eran_title"] = "Автоматизация Эран",
                ["eran_desc"] = "Фиксирует путь, берёт макс. открытый уровень и авто-повтор",
                ["eran_label"] = "Путь Эран",
                ["eran_rand"] = "Случайный",
                ["eran_corrupt"] = "Разврат",
                ["eran_purify"] = "Очищение",
                ["eran_off_desc"] = "Выкл: ручное управление маршрутом Эран",
                ["eran_corrupt_desc"] = "Всегда путь Разврата (+1 / +1.5 / +2)",
                ["eran_purify_desc"] = "Всегда путь Очищения (-1 / -1.5 / -2)",
                ["eran_rand_desc"] = "Случайный выбор в 1-м раунде и фиксация",

                ["yumei_title"] = "Автоматизация Ю и Мэй",
                ["yumei_desc"] = "Приоритет «Благословения»; авто-переключение к Мэй перед дебаффами",

                ["s3_title"] = "Единый маршрут Самги 3",
                ["s3_desc"] = "Фильтрует 1★ (Подчинение) / ≥2★ (Доминация) на все 3 раунда",
                ["s3_label"] = "Самга 3",
                ["s3_manual"] = "1-я вручную",
                ["s3_rand"] = "Случайный",
                ["s3_dom"] = "Доминация",
                ["s3_sub"] = "Подчинение",
                ["s3_off_desc"] = "Выкл: обычный выбор карт без фиксации маршрута",
                ["s3_manual_desc"] = "Ждёт ваш выбор 1-й карты, затем фиксирует маршрут на 3 раунда",
                ["s3_dom_desc"] = "Всегда выбирает ≥2★ карты (Доминация)",
                ["s3_sub_desc"] = "Всегда выбирает 1★ карты (Подчинение)",
                ["s3_rand_desc"] = "Случайный маршрут на 1-й карте и фиксация",

                ["sec_core"] = "Точность и защита",
                ["bg_title"] = "Работа в фоне",
                ["bg_desc"] = "Игра не ставится на паузу при сворачивании",
                ["block_title"] = "Блок ручного ввода",
                ["block_desc"] = "Игнорирует случайные нажатия при включённой автоигре",
                ["perf_title"] = "Всегда Идеально",
                ["perf_desc"] = "Гарантирует Perfect/Crit даже при лагах",
                ["sfx_title"] = "Звуки нажатий",
                ["sfx_desc"] = "Воспроизводить звуки попаданий",
                ["vfx_title"] = "Анимация и эффекты",
                ["vfx_desc"] = "Анимация цели и пульсация сцены",
                ["hud_title"] = "Значок статуса в углу",
                ["hud_desc"] = "Показывать статус в песнях и Зале ужасов",

                ["sec_timing"] = "Тайминг и зажатия",
                ["offset_title"] = "Смещение (мс)",
                ["offset_desc"] = "Плюс = раньше, минус = позже",
                ["hold_timeout_title"] = "Таймаут зажатия (сек)",
                ["hold_timeout_desc"] = "Защита от зависания длинной ноты",
                ["hold_hits_title"] = "Доп. попадания зажатия",
                ["hold_hits_desc"] = "0 = стандартный расчёт по длине (рекомендуется)",

                ["sec_hotkeys"] = "Горячие клавиши",
                ["hk_auto"] = "Вкл/выкл автоигру",
                ["hk_panel"] = "Открыть/закрыть панель",

                ["sec_sprint"] = "Ускорение бега",
                ["sprint_title"] = "Включить ускорение",
                ["sprint_desc"] = "Удерживайте клавишу на карте для ускорения",
                ["sprint_key"] = "Клавиша бега",
                ["sprint_mult_title"] = "Множитель скорости",
                ["sprint_mult_desc"] = "Множитель скорости ходьбы с клавиатуры",
                ["sprint_mouse_title"] = "Скорость клика мыши",
                ["sprint_mouse_desc"] = "Скорость перемещения по клику при ускорении",

                ["sec_gold"] = "Золотая репутация",
                ["gold_title"] = "Фиксировать репутацию",
                ["gold_desc"] = "Заменяет значение золотой репутации на указанное ниже",
                ["gold_val_label"] = "Значение",
                ["gold_max"] = "Макс",

                ["sec_haunted"] = "Мини-игра: Зал ужасов",
                ["haunted_title"] = "Бессмертие игрока",
                ["haunted_desc"] = "Монстр не преследует и не убивает, иммунитет к щупальцам и слизи",

                ["sec_lang"] = "Язык плагина",
                ["lang_label"] = "Язык",
                ["lang_auto"] = "Как в игре",
                ["lang_desc"] = "Активно: {0} (при «Как в игре» переключается вместе с игрой)",

                ["sec_fixes"] = "Исправления игры",
                ["fix_icon_title"] = "Починить иконки модификаторов",
                ["fix_icon_desc"] = "Исправляет дублирование иконки и пропавшие красные иконки",
                ["fix_shop_title"] = "Починить статус в магазине",
                ["fix_shop_desc"] = "Исправляет баг, когда купленные товары снова показывают «Недостаточно»",

                ["sec_help"] = "Справка",
                ["help_1"] = "• Нажмите {0} для открытия/закрытия панели.",
                ["help_2"] = "• Нажмите {0} для переключения автоигры.",
                ["help_3"] = "• Все изменения применяются сразу; нажмите «Сохранить» для записи.",

                ["sec_ban_header"] = "Список бана модификаторов",
                ["ban_desc"] = "Нажмите на модификатор, чтобы запретить/разрешить его (красный = запрещён). Запрещённые карты не будут выпадать при выборе.",
                ["ban_count"] = "Запрещено: {0} / {1}",
                ["ban_clear_all"] = "Снять все баны",
                ["ban_group_all"] = "Бан всех",
                ["ban_group_clear"] = "Снять",
                ["ban_group_red"] = "Красные ★★★★ (×2)",
                ["ban_group_gold"] = "Золотые ★★★ (×1.5)",
                ["ban_group_silver"] = "Серебряные ★★ (×1.2)",
                ["ban_group_white"] = "Белые ★ (×1)",
                ["mod_Doom"] = "Рок",
                ["mod_Double"] = "Двойной",
                ["mod_Fission"] = "Расщепление",
                ["mod_Gravity"] = "Гравитация",
                ["mod_Ghost"] = "Призрак",
                ["mod_Hold"] = "Удерживать",
                ["mod_TempoUp"] = "Повышение темпа",
                ["mod_Mini"] = "Мини",
                ["mod_Mine"] = "Мина",
                ["mod_Nitros"] = "Нитро",
                ["mod_Whip"] = "Хлыст",
                ["mod_Blast"] = "Взрыв"
            },

            [ResolvedLang.PtBr] = new Dictionary<string, string>
            {
                ["window_title"] = "SpunkStock Ferramentas  v{0}",
                ["tab_auto"] = "AutoPlay",
                ["tab_ban"] = "Banir",
                ["tab_misc"] = "Correr / Mini",
                ["tab_fixes"] = "Fixes / Idioma",

                ["btn_save"] = "Salvar",
                ["btn_reset_all"] = "Padrões",
                ["btn_reset"] = "Reset",
                ["btn_clear"] = "Limpar",
                ["btn_on"] = "LIGADO",
                ["btn_off"] = "DESLIG.",
                ["btn_disable"] = "Deslig.",

                ["status_saved"] = "Configuração salva",
                ["status_reset"] = "Padrões restaurados",
                ["status_key_updated"] = "Atalho atualizado",
                ["key_listening"] = "Pressione (ESC canc.)",
                ["key_none"] = "Nenhum",
                ["key_lshift"] = "Shift Esq.",
                ["key_rshift"] = "Shift Dir.",
                ["key_lctrl"] = "Ctrl Esq.",
                ["key_rctrl"] = "Ctrl Dir.",
                ["key_lalt"] = "Alt Esq.",
                ["key_ralt"] = "Alt Dir.",
                ["key_space"] = "Espaço",
                ["key_return"] = "Enter",
                ["key_backspace"] = "Backspace",

                ["toast_auto_on"] = "AutoPlay: LIGADO",
                ["toast_auto_off"] = "AutoPlay: DESLIGADO",
                ["toast_s3_manual"] = "Samga 3: Escolha a 1ª carta para definir a rota",
                ["toast_s3_locked_dom"] = "Samga 3 travada: Rota Dom",
                ["toast_s3_locked_sub"] = "Samga 3 travada: Rota Sub",

                ["hud_panel"] = " | Menu[{0}]",
                ["hud_auto_on"] = "AutoPlay{0}: ON{1}",
                ["hud_auto_off"] = "AutoPlay{0}: OFF{1}",
                ["hud_haunted_on"] = "Invencível: ON{0}",
                ["hud_haunted_off"] = "Invencível: OFF{0}",

                ["auto_master_title"] = "AutoPlay Principal",
                ["auto_master_desc"] = "Chave geral: controla AutoPlay, seleção automática de cartas e próximos passos; desligar pausa tudo",
                ["flow_paused_hint"] = "* AutoPlay está DESLIGADO — todas as automações abaixo estão pausadas",
                ["tele_none"] = "Fora de fase musical",
                ["tele_grav_flip"] = "Invertida ↑",
                ["tele_grav_norm"] = "Normal ↓",
                ["tele_paused"] = "Pausado",
                ["tele_won"] = "Concluído",
                ["tele_playing"] = "Tocando",
                ["tele_ready"] = "Pronto",
                ["tele_line1"] = "Estado: {0}  |  BPM: {1}  |  Vel.: ×{2}",
                ["tele_line2"] = "Fluxo: {0}  |  Grav.: {1}  |  Segurando: {2}",
                ["tele_line3"] = "Perfeito: {0} / Bom: {1} / Erro: {2} | ×{3}",

                ["sec_flow"] = "Automação Geral",
                ["sec_stages"] = "Automação por Personagem",
                ["auto_card_title"] = "Escolher Cartas Automaticamente",
                ["auto_card_desc"] = "Seleciona as 3 camadas de modificadores automaticamente",
                ["card_mode_label"] = "Modo",
                ["card_mode_mult"] = "Maior Mult.",
                ["card_mode_rand"] = "Aleatório",
                ["card_mode_off_desc"] = "Desligado: escolha as 3 cartas manualmente",
                ["card_mode_mult_desc"] = "Prioriza o maior multiplicador (×2 > ×1.5 > ×1.2 > ×1)",
                ["card_mode_rand_desc"] = "Escolhe uma carta aleatória na camada atual",

                ["charm_toggle_title"] = "Escolher Talismã Inicial",
                ["charm_toggle_desc"] = "Se possuir o Talismã, escolhe automaticamente no início",
                ["charm_pref_label"] = "Talismã",
                ["charm_off_desc"] = "Desligado: escolha o Talismã manualmente",
                ["charm_pref_desc"] = "Escolhe este talismã automaticamente (ou aleatório se bloqueado)",
                ["charm_Random"] = "Aleatório Desbloqueado",
                ["charm_YinAndYang"] = "Yin e Yang",
                ["charm_Ritual"] = "Ritual",
                ["charm_Perception"] = "Percepção",
                ["charm_Barrier"] = "Barreira",
                ["charm_Sap"] = "Seiva",
                ["charm_Needle"] = "Agulha",
                ["charm_Glass"] = "Vidro",
                ["charm_Guardian"] = "Guardião",
                ["charm_Retribution"] = "Retribuição",
                ["charm_Stamina"] = "Estâmina",
                ["charm_Seer"] = "Vidência",
                ["charm_None"] = "Pular (Nada)",

                ["pos_title"] = "Fufu: Escolha de Posição",
                ["pos_desc"] = "Escolhe aleatoriamente entre posições desbloqueadas (ex: Fufu)",
                ["pos_rand"] = "Aleatório",
                ["pos_vaginal"] = "Vaginal",
                ["pos_anal"] = "Anal",
                ["pos_off_desc"] = "Desligado: escolha a posição da Fufu manualmente",
                ["pos_rand_desc"] = "Escolhe aleatoriamente entre as posições desbloqueadas da Fufu",
                ["pos_vaginal_desc"] = "Sempre escolhe Vaginal na fase da Fufu",
                ["pos_anal_desc"] = "Sempre escolhe Anal na fase da Fufu (volta para Vaginal se bloqueado)",
                ["card_delay_title"] = "Atraso de Carta (s)",
                ["card_delay_desc"] = "Tempo antes de clicar após cartas prontas",
                ["fmt_sec2"] = "0.00 s",
                ["fmt_sec1"] = "0.0 s",
                ["fmt_ms"] = "0.# ms",
                ["fmt_mult"] = "0.0×",
                ["fmt_thrust"] = "{0} ciclos",
                ["fmt_hold_auto"] = "Auto (Original)",
                ["fmt_hold_count"] = "{0} acertos",

                ["start_title"] = "Auto «Pronto!» e Iniciar Música",
                ["start_desc"] = "Fecha pop-ups iniciais e inicia a música automaticamente",
                ["start_delay_title"] = "Atraso para Iniciar (s)",
                ["start_delay_desc"] = "Tempo após escolher cartas",

                ["endur_title"] = "Auto Rodadas (Resistência / Nammi)",
                ["endur_desc"] = "Clica em Clímax e Novamente (para no botão Finalizar)",
                ["endur_delay_title"] = "Atraso entre Rodadas (s)",
                ["endur_delay_desc"] = "Tempo antes de clicar em Clímax / Novamente",

                ["s2_title"] = "Automação Completa Samga 2",
                ["s2_desc"] = "Clímax automático, +10 perfeito no minigame e Continuar",
                ["s2_cycles_title"] = "Ciclos de Animação Samga 2",
                ["s2_cycles_desc"] = "Ciclos completos antes de clicar nas rodadas 2–5",

                ["eran_title"] = "Automação Completa Eran",
                ["eran_desc"] = "Mantém a mesma rota, escolhe maior nível e repete até encher",
                ["eran_label"] = "Rota Eran",
                ["eran_rand"] = "Aleat. Fixo",
                ["eran_corrupt"] = "Corrupção",
                ["eran_purify"] = "Purificação",
                ["eran_off_desc"] = "Desligado: rota da Eran manual",
                ["eran_corrupt_desc"] = "Sempre escolhe Corrupção (+1 / +1.5 / +2)",
                ["eran_purify_desc"] = "Sempre escolhe Purificação (-1 / -1.5 / -2)",
                ["eran_rand_desc"] = "Escolhe aleatoriamente na 1ª rodada e trava a direção",

                ["yumei_title"] = "Automação Completa Yu e Mei",
                ["yumei_desc"] = "Prioriza «Benção»; troca para Mei antes de debuffs sem Benção",

                ["s3_title"] = "Rota Unificada Samga 3",
                ["s3_desc"] = "Filtra cartas 1★ (Sub) ou ≥2★ (Dom) nas 3 rodadas",
                ["s3_label"] = "Samga 3",
                ["s3_manual"] = "1ª Manual",
                ["s3_rand"] = "Aleat. Fixo",
                ["s3_dom"] = "Só Dom",
                ["s3_sub"] = "Só Sub",
                ["s3_off_desc"] = "Desligado: usa a seleção normal sem travar rota",
                ["s3_manual_desc"] = "Aguarda você escolher a 1ª carta e trava as 3 rodadas na mesma rota",
                ["s3_dom_desc"] = "Sempre prefere cartas ≥2★ (Dom)",
                ["s3_sub_desc"] = "Sempre prefere cartas 1★ (Sub)",
                ["s3_rand_desc"] = "Sorteia Sub ou Dom na 1ª carta e trava a rota",

                ["sec_core"] = "Julgamento e Proteção",
                ["bg_title"] = "Rodar em Segundo Plano",
                ["bg_desc"] = "Continua rodando quando a janela perde foco",
                ["block_title"] = "Bloquear Entrada Manual",
                ["block_desc"] = "Evita erros acidentais enquanto o AutoPlay está ligado",
                ["perf_title"] = "Forçar Perfeito",
                ["perf_desc"] = "Sempre conta Perfeito/Crítico",
                ["sfx_title"] = "Efeitos Sonoros",
                ["sfx_desc"] = "Tocar som original nos acertos",
                ["vfx_title"] = "Animações e Efeitos",
                ["vfx_desc"] = "Ativa pulso e animação do indicador",
                ["hud_title"] = "Indicador no Topo Esquerdo",
                ["hud_desc"] = "Mostra status durante músicas e Corredor Assombrado",

                ["sec_timing"] = "Tempo e Notas Longas",
                ["offset_title"] = "Deslocamento (ms)",
                ["offset_desc"] = "Positivo = mais cedo, Negativo = mais tarde",
                ["hold_timeout_title"] = "Limite Nota Longa (s)",
                ["hold_timeout_desc"] = "Segurança contra travamento",
                ["hold_hits_title"] = "Acertos Extras Nota Longa",
                ["hold_hits_desc"] = "0 = cálculo original (recomendado)",

                ["sec_hotkeys"] = "Atalhos",
                ["hk_auto"] = "Alternar AutoPlay",
                ["hk_panel"] = "Abrir/Fechar Painel",

                ["sec_sprint"] = "Correr no Mapa",
                ["sprint_title"] = "Ativar Corrida",
                ["sprint_desc"] = "Segure a tecla para andar mais rápido",
                ["sprint_key"] = "Tecla Correr",
                ["sprint_mult_title"] = "Multiplicador de Velocidade",
                ["sprint_mult_desc"] = "Velocidade no teclado ao correr",
                ["sprint_mouse_title"] = "Velocidade do Mouse",
                ["sprint_mouse_desc"] = "Velocidade ao clicar para mover correndo",

                ["sec_gold"] = "Reputação Dourada",
                ["gold_title"] = "Fixar Reputação Dourada",
                ["gold_desc"] = "Substitui o valor lido pelo jogo abaixo",
                ["gold_val_label"] = "Valor",
                ["gold_max"] = "Máx",

                ["sec_haunted"] = "Minigame: Corredor Assombrado",
                ["haunted_title"] = "Modo Invencível",
                ["haunted_desc"] = "Igor não persegue nem mata; imune a tentáculos e slime",

                ["sec_lang"] = "Idioma do Plugin",
                ["lang_label"] = "Idioma",
                ["lang_auto"] = "Seguir Idioma do Jogo",
                ["lang_desc"] = "Ativo: {0} (sincroniza automaticamente ao mudar o idioma do jogo)",

                ["sec_fixes"] = "Correções do Jogo",
                ["fix_icon_title"] = "Corrigir Ícones de Modificadores",
                ["fix_icon_desc"] = "Corrige ícones duplicados e ícones vermelhos ausentes",
                ["fix_shop_title"] = "Corrigir Exibição da Loja",
                ["fix_shop_desc"] = "Corrige itens comprados exibindo «Insuficiente» novamente",

                ["sec_help"] = "Guia Rápido",
                ["help_1"] = "• Pressione {0} para abrir/fechar este painel.",
                ["help_2"] = "• Pressione {0} para ligar/desligar o AutoPlay.",
                ["help_3"] = "• Alterações aplicam na hora; clique em «Salvar» para gravar.",

                ["sec_ban_header"] = "Lista de Banimento de Cartas",
                ["ban_desc"] = "Clique em qualquer modificador para banir/desbanir (Vermelho = Banido). Cartas banidas não aparecerão na seleção.",
                ["ban_count"] = "Banidos: {0} / {1}",
                ["ban_clear_all"] = "Limpar Tudo",
                ["ban_group_all"] = "Banir",
                ["ban_group_clear"] = "Limpar",
                ["ban_group_red"] = "Vermelho ★★★★ (×2)",
                ["ban_group_gold"] = "Ouro ★★★ (×1.5)",
                ["ban_group_silver"] = "Prata ★★ (×1.2)",
                ["ban_group_white"] = "Branco ★ (×1)",
                ["mod_Doom"] = "Ruína",
                ["mod_Double"] = "Duplo",
                ["mod_Fission"] = "Divisão",
                ["mod_Gravity"] = "Gravidade",
                ["mod_Ghost"] = "Fantasma",
                ["mod_Hold"] = "Segurar",
                ["mod_TempoUp"] = "Tempo a mais",
                ["mod_Mini"] = "Mini",
                ["mod_Mine"] = "Mina",
                ["mod_Nitros"] = "Nitro",
                ["mod_Whip"] = "Chicote",
                ["mod_Blast"] = "Estouro"
            },

            [ResolvedLang.Fr] = new Dictionary<string, string>
            {
                ["window_title"] = "Boîte à outils SpunkStock  v{0}",
                ["tab_auto"] = "AutoPlay",
                ["tab_ban"] = "Bannir",
                ["tab_misc"] = "Sprint / Mini",
                ["tab_fixes"] = "Fixes / Langue",

                ["btn_save"] = "Enregistrer",
                ["btn_reset_all"] = "Défauts",
                ["btn_reset"] = "RàZ",
                ["btn_clear"] = "Effacer",
                ["btn_on"] = "ACTIF",
                ["btn_off"] = "INACTIF",
                ["btn_disable"] = "Arrêt",

                ["status_saved"] = "Configuration enregistrée",
                ["status_reset"] = "Paramètres par défaut restaurés",
                ["status_key_updated"] = "Touche mise à jour",
                ["key_listening"] = "Touche (ESC annuler)",
                ["key_none"] = "Aucune",
                ["key_lshift"] = "Maj G.",
                ["key_rshift"] = "Maj D.",
                ["key_lctrl"] = "Ctrl G.",
                ["key_rctrl"] = "Ctrl D.",
                ["key_lalt"] = "Alt G.",
                ["key_ralt"] = "Alt D.",
                ["key_space"] = "Espace",
                ["key_return"] = "Entrée",
                ["key_backspace"] = "Retour",

                ["toast_auto_on"] = "AutoPlay : ACTIVÉ",
                ["toast_auto_off"] = "AutoPlay : DÉSACTIVÉ",
                ["toast_s3_manual"] = "Samga 3 : Choisissez la 1re carte (Sub/Dom)",
                ["toast_s3_locked_dom"] = "Samga 3 verrouillé : Route Dom",
                ["toast_s3_locked_sub"] = "Samga 3 verrouillé : Route Sub",

                ["hud_panel"] = " | Menu[{0}]",
                ["hud_auto_on"] = "AutoPlay{0}: ON{1}",
                ["hud_auto_off"] = "AutoPlay{0}: OFF{1}",
                ["hud_haunted_on"] = "Invincible: ON{0}",
                ["hud_haunted_off"] = "Invincible: OFF{0}",

                ["auto_master_title"] = "AutoPlay Principal",
                ["auto_master_desc"] = "Interrupteur général : AutoPlay, sélection auto des cartes et étapes suivantes ; tout se met en pause si désactivé",
                ["flow_paused_hint"] = "* AutoPlay est DÉSACTIVÉ — toutes les automatisations ci-dessous sont en pause",
                ["tele_none"] = "Hors scène musicale",
                ["tele_grav_flip"] = "Inversée ↑",
                ["tele_grav_norm"] = "Normale ↓",
                ["tele_paused"] = "Pause",
                ["tele_won"] = "Terminé",
                ["tele_playing"] = "En cours",
                ["tele_ready"] = "Prêt",
                ["tele_line1"] = "État : {0}  |  BPM : {1}  |  Vit. : ×{2}",
                ["tele_line2"] = "Défilement : {0}  |  Grav. : {1}  |  Maintiens : {2}",
                ["tele_line3"] = "Parfait : {0} / Bien : {1} / Raté : {2} | ×{3}",

                ["sec_flow"] = "Automatisation générale",
                ["sec_stages"] = "Automatisation par scène",
                ["auto_card_title"] = "Sélection auto des cartes",
                ["auto_card_desc"] = "Choisit automatiquement les 3 niveaux de modificateurs",
                ["card_mode_label"] = "Stratégie",
                ["card_mode_mult"] = "Mult. max",
                ["card_mode_rand"] = "Aléatoire",
                ["card_mode_off_desc"] = "Arrêt : choix manuel des 3 niveaux de cartes",
                ["card_mode_mult_desc"] = "Choisit le multiplicateur le plus élevé (×2 > ×1.5 > ×1.2 > ×1)",
                ["card_mode_rand_desc"] = "Choisit une carte aléatoire dans le niveau actuel",

                ["charm_toggle_title"] = "Auto Charme Chanceux",
                ["charm_toggle_desc"] = "Choisit automatiquement un charme au début si acheté",
                ["charm_pref_label"] = "Charme",
                ["charm_off_desc"] = "Arrêt : choix manuel du Charme Chanceux",
                ["charm_pref_desc"] = "Choisit ce charme au début (aléatoire si verrouillé)",
                ["charm_Random"] = "Aléatoire débloqué",
                ["charm_YinAndYang"] = "Yin & Yang",
                ["charm_Ritual"] = "Rituel",
                ["charm_Perception"] = "Perception",
                ["charm_Barrier"] = "Barrière",
                ["charm_Sap"] = "Sève",
                ["charm_Needle"] = "Aiguille",
                ["charm_Glass"] = "Verre",
                ["charm_Guardian"] = "Gardien",
                ["charm_Retribution"] = "Rétribution",
                ["charm_Stamina"] = "Endurance",
                ["charm_Seer"] = "Vision",
                ["charm_None"] = "Ignorer (Aucun)",

                ["pos_title"] = "Fufu : choix auto de position",
                ["pos_desc"] = "Choisit aléatoirement une position débloquée après les 3 cartes (ex. Fufu)",
                ["pos_rand"] = "Aléatoire",
                ["pos_vaginal"] = "Vaginal",
                ["pos_anal"] = "Anal",
                ["pos_off_desc"] = "Arrêt : choix manuel de la position de Fufu",
                ["pos_rand_desc"] = "Choisit au hasard parmi les positions débloquées de Fufu",
                ["pos_vaginal_desc"] = "Choisit toujours Vaginal pour Fufu",
                ["pos_anal_desc"] = "Choisit toujours Anal pour Fufu (revient à Vaginal si verrouillé)",
                ["card_delay_title"] = "Délai sélection (s)",
                ["card_delay_desc"] = "Attente avant clic une fois les cartes prêtes",
                ["fmt_sec2"] = "0.00 s",
                ["fmt_sec1"] = "0.0 s",
                ["fmt_ms"] = "0.# ms",
                ["fmt_mult"] = "0.0×",
                ["fmt_thrust"] = "{0} cycles",
                ["fmt_hold_auto"] = "Auto (Orig.)",
                ["fmt_hold_count"] = "{0} coups",

                ["start_title"] = "Auto « Prêt ! » et démarrage",
                ["start_desc"] = "Ferme les fenêtres « Prêt ! » et lance la chanson automatiquement",
                ["start_delay_title"] = "Délai de démarrage (s)",
                ["start_delay_desc"] = "Attente après la sélection des cartes",

                ["endur_title"] = "Enchaînement auto (Endurance / Nammi)",
                ["endur_desc"] = "Clique Climax et Encore automatiquement (s'arrête sur Terminer)",
                ["endur_delay_title"] = "Délai entre manches (s)",
                ["endur_delay_desc"] = "Attente avant clic sur Climax / Encore",

                ["s2_title"] = "Automatisation Samga 2",
                ["s2_desc"] = "Climax auto, +10 parfait au mini-jeu et Continuer",
                ["s2_cycles_title"] = "Cycles d'animation Samga 2",
                ["s2_cycles_desc"] = "Nombre de cycles complets avant clic aux tours 2–5",

                ["eran_title"] = "Automatisation Eran",
                ["eran_desc"] = "Verrouille la route, prend le plus haut palier et boucle",
                ["eran_label"] = "Route Eran",
                ["eran_rand"] = "Aléat. fixe",
                ["eran_corrupt"] = "Corruption",
                ["eran_purify"] = "Purification",
                ["eran_off_desc"] = "Arrêt : sélection manuelle de la route d'Eran",
                ["eran_corrupt_desc"] = "Toujours Corruption (+1 / +1.5 / +2)",
                ["eran_purify_desc"] = "Toujours Purification (-1 / -1.5 / -2)",
                ["eran_rand_desc"] = "Aléatoire au tour 1 puis verrouillé",

                ["yumei_title"] = "Automatisation Yu & Mei",
                ["yumei_desc"] = "Priorise « Bénédiction » ; bascule vers Mei avant un malus sans Bénédiction",

                ["s3_title"] = "Route unifiée Samga 3",
                ["s3_desc"] = "Filtre cartes 1★ (Sub) ou ≥2★ (Dom) sur les 3 manches",
                ["s3_label"] = "Samga 3",
                ["s3_manual"] = "1re manuelle",
                ["s3_rand"] = "Aléat. fixe",
                ["s3_dom"] = "Dom seul.",
                ["s3_sub"] = "Sub seul.",
                ["s3_off_desc"] = "Arrêt : utilise la sélection normale sans forcer la route",
                ["s3_manual_desc"] = "Attend votre 1re carte puis verrouille les 3 manches sur la même route",
                ["s3_dom_desc"] = "Privilégie toujours les cartes ≥2★ (Dom)",
                ["s3_sub_desc"] = "Privilégie toujours les cartes 1★ (Sub)",
                ["s3_rand_desc"] = "Choisit au hasard sur la 1re carte puis verrouille",

                ["sec_core"] = "Jugement et sécurité",
                ["bg_title"] = "Exécution en arrière-plan",
                ["bg_desc"] = "Continue même si la fenêtre perd le focus",
                ["block_title"] = "Bloquer saisie manuelle",
                ["block_desc"] = "Évite les faux ratés lorsque AutoPlay est actif",
                ["perf_title"] = "Forcer Parfait",
                ["perf_desc"] = "Toujours Parfait/Critique même en cas de lag",
                ["sfx_title"] = "Sons de frappe",
                ["sfx_desc"] = "Jouer les sons d'origine",
                ["vfx_title"] = "Animations et effets",
                ["vfx_desc"] = "Déclenche les effets visuels de scène",
                ["hud_title"] = "Badge en haut à gauche",
                ["hud_desc"] = "Affiche l'état en jeu et dans le Hall hanté",

                ["sec_timing"] = "Synchronisation et notes longues",
                ["offset_title"] = "Décalage (ms)",
                ["offset_desc"] = "Positif = plus tôt, Négatif = plus tard",
                ["hold_timeout_title"] = "Délai max note longue (s)",
                ["hold_timeout_desc"] = "Sécurité anti-blocage",
                ["hold_hits_title"] = "Coups bonus fin de maintien",
                ["hold_hits_desc"] = "0 = calcul d'origine (recommandé)",

                ["sec_hotkeys"] = "Raccourcis",
                ["hk_auto"] = "Activer/désactiver AutoPlay",
                ["hk_panel"] = "Ouvrir/fermer le panneau",

                ["sec_sprint"] = "Sprint sur la carte",
                ["sprint_title"] = "Activer le sprint",
                ["sprint_desc"] = "Maintenez la touche pour courir plus vite",
                ["sprint_key"] = "Touche Sprint",
                ["sprint_mult_title"] = "Multiplicateur vitesse",
                ["sprint_mult_desc"] = "Vitesse clavier en sprint",
                ["sprint_mouse_title"] = "Vitesse souris",
                ["sprint_mouse_desc"] = "Vitesse de déplacement à la souris en sprint",

                ["sec_gold"] = "Réputation Or",
                ["gold_title"] = "Verrouiller Réputation Or",
                ["gold_desc"] = "Remplace la Réputation Or lue par le jeu",
                ["gold_val_label"] = "Montant",
                ["gold_max"] = "Max",

                ["sec_haunted"] = "Mini-jeu : Hall hanté",
                ["haunted_title"] = "Mode Invincible",
                ["haunted_desc"] = "Igor ne chasse plus et ne tue plus ; immunisé aux tentacules et slimes",

                ["sec_lang"] = "Langue du plugin",
                ["lang_label"] = "Langue",
                ["lang_auto"] = "Suivre la langue du jeu",
                ["lang_desc"] = "Actif : {0} (suit automatiquement la langue choisie en jeu)",

                ["sec_fixes"] = "Correctifs du jeu",
                ["fix_icon_title"] = "Corriger les icônes de modificateurs",
                ["fix_icon_desc"] = "Corrige les icônes en double et les icônes rouges manquantes",
                ["fix_shop_title"] = "Corriger l'affichage boutique",
                ["fix_shop_desc"] = "Empêche les articles achetés de réafficher « Insuffisant »",

                ["sec_help"] = "Aide rapide",
                ["help_1"] = "• Appuyez sur {0} pour ouvrir/fermer ce panneau.",
                ["help_2"] = "• Appuyez sur {0} pour activer/désactiver AutoPlay.",
                ["help_3"] = "• Les changements sont immédiats ; cliquez sur « Enregistrer » pour sauvegarder.",

                ["sec_ban_header"] = "Liste des modificateurs bannis",
                ["ban_desc"] = "Cliquez sur un modificateur pour le bannir/débannir (Rouge = Banni). Les cartes bannies n'apparaîtront plus en sélection.",
                ["ban_count"] = "Bannis : {0} / {1}",
                ["ban_clear_all"] = "Tout réinitialiser",
                ["ban_group_all"] = "Tout bannir",
                ["ban_group_clear"] = "Effacer",
                ["ban_group_red"] = "Rouge ★★★★ (×2)",
                ["ban_group_gold"] = "Or ★★★ (×1.5)",
                ["ban_group_silver"] = "Argent ★★ (×1.2)",
                ["ban_group_white"] = "Blanc ★ (×1)",
                ["mod_Doom"] = "Doom",
                ["mod_Double"] = "Doublon",
                ["mod_Fission"] = "Fission",
                ["mod_Gravity"] = "Gravité",
                ["mod_Ghost"] = "Fantôme",
                ["mod_Hold"] = "Maintien",
                ["mod_TempoUp"] = "Vitesse Sup'",
                ["mod_Mini"] = "Mini",
                ["mod_Mine"] = "Mine",
                ["mod_Nitros"] = "Nitro",
                ["mod_Whip"] = "Fouet",
                ["mod_Blast"] = "Explosion"
            },

            [ResolvedLang.Pl] = new Dictionary<string, string>
            {
                ["window_title"] = "SpunkStock Narzędzia  v{0}",
                ["tab_auto"] = "AutoPlay",
                ["tab_ban"] = "Ban kart",
                ["tab_misc"] = "Sprint / Mini",
                ["tab_fixes"] = "Poprawki / Język",

                ["btn_save"] = "Zapisz",
                ["btn_reset_all"] = "Domyślne",
                ["btn_reset"] = "Reset",
                ["btn_clear"] = "Wyczyść",
                ["btn_on"] = "WŁ.",
                ["btn_off"] = "WYŁ.",
                ["btn_disable"] = "Wył.",

                ["status_saved"] = "Konfiguracja zapisana",
                ["status_reset"] = "Przywrócono domyślne",
                ["status_key_updated"] = "Zaktualizowano klawisz",
                ["key_listening"] = "Naciśnij (ESC anuluj)",
                ["key_none"] = "Brak",
                ["key_lshift"] = "Lewy Shift",
                ["key_rshift"] = "Prawy Shift",
                ["key_lctrl"] = "Lewy Ctrl",
                ["key_rctrl"] = "Prawy Ctrl",
                ["key_lalt"] = "Lewy Alt",
                ["key_ralt"] = "Prawy Alt",
                ["key_space"] = "Spacja",
                ["key_return"] = "Enter",
                ["key_backspace"] = "Backspace",

                ["toast_auto_on"] = "AutoPlay: WŁĄCZONY",
                ["toast_auto_off"] = "AutoPlay: WYŁĄCZONY",
                ["toast_s3_manual"] = "Samga 3: Wybierz 1. kartę (Sub/Dom)",
                ["toast_s3_locked_dom"] = "Samga 3: zablokowano trasę Dom",
                ["toast_s3_locked_sub"] = "Samga 3: zablokowano trasę Sub",

                ["hud_panel"] = " | Panel[{0}]",
                ["hud_auto_on"] = "AutoPlay{0}: WŁ{1}",
                ["hud_auto_off"] = "AutoPlay{0}: WYŁ{1}",
                ["hud_haunted_on"] = "Nieśmiertelny: WŁ{0}",
                ["hud_haunted_off"] = "Nieśmiertelny: WYŁ{0}",

                ["auto_master_title"] = "Główny przełącznik AutoPlay",
                ["auto_master_desc"] = "Przełącznik główny: AutoPlay, auto wybór kart i kolejne kroki; wyłączenie wstrzymuje wszystko",
                ["flow_paused_hint"] = "* AutoPlay jest WYŁĄCZONY — wszystkie poniższe automatyzacje są wstrzymane",
                ["tele_none"] = "Poza sceną rytmiczną",
                ["tele_grav_flip"] = "Odwrócona ↑",
                ["tele_grav_norm"] = "Normalna ↓",
                ["tele_paused"] = "Pauza",
                ["tele_won"] = "Ukończono",
                ["tele_playing"] = "W trakcie",
                ["tele_ready"] = "Gotowy",
                ["tele_line1"] = "Stan: {0}  |  BPM: {1}  |  Tempo: ×{2}",
                ["tele_line2"] = "Prędkość: {0}  |  Graw.: {1}  |  Przytrzym.: {2}",
                ["tele_line3"] = "Perfekt: {0} / Dobrze: {1} / Pudło: {2} | ×{3}",

                ["sec_flow"] = "Automatyzacja ogólna",
                ["sec_stages"] = "Automatyzacja etapów",
                ["auto_card_title"] = "Auto wybór kart",
                ["auto_card_desc"] = "Automatycznie wybiera wszystkie 3 poziomy kart",
                ["card_mode_label"] = "Strategia",
                ["card_mode_mult"] = "Najw. mnożnik",
                ["card_mode_rand"] = "Losowo",
                ["card_mode_off_desc"] = "Wył.: ręczny wybór wszystkich 3 poziomów kart",
                ["card_mode_mult_desc"] = "Wybiera kartę o najwyższym mnożniku (×2 > ×1.5 > ×1.2 > ×1)",
                ["card_mode_rand_desc"] = "Wybiera losową kartę z bieżącego poziomu",

                ["charm_toggle_title"] = "Auto Talizman Szczęścia",
                ["charm_toggle_desc"] = "Automatycznie wybiera talizman startowy, jeśli kupiony",
                ["charm_pref_label"] = "Talizman",
                ["charm_off_desc"] = "Wył.: ręczny wybór Talizmanu Szczęścia",
                ["charm_pref_desc"] = "Auto wybór tego talizmanu (lub losowego, jeśli zablokowany)",
                ["charm_Random"] = "Losowy odblokowany",
                ["charm_YinAndYang"] = "Yin i Yang",
                ["charm_Ritual"] = "Rytuał",
                ["charm_Perception"] = "Dobre Oko",
                ["charm_Barrier"] = "Bariera",
                ["charm_Sap"] = "Wysiłek",
                ["charm_Needle"] = "Igła",
                ["charm_Glass"] = "Szkło",
                ["charm_Guardian"] = "Stróż",
                ["charm_Retribution"] = "Odwet",
                ["charm_Stamina"] = "Hart",
                ["charm_Seer"] = "Wyrocznia",
                ["charm_None"] = "Pomiń (Żaden)",

                ["pos_title"] = "Fufu: auto wybór pozycji",
                ["pos_desc"] = "Losowo wybiera odblokowaną pozycję po 3 kartach (np. Fufu)",
                ["pos_rand"] = "Losowo",
                ["pos_vaginal"] = "Waginalnie",
                ["pos_anal"] = "Analnie",
                ["pos_off_desc"] = "Wył.: ręczny wybór pozycji Fufu",
                ["pos_rand_desc"] = "Losowy wybór spośród odblokowanych pozycji Fufu",
                ["pos_vaginal_desc"] = "Zawsze wybieraj pozycję waginalną dla Fufu",
                ["pos_anal_desc"] = "Zawsze wybieraj pozycję analną dla Fufu (powrót do waginalnej, jeśli zablokowana)",
                ["card_delay_title"] = "Opóźnienie kart (s)",
                ["card_delay_desc"] = "Czas oczekiwania przed kliknięciem",
                ["fmt_sec2"] = "0.00 s",
                ["fmt_sec1"] = "0.0 s",
                ["fmt_ms"] = "0.# ms",
                ["fmt_mult"] = "0.0×",
                ["fmt_thrust"] = "{0} cykle",
                ["fmt_hold_auto"] = "Auto (Oryg.)",
                ["fmt_hold_count"] = "{0} traf.",

                ["start_title"] = "Auto «Gotowy!» i start utworu",
                ["start_desc"] = "Zamyka okna wprowadzenia i automatycznie uruchamia utwór",
                ["start_delay_title"] = "Opóźnienie startu (s)",
                ["start_delay_desc"] = "Czas po wyborze kart przed startem",

                ["endur_title"] = "Auto rundy (Wytrzymałość / Nammi)",
                ["endur_desc"] = "Automatycznie klika Kulminację i Jeszcze raz (zatrzymuje na Koniec)",
                ["endur_delay_title"] = "Opóźnienie rundy (s)",
                ["endur_delay_desc"] = "Czas oczekiwania przed kliknięciem",

                ["s2_title"] = "Pełna automatyzacja Samga 2",
                ["s2_desc"] = "Auto Kulminacja, maks. +10 w minigrze i Kontynuuj",
                ["s2_cycles_title"] = "Cykle animacji Samga 2",
                ["s2_cycles_desc"] = "Ile pełnych cykli odtworzyć przed kliknięciem w rundach 2–5",

                ["eran_title"] = "Pełna automatyzacja Eran",
                ["eran_desc"] = "Blokuje trasę, wybiera najwyższy poziom i zapętla rundy",
                ["eran_label"] = "Trasa Eran",
                ["eran_rand"] = "Los. blokada",
                ["eran_corrupt"] = "Korupcja",
                ["eran_purify"] = "Oczyszczenie",
                ["eran_off_desc"] = "Wył.: ręczny wybór trasy Eran",
                ["eran_corrupt_desc"] = "Zawsze ścieżka Korupcji (+1 / +1.5 / +2)",
                ["eran_purify_desc"] = "Zawsze ścieżka Oczyszczenia (-1 / -1.5 / -2)",
                ["eran_rand_desc"] = "Losuje w 1. rundzie i blokuje kierunek",

                ["yumei_title"] = "Pełna automatyzacja Yu i Mei",
                ["yumei_desc"] = "Priorytet «Błogosławieństwa»; przełącza na Mei przed debuffami",

                ["s3_title"] = "Jednolita trasa Samga 3",
                ["s3_desc"] = "Filtruje karty 1★ (Sub) lub ≥2★ (Dom) przez 3 rundy",
                ["s3_label"] = "Samga 3",
                ["s3_manual"] = "1. ręcznie",
                ["s3_rand"] = "Los. blokada",
                ["s3_dom"] = "Tylko Dom",
                ["s3_sub"] = "Tylko Sub",
                ["s3_off_desc"] = "Wył.: zwykły wybór kart bez wymuszania trasy",
                ["s3_manual_desc"] = "Czeka na wybór 1. karty, potem blokuje resztę na tej samej trasie",
                ["s3_dom_desc"] = "Zawsze preferuje karty ≥2★ (Dom)",
                ["s3_sub_desc"] = "Zawsze preferuje karty 1★ (Sub)",
                ["s3_rand_desc"] = "Losuje Sub/Dom na 1. karcie i blokuje",

                ["sec_core"] = "Ocena i ochrona",
                ["bg_title"] = "Działanie w tle",
                ["bg_desc"] = "Kontynuuje grę po przełączeniu okna",
                ["block_title"] = "Blokuj ręczne kliknięcia",
                ["block_desc"] = "Zapobiega przypadkowym pudłom podczas AutoPlay",
                ["perf_title"] = "Wymuś Perfekt",
                ["perf_desc"] = "Zawsze zalicza Perfekt/Krytyk",
                ["sfx_title"] = "Dźwięki trafień",
                ["sfx_desc"] = "Odtwarzaj oryginalne dźwięki",
                ["vfx_title"] = "Animacje i efekty",
                ["vfx_desc"] = "Aktywuje efekty wizualne sceny",
                ["hud_title"] = "Wskaźnik w lewym górnym rogu",
                ["hud_desc"] = "Pokazuje stan w piosenkach i Nawiedzonym Korytarzu",

                ["sec_timing"] = "Synchronizacja i przytrzymania",
                ["offset_title"] = "Przesunięcie (ms)",
                ["offset_desc"] = "Dodatnie = wcześniej, Ujemne = później",
                ["hold_timeout_title"] = "Limit przytrzymania (s)",
                ["hold_timeout_desc"] = "Zabezpieczenie przed zawieszeniem",
                ["hold_hits_title"] = "Bonusowe trafienia przytrzymania",
                ["hold_hits_desc"] = "0 = oryginalne naliczanie (zalecane)",

                ["sec_hotkeys"] = "Skróty klawiszowe",
                ["hk_auto"] = "Przełącz AutoPlay",
                ["hk_panel"] = "Otwórz/zamknij panel",

                ["sec_sprint"] = "Sprint na mapie",
                ["sprint_title"] = "Włącz sprint",
                ["sprint_desc"] = "Przytrzymaj klawisz, aby biec szybciej",
                ["sprint_key"] = "Klawisz sprintu",
                ["sprint_mult_title"] = "Mnożnik prędkości",
                ["sprint_mult_desc"] = "Mnożnik ruchu klawiaturą",
                ["sprint_mouse_title"] = "Prędkość myszy",
                ["sprint_mouse_desc"] = "Prędkość ruchu myszą podczas sprintu",

                ["sec_gold"] = "Złota Reputacja",
                ["gold_title"] = "Zablokuj Złotą Reputację",
                ["gold_desc"] = "Zastępuje wartość czytaną przez grę poniższą liczbą",
                ["gold_val_label"] = "Kwota",
                ["gold_max"] = "Maks",

                ["sec_haunted"] = "Minigra: Nawiedzony Korytarz",
                ["haunted_title"] = "Nieśmiertelność gracza",
                ["haunted_desc"] = "Igor nie goni i nie zabija; odporność na macki i szlam",

                ["sec_lang"] = "Język wtyczki",
                ["lang_label"] = "Język",
                ["lang_auto"] = "Zgodnie z językiem gry",
                ["lang_desc"] = "Aktywny: {0} (zmienia się automatycznie wraz z językiem gry)",

                ["sec_fixes"] = "Poprawki błędów gry",
                ["fix_icon_title"] = "Napraw ikony modyfikatorów",
                ["fix_icon_desc"] = "Naprawia duplikaty ikon i brakujące czerwone ikony",
                ["fix_shop_title"] = "Napraw status w sklepie",
                ["fix_shop_desc"] = "Naprawia błąd, gdy kupione przedmioty znów pokazują «Za mało»",

                ["sec_help"] = "Szybka pomoc",
                ["help_1"] = "• Naciśnij {0}, aby otworzyć/zamknąć ten panel.",
                ["help_2"] = "• Naciśnij {0}, aby włączyć/wyłączyć AutoPlay.",
                ["help_3"] = "• Zmiany działają od razu; kliknij «Zapisz», aby zachować.",

                ["sec_ban_header"] = "Lista zbanowanych kart",
                ["ban_desc"] = "Kliknij dowolny modyfikator, aby go zbanować/odbanować (Czerwony = Zbanowany). Zbanowane karty nie pojawią się przy wyborze.",
                ["ban_count"] = "Zbanowane: {0} / {1}",
                ["ban_clear_all"] = "Wyczyść bany",
                ["ban_group_all"] = "Zbanuj",
                ["ban_group_clear"] = "Wyczyść",
                ["ban_group_red"] = "Czerwone ★★★★ (×2)",
                ["ban_group_gold"] = "Złote ★★★ (×1.5)",
                ["ban_group_silver"] = "Srebrne ★★ (×1.2)",
                ["ban_group_white"] = "Białe ★ (×1)",
                ["mod_Doom"] = "Zagłada",
                ["mod_Double"] = "Podwojenie",
                ["mod_Fission"] = "Rozszczep",
                ["mod_Gravity"] = "Grawitacja",
                ["mod_Ghost"] = "Duch",
                ["mod_Hold"] = "Przedłużenie",
                ["mod_TempoUp"] = "Przyspieszenie",
                ["mod_Mini"] = "Mini",
                ["mod_Mine"] = "Mina",
                ["mod_Nitros"] = "Dopalacze",
                ["mod_Whip"] = "Pejcz",
                ["mod_Blast"] = "Bum"
            }
        };
}
