using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpunkStockToolBox;

[BepInPlugin(Guid, PluginName, PluginVersion)]
public sealed class ToolBoxPlugin : BaseUnityPlugin
{
    public const string Guid = "com.spunkstock.toolbox";
    public const string PluginName = "SpunkStock ToolBox";
    public const string PluginVersion = "1.9.0";

    internal static ToolBoxPlugin Instance { get; private set; }
    internal static ManualLogSource Log { get; private set; }
    internal static ToolBoxGui Gui { get; private set; }

    internal static ConfigEntry<bool> AutoEnabled;
    internal static ConfigEntry<KeyCode> AutoToggleKey;
    internal static ConfigEntry<KeyCode> PanelToggleKey;
    internal static ConfigEntry<bool> ShowHud;
    internal static ConfigEntry<bool> RunInBackground;
    internal static ConfigEntry<bool> BlockManualInput;
    internal static ConfigEntry<bool> ForcePerfect;
    internal static ConfigEntry<float> TimingOffsetMs;
    internal static ConfigEntry<bool> PlayHitSound;
    internal static ConfigEntry<bool> TriggerVisuals;
    internal static ConfigEntry<float> HoldTimeout;
    internal static ConfigEntry<int> HoldBonusHits;

    internal static ConfigEntry<bool> AutoSelectCard;
    internal static ConfigEntry<CardSelectMode> AutoSelectCardMode;
    internal static ConfigEntry<float> AutoSelectCardDelay;
    internal static ConfigEntry<bool> AutoSelectLuckyCharm;
    internal static ConfigEntry<LuckyCharmOption> LuckyCharmChoice;
    internal static ConfigEntry<bool> AutoSelectPosition;
    internal static ConfigEntry<FufuPositionMode> FufuPositionChoice;
    internal static ConfigEntry<bool> AutoStartSong;
    internal static ConfigEntry<float> AutoStartSongDelay;
    internal static ConfigEntry<bool> AutoEndurance;
    internal static ConfigEntry<float> AutoEnduranceDelay;
    internal static ConfigEntry<bool> AutoSamga2MiniGame;
    internal static ConfigEntry<int> Samga2ThrustCycles;
    internal static ConfigEntry<bool> AutoEran;
    internal static ConfigEntry<EranRouteMode> EranRoute;
    internal static ConfigEntry<bool> AutoYuMei;
    internal static ConfigEntry<bool> AutoSamga3Route;
    internal static ConfigEntry<Samga3RouteMode> Samga3Route;

    internal static ConfigEntry<bool> FixModifierIcons;
    internal static ConfigEntry<bool> FixShopDisplay;

    internal static ConfigEntry<bool> GoldEnabled;
    internal static ConfigEntry<int> GoldAmount;

    internal static ConfigEntry<bool> SprintEnabled;
    internal static ConfigEntry<KeyCode> SprintKey;
    internal static ConfigEntry<float> CameraSpeed;
    internal static ConfigEntry<float> SpeedMultiplier;

    internal static ConfigEntry<bool> HauntedGodMode;
    internal static ConfigEntry<PluginLanguage> UiLanguage;
    internal static ConfigEntry<string> BannedModifiers;

    private Harmony _harmony;
    private SprintController _sprint;

    private void Awake()
    {
        Instance = this;
        Log = Logger;

        AutoEnabled = Config.Bind(
            "自动打歌",
            "启用",
            true,
            "总开关：同时控制自动打歌、自动选卡/幸运符、自动开歌与所有关卡自动续轮；关闭后全部暂停");

        AutoToggleKey = Config.Bind(
            "自动打歌",
            "快捷开关按键",
            KeyCode.F2,
            "在游戏内随时一键切换自动打歌开关（清除按键可禁用快捷键）");

        PanelToggleKey = Config.Bind(
            "自动打歌",
            "控制面板按键",
            KeyCode.F1,
            "打开/关闭插件内置图形控制面板的快捷键（清除按键可禁用）");

        ShowHud = Config.Bind(
            "自动打歌",
            "显示状态提示",
            true,
            "打歌或鬼屋时在屏幕左上角显示状态徽标，点击可打开控制面板");

        RunInBackground = Config.Bind(
            "自动打歌",
            "后台运行",
            true,
            "游戏失去焦点时继续运行，便于切窗口挂机");

        BlockManualInput = Config.Bind(
            "自动打歌",
            "屏蔽手动误触",
            true,
            "自动打歌开启时屏蔽手动按键与鼠标点击，防止切回窗口或点菜单时误触断连或触发即死");

        ForcePerfect = Config.Bind(
            "自动打歌",
            "强制Perfect判定",
            true,
            "始终按完美/暴击结算，无视缩小道具与掉帧影响；关闭则按实际击中距离走原版判定");

        TimingOffsetMs = Config.Bind(
            "自动打歌",
            "判定偏移毫秒",
            0f,
            new ConfigDescription(
                "微调自动击打时机（正数提前，负数延后；默认 0 自动匹配当前帧率与流速的最近帧）",
                new AcceptableValueRange<float>(-100f, 100f)));

        PlayHitSound = Config.Bind(
            "自动打歌",
            "按键音效",
            true,
            "自动击中音符时播放原版按键音效");

        TriggerVisuals = Config.Bind(
            "自动打歌",
            "按键动画与特效",
            true,
            "自动击中时触发判定点缩放弹跳与舞台脉冲特效");

        HoldTimeout = Config.Bind(
            "自动打歌",
            "长按超时秒数",
            5f,
            new ConfigDescription(
                "仅在非暂停状态下计时：长按持续超过该秒数后强制收尾的安全兜底",
                new AcceptableValueRange<float>(1f, 20f)));

        HoldBonusHits = Config.Bind(
            "自动打歌",
            "长按收尾补判次数",
            0,
            new ConfigDescription(
                "0 = 自动按长条实际长度结算原版完美次数（推荐）；大于 0 时固定补判指定次数",
                new AcceptableValueRange<int>(0, 20)));

        AutoSelectCard = Config.Bind(
            "自动选卡",
            "启用",
            true,
            "选卡阶段自动选择道具卡片（支持普通歌曲、续局和车轮战模式）");

        AutoSelectCardMode = Config.Bind(
            "自动选卡",
            "选卡策略",
            CardSelectMode.HighestMultiplier,
            "优先选择倍率最高的道具（同倍率随机），或完全随机选择");

        AutoSelectCardDelay = Config.Bind(
            "自动选卡",
            "选卡延迟秒数",
            0.25f,
            new ConfigDescription(
                "当前层卡片全部翻开后等待多少秒再自动点击",
                new AcceptableValueRange<float>(0.05f, 3f)));

        AutoSelectLuckyCharm = Config.Bind(
            "自动选卡",
            "自动选择开局护符",
            true,
            "已购买「幸运符」时，开局自动选择多选一道具并进入选卡界面");

        LuckyCharmChoice = Config.Bind(
            "自动选卡",
            "开局护符偏好",
            LuckyCharmOption.Random,
            "指定开局幸运符自动选择的道具（未解锁则自动回退随机；支持阴阳/仪式/感知/障碍/消音/针/玻璃/守护者/报应/耐力/先知/跳过）");

        AutoSelectPosition = Config.Bind(
            "自动选卡",
            "自动随机选择姿势",
            true,
            "福福场景选完 3 层道具卡后，自动选择姿势分支（随机 / 阴道 / 肛门）");

        FufuPositionChoice = Config.Bind(
            "自动选卡",
            "福福姿势偏好",
            FufuPositionMode.Random,
            "Random = 在已解锁姿势中随机；Vaginal = 固定阴道；Anal = 固定肛门（未解锁则自动回退）");

        AutoStartSong = Config.Bind(
            "自动选卡",
            "选完自动开始游戏",
            true,
            "自动点击开局「准备好！」说明弹窗，并在选完道具卡后自动触发开歌（无需手动按 Z 或点鼠标左键）");

        AutoStartSongDelay = Config.Bind(
            "自动选卡",
            "自动开歌延迟秒数",
            0.35f,
            new ConfigDescription(
                "选完道具后等待多少秒自动开始演奏",
                new AcceptableValueRange<float>(0f, 3f)));

        AutoEndurance = Config.Bind(
            "自动选卡",
            "耐力模式自动续轮",
            true,
            "仅在耐力多轮模式生效：自动点击「高潮！」与「再次！」打满 3 轮，最后停在「完成」按钮等待手动进结算；普通模式保持手动");

        AutoEnduranceDelay = Config.Bind(
            "自动选卡",
            "耐力续轮延迟秒数",
            0.8f,
            new ConfigDescription(
                "耐力模式中出现「高潮！」或「再次！」按钮后等待多少秒再自动点击",
                new AcceptableValueRange<float>(0.1f, 5f)));

        AutoSamga2MiniGame = Config.Bind(
            "自动打歌",
            "萨姆加2自动满深击",
            true,
            "萨姆加 2 回合结束后自动点击「高潮」，深击小游戏等待完整抽插后拿满 5 次 +10 分；若耐力条未归零则自动点击「继续」进入下一轮");

        Samga2ThrustCycles = Config.Bind(
            "自动打歌",
            "萨姆加2深击间隔抽插次数",
            2,
            new ConfigDescription(
                "萨姆加 2 第 2~5 轮击中按钮出现后，保留几次完整的「抽出→插入」动画再点击「击中」",
                new AcceptableValueRange<int>(1, 8)));

        AutoEran = Config.Bind(
            "自动选卡",
            "伊兰全流程自动",
            true,
            "伊兰场景自动选择腐败/净化路线（固定同向并选已解锁最高档位），并自动点击每轮结束后的「高潮！」与「再次！」直到腐败/净化条拉满");

        EranRoute = Config.Bind(
            "自动选卡",
            "伊兰路线选择",
            EranRouteMode.RandomLocked,
            "首轮随机决定腐败或净化并锁定同向，或固定腐败 / 固定净化");

        AutoYuMei = Config.Bind(
            "自动选卡",
            "余与阿美全流程自动",
            true,
            "余与阿美双人场景：选卡优先选专用道具「祝福」；余进度条无祝福且快碰到负面道具时自动切换至阿美，刷到祝福或余进度偏低时自动切回，并自动续轮阿美高潮/再次");

        AutoSamga3Route = Config.Bind(
            "自动选卡",
            "萨姆加3统一路线选卡",
            true,
            "萨姆加 3 场景自动控制 3 轮选卡统一走服从（1星白卡）或支配（≥2星银/金/红卡）路线");

        Samga3Route = Config.Bind(
            "自动选卡",
            "萨姆加3路线模式",
            Samga3RouteMode.ManualFirst,
            "手选第1张道具定路线（后续3轮自动统一）、首张随机锁定、固定支配或固定服从");

        FixModifierIcons = Config.Bind(
            "Bug修复",
            "修复道具图标错乱",
            true,
            "修复加速道具名称多出感叹号导致复用上一个道具图标，以及红色道具缺失图标的原版问题");

        FixShopDisplay = Config.Bind(
            "Bug修复",
            "修复商店已购买显示",
            true,
            "修复商店中已购买的一次性商品与饮料被本地化组件覆盖成“不足够”、需再次点击才显示“已购买”的原版问题");

        GoldEnabled = Config.Bind(
            "黄金声誉",
            "启用",
            false,
            "开启后游戏读取到的黄金声誉固定为下方数值");

        GoldAmount = Config.Bind(
            "黄金声誉",
            "数量",
            999999,
            new ConfigDescription(
                "替换黄金声誉的数值",
                new AcceptableValueRange<int>(0, 9999999)));

        SprintEnabled = Config.Bind(
            "移动加速",
            "启用",
            true,
            "按住加速键时提高移动速度");

        SprintKey = Config.Bind(
            "移动加速",
            "加速键",
            KeyCode.LeftShift,
            "按住该键加速");

        CameraSpeed = Config.Bind(
            "移动加速",
            "镜头灵敏度",
            15f,
            new ConfigDescription(
                "加速时的鼠标寻路移动速度",
                new AcceptableValueRange<float>(0.1f, 100f)));

        SpeedMultiplier = Config.Bind(
            "移动加速",
            "速度倍率",
            3f,
            new ConfigDescription(
                "加速时的移动速度倍率",
                new AcceptableValueRange<float>(1f, 10f)));

        HauntedGodMode = Config.Bind(
            "鬼屋小游戏",
            "主角无敌",
            true,
            "开启后在余帐篷的鬼屋走廊小游戏中免疫鬼怪追击/抓捕，同时免疫触手与史莱姆陷阱");

        UiLanguage = Config.Bind(
            "界面设置",
            "插件语言",
            PluginLanguage.Auto,
            "Auto = 自动跟随游戏内选择的语言（支持简中/英语/俄语/葡语/法语/波兰语），也可手动指定固定语言");

        BannedModifiers = Config.Bind(
            "自动选卡",
            "禁用道具列表",
            string.Empty,
            "以逗号分隔的被禁用道具内部名称（如 Doom,Mini,Mine）；被禁用的道具不会在选卡界面出现");

        ToolBoxLoc.Initialize();

        ApplyRunInBackground(RunInBackground.Value);
        RunInBackground.SettingChanged += OnRunInBackgroundChanged;

        Gui = new ToolBoxGui();
        _sprint = new SprintController();
        SceneManager.sceneLoaded += OnSceneLoaded;

        _harmony = new Harmony(Guid);
        _harmony.PatchAll();

        Log.LogInfo($"音乐节工具箱 v{PluginVersion} 已加载（{PanelToggleKey.Value} 打开控制面板，{AutoToggleKey.Value} 开关自动打歌）");
    }

    private void Update()
    {
        Gui?.Update();

        if (RunInBackground.Value && !Application.runInBackground)
        {
            Application.runInBackground = true;
        }

        _sprint?.Tick();
    }

    private void OnGUI()
    {
        Gui?.OnGUI();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AutoHoldPatch.ClearAll();
        AutoPlayVisuals.ClearAll();
        AutoCardSelectPatch.ResetState();
        AutoLuckyCharmPatch.ResetState();
        AutoReadyTutorialPatch.ResetState();
        AutoPositionChoicePatch.ResetState();
        AutoIntroStartPatch.ResetState();
        AutoEnduranceClimaxPatch.ResetState();
        AutoEnduranceAgainHelper.ResetState();
        AutoNammiPatch.ResetState();
        AutoSamga2MiniGamePatch.ResetState();
        AutoEranPatch.ResetState();
        AutoYuMeiPatch.ResetState();
        AutoSamga3Patch.ResetState();
        HauntedGodModePatch.ResetState();
        _sprint?.OnSceneLoaded();
    }

    private void OnDestroy()
    {
        RunInBackground.SettingChanged -= OnRunInBackgroundChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        _sprint?.Dispose();
        Gui?.Dispose();
        Gui = null;
        ToolBoxLoc.Dispose();
        _harmony?.UnpatchSelf();
        Instance = null;
    }

    private static void OnRunInBackgroundChanged(object sender, EventArgs e)
    {
        ApplyRunInBackground(RunInBackground.Value);
    }

    private static void ApplyRunInBackground(bool value)
    {
        if (Application.runInBackground != value)
        {
            Application.runInBackground = value;
        }
    }
}
