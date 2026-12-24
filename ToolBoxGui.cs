using System;
using BepInEx.Configuration;
using UnityEngine;

namespace SpunkStockToolBox;

internal sealed class ToolBoxGui
{
    private const int WindowId = 0x53544231;

    private static readonly string[] TabKeys = { "tab_auto", "tab_ban", "tab_misc", "tab_fixes" };

    private static readonly LuckyCharmOption[] LuckyCharmOptions = (LuckyCharmOption[])Enum.GetValues(typeof(LuckyCharmOption));
    private static readonly PluginLanguage[] PluginLanguageOptions = (PluginLanguage[])Enum.GetValues(typeof(PluginLanguage));

    private static readonly KeyCode[] ModifierKeys =
    {
        KeyCode.LeftShift, KeyCode.RightShift,
        KeyCode.LeftControl, KeyCode.RightControl,
        KeyCode.LeftAlt, KeyCode.RightAlt
    };

    private bool _panelOpen;
    private int _selectedTab;
    private Rect _windowRect = new Rect(40f, 54f, 460f, 590f);
    private bool _windowInitialized;
    private Vector2 _scrollPos;

    private float _toastUntil;
    private string _toastText;
    private float _statusMsgUntil;
    private string _statusMsg;

    private ConfigEntry<KeyCode> _rebindingEntry;
    private string _goldInputText;
    private int _lastGoldValue = int.MinValue;

    private bool _stylesReady;
    private Texture2D _texWindowBg;
    private Texture2D _texSectionBg;
    private Texture2D _texBtnNormal;
    private Texture2D _texBtnHover;
    private Texture2D _texBtnActive;
    private Texture2D _texTabActive;
    private Texture2D _texOnBg;
    private Texture2D _texOffBg;
    private Texture2D _texHudOn;
    private Texture2D _texHudOff;
    private Texture2D _texInputBg;

    private GUIStyle _windowStyle;
    private GUIStyle _sectionStyle;
    private GUIStyle _headerStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _dimLabelStyle;
    private GUIStyle _valueStyle;
    private GUIStyle _buttonStyle;
    private GUIStyle _tabStyle;
    private GUIStyle _tabActiveStyle;
    private GUIStyle _toggleOnStyle;
    private GUIStyle _toggleOffStyle;
    private GUIStyle _inputStyle;
    private GUIStyle _hudStyle;
    private GUIStyle _closeBtnStyle;

    internal bool IsOpen => _panelOpen;

    internal bool IsPointerOverUi()
    {
        if (!_panelOpen)
        {
            return false;
        }

        Vector3 mouse = Input.mousePosition;
        Vector2 guiPos = new Vector2(mouse.x, Screen.height - mouse.y);
        return _windowRect.Contains(guiPos);
    }

    internal void ShowToast(string message, float duration = 2f)
    {
        _toastText = message;
        _toastUntil = Time.unscaledTime + duration;
    }

    internal void TogglePanel()
    {
        _panelOpen = !_panelOpen;
        _rebindingEntry = null;
        if (_panelOpen)
        {
            ToolBoxLoc.RefreshFromGameLocale();
            EnsureWindowInBounds();
            Cursor.visible = true;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
            }
        }
    }

    internal void Update()
    {
        if (_rebindingEntry != null)
        {
            HandleRebindInUpdate();
            return;
        }

        KeyCode panelKey = ToolBoxPlugin.PanelToggleKey.Value;
        if (panelKey != KeyCode.None && Input.GetKeyDown(panelKey))
        {
            TogglePanel();
        }

        KeyCode autoKey = ToolBoxPlugin.AutoToggleKey.Value;
        if (autoKey != KeyCode.None && Input.GetKeyDown(autoKey))
        {
            ToolBoxPlugin.AutoEnabled.Value = !ToolBoxPlugin.AutoEnabled.Value;
            ShowToast(ToolBoxLoc.Get(ToolBoxPlugin.AutoEnabled.Value ? "toast_auto_on" : "toast_auto_off"));
            ToolBoxPlugin.Log?.LogInfo(ToolBoxPlugin.AutoEnabled.Value ? "[自动打歌] 已开启" : "[自动打歌] 已关闭");
        }
    }

    internal void OnGUI()
    {
        EnsureStyles();

        if (_rebindingEntry != null && Event.current != null && Event.current.type == EventType.KeyDown)
        {
            KeyCode code = Event.current.keyCode;
            if (code == KeyCode.Escape)
            {
                _rebindingEntry = null;
                Event.current.Use();
            }
            else if (code != KeyCode.None)
            {
                _rebindingEntry.Value = code;
                _rebindingEntry = null;
                SetStatus(ToolBoxLoc.Get("status_key_updated"));
                Event.current.Use();
            }
        }

        DrawHudBadge();

        if (!_panelOpen)
        {
            return;
        }

        EnsureWindowInBounds();
        _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, string.Empty, _windowStyle);
        EnsureWindowInBounds();
    }

    private void HandleRebindInUpdate()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            _rebindingEntry = null;
            return;
        }

        for (int i = 0; i < ModifierKeys.Length; i++)
        {
            if (Input.GetKeyDown(ModifierKeys[i]))
            {
                _rebindingEntry.Value = ModifierKeys[i];
                _rebindingEntry = null;
                SetStatus(ToolBoxLoc.Get("status_key_updated"));
                return;
            }
        }
    }

    private void DrawHudBadge()
    {
        bool showToast = Time.unscaledTime < _toastUntil;
        bool inRhythmScene = BeatScroller.instance != null;
        bool inHauntedHall = !inRhythmScene && HauntedGodModePatch.IsInHauntedHall;

        if (!ToolBoxPlugin.ShowHud.Value && !showToast)
        {
            return;
        }

        if (!inRhythmScene && !inHauntedHall && !showToast)
        {
            return;
        }

        bool enabled = inHauntedHall && !showToast
            ? ToolBoxPlugin.HauntedGodMode.Value
            : ToolBoxPlugin.AutoEnabled.Value;
        _hudStyle.normal.background = enabled ? _texHudOn : _texHudOff;
        _hudStyle.hover.background = enabled ? _texHudOn : _texHudOff;
        _hudStyle.active.background = enabled ? _texHudOn : _texHudOff;
        _hudStyle.normal.textColor = enabled ? new Color(0.86f, 1f, 0.9f, 1f) : new Color(1f, 0.86f, 0.86f, 1f);
        _hudStyle.hover.textColor = Color.white;

        string autoKeyTag = ToolBoxPlugin.AutoToggleKey.Value == KeyCode.None
            ? string.Empty
            : $"[{ToolBoxLoc.FormatKeyCode(ToolBoxPlugin.AutoToggleKey.Value)}]";
        string panelKeyTag = ToolBoxPlugin.PanelToggleKey.Value == KeyCode.None
            ? string.Empty
            : ToolBoxLoc.Format("hud_panel", ToolBoxLoc.FormatKeyCode(ToolBoxPlugin.PanelToggleKey.Value));

        string text;
        if (showToast && !string.IsNullOrEmpty(_toastText))
        {
            text = _toastText;
        }
        else if (inHauntedHall)
        {
            text = ToolBoxLoc.Format(enabled ? "hud_haunted_on" : "hud_haunted_off", panelKeyTag);
        }
        else
        {
            text = ToolBoxLoc.Format(enabled ? "hud_auto_on" : "hud_auto_off", autoKeyTag, panelKeyTag);
        }

        Vector2 measured = _hudStyle.CalcSize(new GUIContent(text));
        float badgeWidth = Mathf.Clamp(measured.x + 18f, 210f, Mathf.Max(260f, Screen.width - 28f));
        if (GUI.Button(new Rect(14f, 14f, badgeWidth, 28f), text, _hudStyle))
        {
            TogglePanel();
        }
    }

    private void DrawWindow(int id)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(ToolBoxLoc.Format("window_title", ToolBoxPlugin.PluginVersion), _headerStyle, GUILayout.Height(26f));
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("×", _closeBtnStyle, GUILayout.Width(28f), GUILayout.Height(24f)))
        {
            _panelOpen = false;
            _rebindingEntry = null;
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);

        GUILayout.BeginHorizontal();
        for (int i = 0; i < TabKeys.Length; i++)
        {
            GUIStyle style = _selectedTab == i ? _tabActiveStyle : _tabStyle;
            if (GUILayout.Button(ToolBoxLoc.Get(TabKeys[i]), style, GUILayout.Height(28f)))
            {
                _selectedTab = i;
                _scrollPos = Vector2.zero;
            }
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);

        _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
        switch (_selectedTab)
        {
            case 0:
                DrawAutoPlayTab();
                break;
            case 1:
                DrawModBanTab();
                break;
            case 2:
                DrawSprintAndGoldTab();
                break;
            case 3:
                DrawFixesTab();
                break;
        }
        GUILayout.EndScrollView();

        GUILayout.Space(6f);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button(ToolBoxLoc.Get("btn_save"), _buttonStyle, GUILayout.Height(28f)))
        {
            ToolBoxPlugin.Instance?.Config.Save();
            SetStatus(ToolBoxLoc.Get("status_saved"));
        }
        if (GUILayout.Button(ToolBoxLoc.Get("btn_reset_all"), _buttonStyle, GUILayout.Height(28f)))
        {
            ResetAllDefaults();
            SetStatus(ToolBoxLoc.Get("status_reset"));
        }
        GUILayout.EndHorizontal();

        if (Time.unscaledTime < _statusMsgUntil && !string.IsNullOrEmpty(_statusMsg))
        {
            GUILayout.Space(2f);
            GUILayout.Label(_statusMsg, _dimLabelStyle);
        }

        GUI.DragWindow(new Rect(0f, 0f, _windowRect.width - 36f, 34f));
    }

    private void DrawAutoPlayTab()
    {
        GUILayout.BeginVertical(_sectionStyle);
        DrawToggleRow(ToolBoxLoc.Get("auto_master_title"), ToolBoxLoc.Get("auto_master_desc"), ToolBoxPlugin.AutoEnabled);
        DrawTelemetryBox();
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_flow"), _headerStyle);
        if (!ToolBoxPlugin.AutoEnabled.Value)
        {
            GUILayout.Label(ToolBoxLoc.Get("flow_paused_hint"), _dimLabelStyle);
        }
        GUILayout.Space(4f);

        // 1. Auto card selection: 3-button segmented row (关闭 / 按最高倍率 / 随机选择)
        bool cardOn = ToolBoxPlugin.AutoSelectCard.Value;
        CardSelectMode cardMode = ToolBoxPlugin.AutoSelectCardMode.Value;
        GUILayout.Label(ToolBoxLoc.Get("auto_card_title"), _labelStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(ToolBoxLoc.Get("btn_disable"), !cardOn ? _toggleOffStyle : _buttonStyle, GUILayout.Width(62f), GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectCard.Value = false;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("card_mode_mult"), cardOn && cardMode == CardSelectMode.HighestMultiplier ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectCard.Value = true;
            ToolBoxPlugin.AutoSelectCardMode.Value = CardSelectMode.HighestMultiplier;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("card_mode_rand"), cardOn && cardMode == CardSelectMode.Random ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectCard.Value = true;
            ToolBoxPlugin.AutoSelectCardMode.Value = CardSelectMode.Random;
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(
            ToolBoxLoc.Get(!cardOn ? "card_mode_off_desc" : (cardMode == CardSelectMode.HighestMultiplier ? "card_mode_mult_desc" : "card_mode_rand_desc")),
            _dimLabelStyle);
        GUILayout.Space(6f);

        // 2. Lucky Charm: compact 1-row control ([关闭] + [<] [道具] [>])
        DrawLuckyCharmSelectorRow();

        if (cardOn || ToolBoxPlugin.AutoSelectLuckyCharm.Value || ToolBoxPlugin.AutoSelectPosition.Value || ToolBoxPlugin.AutoEran.Value)
        {
            DrawFloatSliderRow(
                ToolBoxLoc.Get("card_delay_title"),
                ToolBoxLoc.Get("card_delay_desc"),
                ToolBoxPlugin.AutoSelectCardDelay,
                0.05f,
                3f,
                ToolBoxLoc.Get("fmt_sec2"),
                0.25f,
                20f);
        }

        // 3. Auto Ready! & Start song
        DrawToggleRow(ToolBoxLoc.Get("start_title"), ToolBoxLoc.Get("start_desc"), ToolBoxPlugin.AutoStartSong);
        if (ToolBoxPlugin.AutoStartSong.Value)
        {
            DrawFloatSliderRow(
                ToolBoxLoc.Get("start_delay_title"),
                ToolBoxLoc.Get("start_delay_desc"),
                ToolBoxPlugin.AutoStartSongDelay,
                0f,
                3f,
                ToolBoxLoc.Get("fmt_sec2"),
                0.35f,
                20f);
        }

        // 4. Endurance & Nammi auto next round
        DrawToggleRow(ToolBoxLoc.Get("endur_title"), ToolBoxLoc.Get("endur_desc"), ToolBoxPlugin.AutoEndurance);
        if (ToolBoxPlugin.AutoEndurance.Value || ToolBoxPlugin.AutoSamga2MiniGame.Value || ToolBoxPlugin.AutoEran.Value || ToolBoxPlugin.AutoYuMei.Value)
        {
            DrawFloatSliderRow(
                ToolBoxLoc.Get("endur_delay_title"),
                ToolBoxLoc.Get("endur_delay_desc"),
                ToolBoxPlugin.AutoEnduranceDelay,
                0.1f,
                5f,
                ToolBoxLoc.Get("fmt_sec1"),
                0.8f,
                10f);
        }
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        // Stage-specific automation card
        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_stages"), _headerStyle);
        GUILayout.Space(4f);

        // Fufu position: 4-button row (关闭 / 随机 / 阴道 / 肛门)
        bool posOn = ToolBoxPlugin.AutoSelectPosition.Value;
        FufuPositionMode posMode = ToolBoxPlugin.FufuPositionChoice.Value;
        GUILayout.Label(ToolBoxLoc.Get("pos_title"), _labelStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(ToolBoxLoc.Get("btn_disable"), !posOn ? _toggleOffStyle : _buttonStyle, GUILayout.Width(58f), GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectPosition.Value = false;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("pos_rand"), posOn && posMode == FufuPositionMode.Random ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectPosition.Value = true;
            ToolBoxPlugin.FufuPositionChoice.Value = FufuPositionMode.Random;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("pos_vaginal"), posOn && posMode == FufuPositionMode.Vaginal ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectPosition.Value = true;
            ToolBoxPlugin.FufuPositionChoice.Value = FufuPositionMode.Vaginal;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("pos_anal"), posOn && posMode == FufuPositionMode.Anal ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectPosition.Value = true;
            ToolBoxPlugin.FufuPositionChoice.Value = FufuPositionMode.Anal;
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(
            ToolBoxLoc.Get(!posOn ? "pos_off_desc" : (posMode switch
            {
                FufuPositionMode.Vaginal => "pos_vaginal_desc",
                FufuPositionMode.Anal => "pos_anal_desc",
                _ => "pos_rand_desc"
            })),
            _dimLabelStyle);
        GUILayout.Space(6f);

        // Samga 2
        DrawToggleRow(ToolBoxLoc.Get("s2_title"), ToolBoxLoc.Get("s2_desc"), ToolBoxPlugin.AutoSamga2MiniGame);
        if (ToolBoxPlugin.AutoSamga2MiniGame.Value)
        {
            DrawIntSliderRow(
                ToolBoxLoc.Get("s2_cycles_title"),
                ToolBoxLoc.Get("s2_cycles_desc"),
                ToolBoxPlugin.Samga2ThrustCycles,
                1,
                8,
                val => ToolBoxLoc.Format("fmt_thrust", val),
                2);
        }

        // Eran: 4-button row (关闭 / 随机锁定 / 固定腐败 / 固定净化)
        bool eranOn = ToolBoxPlugin.AutoEran.Value;
        EranRouteMode eranMode = ToolBoxPlugin.EranRoute.Value;
        GUILayout.Label(ToolBoxLoc.Get("eran_title"), _labelStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(ToolBoxLoc.Get("btn_disable"), !eranOn ? _toggleOffStyle : _buttonStyle, GUILayout.Width(58f), GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoEran.Value = false;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("eran_rand"), eranOn && eranMode == EranRouteMode.RandomLocked ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoEran.Value = true;
            ToolBoxPlugin.EranRoute.Value = EranRouteMode.RandomLocked;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("eran_corrupt"), eranOn && eranMode == EranRouteMode.Corruption ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoEran.Value = true;
            ToolBoxPlugin.EranRoute.Value = EranRouteMode.Corruption;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("eran_purify"), eranOn && eranMode == EranRouteMode.Purification ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoEran.Value = true;
            ToolBoxPlugin.EranRoute.Value = EranRouteMode.Purification;
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(
            ToolBoxLoc.Get(!eranOn ? "eran_off_desc" : (eranMode switch
            {
                EranRouteMode.Corruption => "eran_corrupt_desc",
                EranRouteMode.Purification => "eran_purify_desc",
                _ => "eran_rand_desc"
            })),
            _dimLabelStyle);
        GUILayout.Space(6f);

        // Yu & Mei
        DrawToggleRow(ToolBoxLoc.Get("yumei_title"), ToolBoxLoc.Get("yumei_desc"), ToolBoxPlugin.AutoYuMei);

        // Samga 3: 5-button row (关闭 / 手选首张 / 随机锁定 / 固定支配 / 固定服从)
        bool s3On = ToolBoxPlugin.AutoSamga3Route.Value;
        Samga3RouteMode s3Mode = ToolBoxPlugin.Samga3Route.Value;
        GUILayout.Label(ToolBoxLoc.Get("s3_title"), _labelStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(ToolBoxLoc.Get("btn_disable"), !s3On ? _toggleOffStyle : _buttonStyle, GUILayout.Width(54f), GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSamga3Route.Value = false;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("s3_manual"), s3On && s3Mode == Samga3RouteMode.ManualFirst ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSamga3Route.Value = true;
            ToolBoxPlugin.Samga3Route.Value = Samga3RouteMode.ManualFirst;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("s3_rand"), s3On && s3Mode == Samga3RouteMode.RandomLocked ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSamga3Route.Value = true;
            ToolBoxPlugin.Samga3Route.Value = Samga3RouteMode.RandomLocked;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("s3_dom"), s3On && s3Mode == Samga3RouteMode.Dom ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSamga3Route.Value = true;
            ToolBoxPlugin.Samga3Route.Value = Samga3RouteMode.Dom;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("s3_sub"), s3On && s3Mode == Samga3RouteMode.Sub ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSamga3Route.Value = true;
            ToolBoxPlugin.Samga3Route.Value = Samga3RouteMode.Sub;
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(
            ToolBoxLoc.Get(!s3On ? "s3_off_desc" : (s3Mode switch
            {
                Samga3RouteMode.ManualFirst => "s3_manual_desc",
                Samga3RouteMode.Dom => "s3_dom_desc",
                Samga3RouteMode.Sub => "s3_sub_desc",
                _ => "s3_rand_desc"
            })),
            _dimLabelStyle);
        GUILayout.Space(4f);
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_core"), _headerStyle);
        GUILayout.Space(4f);
        DrawToggleRow(ToolBoxLoc.Get("bg_title"), ToolBoxLoc.Get("bg_desc"), ToolBoxPlugin.RunInBackground);
        DrawToggleRow(ToolBoxLoc.Get("block_title"), ToolBoxLoc.Get("block_desc"), ToolBoxPlugin.BlockManualInput);
        DrawToggleRow(ToolBoxLoc.Get("perf_title"), ToolBoxLoc.Get("perf_desc"), ToolBoxPlugin.ForcePerfect);
        DrawToggleRow(ToolBoxLoc.Get("sfx_title"), ToolBoxLoc.Get("sfx_desc"), ToolBoxPlugin.PlayHitSound);
        DrawToggleRow(ToolBoxLoc.Get("vfx_title"), ToolBoxLoc.Get("vfx_desc"), ToolBoxPlugin.TriggerVisuals);
        DrawToggleRow(ToolBoxLoc.Get("hud_title"), ToolBoxLoc.Get("hud_desc"), ToolBoxPlugin.ShowHud);
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_timing"), _headerStyle);
        GUILayout.Space(4f);

        DrawFloatSliderRow(
            ToolBoxLoc.Get("offset_title"),
            ToolBoxLoc.Get("offset_desc"),
            ToolBoxPlugin.TimingOffsetMs,
            -100f,
            100f,
            ToolBoxLoc.Get("fmt_ms"),
            0f);

        DrawFloatSliderRow(
            ToolBoxLoc.Get("hold_timeout_title"),
            ToolBoxLoc.Get("hold_timeout_desc"),
            ToolBoxPlugin.HoldTimeout,
            1f,
            20f,
            ToolBoxLoc.Get("fmt_sec1"),
            5f);

        DrawIntSliderRow(
            ToolBoxLoc.Get("hold_hits_title"),
            ToolBoxLoc.Get("hold_hits_desc"),
            ToolBoxPlugin.HoldBonusHits,
            0,
            20,
            val => val == 0 ? ToolBoxLoc.Get("fmt_hold_auto") : ToolBoxLoc.Format("fmt_hold_count", val),
            0);
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_hotkeys"), _headerStyle);
        GUILayout.Space(4f);
        DrawKeybindRow(ToolBoxLoc.Get("hk_auto"), ToolBoxPlugin.AutoToggleKey);
        DrawKeybindRow(ToolBoxLoc.Get("hk_panel"), ToolBoxPlugin.PanelToggleKey);
        GUILayout.EndVertical();
    }

    private void DrawTelemetryBox()
    {
        BeatScroller scroller = BeatScroller.instance;
        GameManager gm = GameManager.instance;
        if (scroller == null || gm == null)
        {
            GUILayout.Label(ToolBoxLoc.Get("tele_none"), _dimLabelStyle);
            return;
        }

        float pitch = scroller.theSong != null ? scroller.theSong.pitch : 1f;
        float speed = RhythmMath.GetWorldScrollSpeed(scroller);
        float approach = RhythmMath.GetApproachSign(scroller, gm.MainHubPivot);
        string gravStr = ToolBoxLoc.Get(approach < 0f ? "tele_grav_flip" : "tele_grav_norm");
        string stateStr = ToolBoxLoc.Get(
            scroller.isPaused ? "tele_paused"
            : (gm.hasWon ? "tele_won"
            : (scroller.hasStarted ? "tele_playing" : "tele_ready")));

        GUILayout.Space(4f);
        GUILayout.Label(
            ToolBoxLoc.Format("tele_line1", stateStr, scroller.beatTempo.ToString("0.#"), pitch.ToString("0.00")),
            _dimLabelStyle);
        GUILayout.Label(
            ToolBoxLoc.Format("tele_line2", speed.ToString("0.0"), gravStr, AutoHoldPatch.ActiveCount),
            _dimLabelStyle);

        ScoreHolder score = ScoreHolder.instance;
        if (score != null)
        {
            GUILayout.Label(
                ToolBoxLoc.Format("tele_line3", score.perfectHits, score.goodHits, score.misses, score.repMultiplier.ToString("0.0")),
                _dimLabelStyle);
        }
    }

    private void DrawModBanTab()
    {
        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label(ToolBoxLoc.Get("sec_ban_header"), _headerStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label(
            ToolBoxLoc.Format("ban_count", ModBanManager.BannedCount, ModBanManager.AllBannableMods.Length),
            _valueStyle);
        GUILayout.EndHorizontal();

        GUILayout.Space(4f);
        GUILayout.Label(ToolBoxLoc.Get("ban_desc"), _dimLabelStyle);
        GUILayout.Space(6f);

        if (GUILayout.Button(ToolBoxLoc.Get("ban_clear_all"), _buttonStyle, GUILayout.Height(25f)))
        {
            ModBanManager.ClearAll();
        }
        GUILayout.EndVertical();

        GUILayout.Space(8f);
        DrawBanGroup(ToolBoxLoc.Get("ban_group_red"), ModBanManager.RedMods);
        GUILayout.Space(6f);
        DrawBanGroup(ToolBoxLoc.Get("ban_group_gold"), ModBanManager.GoldMods);
        GUILayout.Space(6f);
        DrawBanGroup(ToolBoxLoc.Get("ban_group_silver"), ModBanManager.SilverMods);
        GUILayout.Space(6f);
        DrawBanGroup(ToolBoxLoc.Get("ban_group_white"), ModBanManager.WhiteMods);
    }

    private void DrawBanGroup(string title, string[] mods)
    {
        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label(title, _headerStyle);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button(ToolBoxLoc.Get("ban_group_all"), _buttonStyle, GUILayout.Width(58f), GUILayout.Height(21f)))
        {
            ModBanManager.SetGroupBanned(mods, true);
        }
        if (GUILayout.Button(ToolBoxLoc.Get("ban_group_clear"), _buttonStyle, GUILayout.Width(52f), GUILayout.Height(21f)))
        {
            ModBanManager.SetGroupBanned(mods, false);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(5f);

        const int columns = 3;
        for (int i = 0; i < mods.Length; i += columns)
        {
            GUILayout.BeginHorizontal();
            for (int c = 0; c < columns; c++)
            {
                int idx = i + c;
                if (idx < mods.Length)
                {
                    string modName = mods[idx];
                    bool banned = ModBanManager.IsBanned(modName);
                    string label = banned
                        ? "× " + ToolBoxLoc.FormatModifierName(modName)
                        : ToolBoxLoc.FormatModifierName(modName);
                    GUIStyle style = banned ? _toggleOffStyle : _buttonStyle;
                    if (GUILayout.Button(label, style, GUILayout.Height(26f), GUILayout.ExpandWidth(true)))
                    {
                        ModBanManager.ToggleBan(modName);
                    }
                }
                else
                {
                    GUILayout.Label(string.Empty, GUILayout.ExpandWidth(true));
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(3f);
        }

        GUILayout.EndVertical();
    }

    private void DrawSprintAndGoldTab()
    {
        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_sprint"), _headerStyle);
        GUILayout.Space(4f);
        DrawToggleRow(ToolBoxLoc.Get("sprint_title"), ToolBoxLoc.Get("sprint_desc"), ToolBoxPlugin.SprintEnabled);
        if (ToolBoxPlugin.SprintEnabled.Value)
        {
            DrawKeybindRow(ToolBoxLoc.Get("sprint_key"), ToolBoxPlugin.SprintKey);
            DrawFloatSliderRow(
                ToolBoxLoc.Get("sprint_mult_title"),
                ToolBoxLoc.Get("sprint_mult_desc"),
                ToolBoxPlugin.SpeedMultiplier,
                1f,
                10f,
                ToolBoxLoc.Get("fmt_mult"),
                3f);
            DrawFloatSliderRow(
                ToolBoxLoc.Get("sprint_mouse_title"),
                ToolBoxLoc.Get("sprint_mouse_desc"),
                ToolBoxPlugin.CameraSpeed,
                0.1f,
                100f,
                "0.0",
                15f);
        }
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_gold"), _headerStyle);
        GUILayout.Space(4f);
        DrawToggleRow(ToolBoxLoc.Get("gold_title"), ToolBoxLoc.Get("gold_desc"), ToolBoxPlugin.GoldEnabled);

        if (ToolBoxPlugin.GoldEnabled.Value)
        {
            if (_lastGoldValue != ToolBoxPlugin.GoldAmount.Value)
            {
                _lastGoldValue = ToolBoxPlugin.GoldAmount.Value;
                _goldInputText = _lastGoldValue.ToString();
            }

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(ToolBoxLoc.Get("gold_val_label"), _labelStyle, GUILayout.Width(80f));
            string edited = GUILayout.TextField(_goldInputText ?? string.Empty, 10, _inputStyle, GUILayout.Width(130f), GUILayout.Height(24f));
            if (edited != _goldInputText)
            {
                _goldInputText = edited;
                if (int.TryParse(edited, out int parsed))
                {
                    parsed = Mathf.Clamp(parsed, 0, 9999999);
                    ToolBoxPlugin.GoldAmount.Value = parsed;
                    _lastGoldValue = parsed;
                }
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("99999", _buttonStyle, GUILayout.Width(58f), GUILayout.Height(24f)))
            {
                ToolBoxPlugin.GoldAmount.Value = 99999;
            }
            if (GUILayout.Button("999999", _buttonStyle, GUILayout.Width(64f), GUILayout.Height(24f)))
            {
                ToolBoxPlugin.GoldAmount.Value = 999999;
            }
            if (GUILayout.Button(ToolBoxLoc.Get("gold_max"), _buttonStyle, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                ToolBoxPlugin.GoldAmount.Value = 9999999;
            }
            GUILayout.EndHorizontal();

            int sliderVal = Mathf.RoundToInt(GUILayout.HorizontalSlider(ToolBoxPlugin.GoldAmount.Value, 0f, 9999999f));
            if (sliderVal != ToolBoxPlugin.GoldAmount.Value)
            {
                ToolBoxPlugin.GoldAmount.Value = sliderVal;
            }
        }
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_haunted"), _headerStyle);
        GUILayout.Space(4f);
        DrawToggleRow(ToolBoxLoc.Get("haunted_title"), ToolBoxLoc.Get("haunted_desc"), ToolBoxPlugin.HauntedGodMode);
        GUILayout.EndVertical();
    }

    private void DrawFixesTab()
    {
        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_lang"), _headerStyle);
        GUILayout.Space(4f);
        DrawLanguageSelectorRow();
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_fixes"), _headerStyle);
        GUILayout.Space(4f);
        DrawToggleRow(ToolBoxLoc.Get("fix_icon_title"), ToolBoxLoc.Get("fix_icon_desc"), ToolBoxPlugin.FixModifierIcons);
        DrawToggleRow(ToolBoxLoc.Get("fix_shop_title"), ToolBoxLoc.Get("fix_shop_desc"), ToolBoxPlugin.FixShopDisplay);
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(_sectionStyle);
        GUILayout.Label(ToolBoxLoc.Get("sec_help"), _headerStyle);
        GUILayout.Space(4f);
        GUILayout.Label(ToolBoxLoc.Format("help_1", ToolBoxLoc.FormatKeyCode(ToolBoxPlugin.PanelToggleKey.Value)), _dimLabelStyle);
        GUILayout.Label(ToolBoxLoc.Format("help_2", ToolBoxLoc.FormatKeyCode(ToolBoxPlugin.AutoToggleKey.Value)), _dimLabelStyle);
        GUILayout.Label(ToolBoxLoc.Get("help_3"), _dimLabelStyle);
        GUILayout.EndVertical();
    }

    private void DrawLanguageSelectorRow()
    {
        PluginLanguage current = ToolBoxPlugin.UiLanguage.Value;
        int idx = Array.IndexOf(PluginLanguageOptions, current);
        if (idx < 0)
        {
            idx = 0;
        }

        GUILayout.BeginHorizontal();
        GUILayout.Label(ToolBoxLoc.Get("lang_label"), _labelStyle, GUILayout.Width(84f));
        if (GUILayout.Button("<", _buttonStyle, GUILayout.Width(28f), GUILayout.Height(24f)))
        {
            idx = (idx - 1 + PluginLanguageOptions.Length) % PluginLanguageOptions.Length;
            ToolBoxPlugin.UiLanguage.Value = PluginLanguageOptions[idx];
        }
        GUILayout.Label(ToolBoxLoc.FormatPluginLanguage(PluginLanguageOptions[idx]), _valueStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button(">", _buttonStyle, GUILayout.Width(28f), GUILayout.Height(24f)))
        {
            idx = (idx + 1) % PluginLanguageOptions.Length;
            ToolBoxPlugin.UiLanguage.Value = PluginLanguageOptions[idx];
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(
            ToolBoxLoc.Format("lang_desc", ToolBoxLoc.FormatResolvedLanguage(ToolBoxLoc.Current)),
            _dimLabelStyle);
        GUILayout.Space(4f);
    }

    private void DrawToggleRow(string title, string desc, ConfigEntry<bool> entry)
    {
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical();
        GUILayout.Label(title, _labelStyle);
        if (!string.IsNullOrEmpty(desc))
        {
            GUILayout.Label(desc, _dimLabelStyle);
        }
        GUILayout.EndVertical();
        GUILayout.FlexibleSpace();
        bool current = entry.Value;
        GUIStyle style = current ? _toggleOnStyle : _toggleOffStyle;
        if (GUILayout.Button(ToolBoxLoc.Get(current ? "btn_on" : "btn_off"), style, GUILayout.Width(74f), GUILayout.Height(26f)))
        {
            entry.Value = !current;
        }
        GUILayout.EndHorizontal();
        GUILayout.Space(5f);
    }

    private void DrawFloatSliderRow(
        string title,
        string desc,
        ConfigEntry<float> entry,
        float min,
        float max,
        string format,
        float defaultValue,
        float roundPrecision = 10f)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(title, _labelStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label(entry.Value.ToString(format), _valueStyle, GUILayout.Width(76f));
        if (GUILayout.Button(ToolBoxLoc.Get("btn_reset"), _buttonStyle, GUILayout.Width(50f), GUILayout.Height(20f)))
        {
            entry.Value = defaultValue;
        }
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(desc))
        {
            GUILayout.Label(desc, _dimLabelStyle);
        }

        float next = GUILayout.HorizontalSlider(entry.Value, min, max);
        float rounded = Mathf.Round(next * roundPrecision) / roundPrecision;
        if (!Mathf.Approximately(rounded, entry.Value))
        {
            entry.Value = Mathf.Clamp(rounded, min, max);
        }
        GUILayout.Space(6f);
    }

    private void DrawIntSliderRow(
        string title,
        string desc,
        ConfigEntry<int> entry,
        int min,
        int max,
        Func<int, string> formatter,
        int defaultValue)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(title, _labelStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label(formatter(entry.Value), _valueStyle, GUILayout.Width(96f));
        if (GUILayout.Button(ToolBoxLoc.Get("btn_reset"), _buttonStyle, GUILayout.Width(50f), GUILayout.Height(20f)))
        {
            entry.Value = defaultValue;
        }
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(desc))
        {
            GUILayout.Label(desc, _dimLabelStyle);
        }

        int next = Mathf.RoundToInt(GUILayout.HorizontalSlider(entry.Value, min, max));
        if (next != entry.Value)
        {
            entry.Value = Mathf.Clamp(next, min, max);
        }
        GUILayout.Space(6f);
    }

    private void DrawLuckyCharmSelectorRow()
    {
        bool charmOn = ToolBoxPlugin.AutoSelectLuckyCharm.Value;
        LuckyCharmOption current = ToolBoxPlugin.LuckyCharmChoice.Value;
        int idx = Array.IndexOf(LuckyCharmOptions, current);
        if (idx < 0)
        {
            idx = 0;
        }

        GUILayout.Label(ToolBoxLoc.Get("charm_toggle_title"), _labelStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(ToolBoxLoc.Get("btn_disable"), !charmOn ? _toggleOffStyle : _buttonStyle, GUILayout.Width(62f), GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectLuckyCharm.Value = false;
        }
        if (GUILayout.Button("<", _buttonStyle, GUILayout.Width(28f), GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectLuckyCharm.Value = true;
            idx = (idx - 1 + LuckyCharmOptions.Length) % LuckyCharmOptions.Length;
            ToolBoxPlugin.LuckyCharmChoice.Value = LuckyCharmOptions[idx];
        }
        if (GUILayout.Button(ToolBoxLoc.FormatLuckyCharm(LuckyCharmOptions[idx]), charmOn ? _tabActiveStyle : _buttonStyle, GUILayout.Height(25f), GUILayout.ExpandWidth(true)))
        {
            ToolBoxPlugin.AutoSelectLuckyCharm.Value = true;
        }
        if (GUILayout.Button(">", _buttonStyle, GUILayout.Width(28f), GUILayout.Height(25f)))
        {
            ToolBoxPlugin.AutoSelectLuckyCharm.Value = true;
            idx = (idx + 1) % LuckyCharmOptions.Length;
            ToolBoxPlugin.LuckyCharmChoice.Value = LuckyCharmOptions[idx];
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(ToolBoxLoc.Get(charmOn ? "charm_pref_desc" : "charm_off_desc"), _dimLabelStyle);
        GUILayout.Space(6f);
    }

    private void DrawKeybindRow(string title, ConfigEntry<KeyCode> entry)
    {
        bool listening = _rebindingEntry == entry;
        GUILayout.BeginHorizontal();
        GUILayout.Label(title, _labelStyle);
        GUILayout.FlexibleSpace();
        string btnText = listening ? ToolBoxLoc.Get("key_listening") : ToolBoxLoc.FormatKeyCode(entry.Value);
        GUIStyle style = listening ? _tabActiveStyle : _buttonStyle;
        if (GUILayout.Button(btnText, style, GUILayout.Width(145f), GUILayout.Height(24f)))
        {
            _rebindingEntry = listening ? null : entry;
        }
        if (GUILayout.Button(ToolBoxLoc.Get("btn_clear"), _buttonStyle, GUILayout.Width(52f), GUILayout.Height(24f)))
        {
            entry.Value = KeyCode.None;
            if (listening)
            {
                _rebindingEntry = null;
            }
        }
        GUILayout.EndHorizontal();
        GUILayout.Space(4f);
    }

    private void ResetAllDefaults()
    {
        ToolBoxPlugin.AutoEnabled.Value = (bool)ToolBoxPlugin.AutoEnabled.DefaultValue;
        ToolBoxPlugin.AutoToggleKey.Value = (KeyCode)ToolBoxPlugin.AutoToggleKey.DefaultValue;
        ToolBoxPlugin.PanelToggleKey.Value = (KeyCode)ToolBoxPlugin.PanelToggleKey.DefaultValue;
        ToolBoxPlugin.ShowHud.Value = (bool)ToolBoxPlugin.ShowHud.DefaultValue;
        ToolBoxPlugin.RunInBackground.Value = (bool)ToolBoxPlugin.RunInBackground.DefaultValue;
        ToolBoxPlugin.BlockManualInput.Value = (bool)ToolBoxPlugin.BlockManualInput.DefaultValue;
        ToolBoxPlugin.ForcePerfect.Value = (bool)ToolBoxPlugin.ForcePerfect.DefaultValue;
        ToolBoxPlugin.TimingOffsetMs.Value = (float)ToolBoxPlugin.TimingOffsetMs.DefaultValue;
        ToolBoxPlugin.PlayHitSound.Value = (bool)ToolBoxPlugin.PlayHitSound.DefaultValue;
        ToolBoxPlugin.TriggerVisuals.Value = (bool)ToolBoxPlugin.TriggerVisuals.DefaultValue;
        ToolBoxPlugin.HoldTimeout.Value = (float)ToolBoxPlugin.HoldTimeout.DefaultValue;
        ToolBoxPlugin.HoldBonusHits.Value = (int)ToolBoxPlugin.HoldBonusHits.DefaultValue;
        ToolBoxPlugin.AutoSelectCard.Value = (bool)ToolBoxPlugin.AutoSelectCard.DefaultValue;
        ToolBoxPlugin.AutoSelectCardMode.Value = (CardSelectMode)ToolBoxPlugin.AutoSelectCardMode.DefaultValue;
        ToolBoxPlugin.AutoSelectCardDelay.Value = (float)ToolBoxPlugin.AutoSelectCardDelay.DefaultValue;
        ToolBoxPlugin.AutoSelectLuckyCharm.Value = (bool)ToolBoxPlugin.AutoSelectLuckyCharm.DefaultValue;
        ToolBoxPlugin.LuckyCharmChoice.Value = (LuckyCharmOption)ToolBoxPlugin.LuckyCharmChoice.DefaultValue;
        ToolBoxPlugin.AutoSelectPosition.Value = (bool)ToolBoxPlugin.AutoSelectPosition.DefaultValue;
        ToolBoxPlugin.FufuPositionChoice.Value = (FufuPositionMode)ToolBoxPlugin.FufuPositionChoice.DefaultValue;
        ToolBoxPlugin.AutoStartSong.Value = (bool)ToolBoxPlugin.AutoStartSong.DefaultValue;
        ToolBoxPlugin.AutoStartSongDelay.Value = (float)ToolBoxPlugin.AutoStartSongDelay.DefaultValue;
        ToolBoxPlugin.AutoEndurance.Value = (bool)ToolBoxPlugin.AutoEndurance.DefaultValue;
        ToolBoxPlugin.AutoEnduranceDelay.Value = (float)ToolBoxPlugin.AutoEnduranceDelay.DefaultValue;
        ToolBoxPlugin.AutoSamga2MiniGame.Value = (bool)ToolBoxPlugin.AutoSamga2MiniGame.DefaultValue;
        ToolBoxPlugin.Samga2ThrustCycles.Value = (int)ToolBoxPlugin.Samga2ThrustCycles.DefaultValue;
        ToolBoxPlugin.AutoEran.Value = (bool)ToolBoxPlugin.AutoEran.DefaultValue;
        ToolBoxPlugin.EranRoute.Value = (EranRouteMode)ToolBoxPlugin.EranRoute.DefaultValue;
        ToolBoxPlugin.AutoYuMei.Value = (bool)ToolBoxPlugin.AutoYuMei.DefaultValue;
        ToolBoxPlugin.AutoSamga3Route.Value = (bool)ToolBoxPlugin.AutoSamga3Route.DefaultValue;
        ToolBoxPlugin.Samga3Route.Value = (Samga3RouteMode)ToolBoxPlugin.Samga3Route.DefaultValue;
        ToolBoxPlugin.FixModifierIcons.Value = (bool)ToolBoxPlugin.FixModifierIcons.DefaultValue;
        ToolBoxPlugin.FixShopDisplay.Value = (bool)ToolBoxPlugin.FixShopDisplay.DefaultValue;
        ToolBoxPlugin.GoldEnabled.Value = (bool)ToolBoxPlugin.GoldEnabled.DefaultValue;
        ToolBoxPlugin.GoldAmount.Value = (int)ToolBoxPlugin.GoldAmount.DefaultValue;
        ToolBoxPlugin.SprintEnabled.Value = (bool)ToolBoxPlugin.SprintEnabled.DefaultValue;
        ToolBoxPlugin.SprintKey.Value = (KeyCode)ToolBoxPlugin.SprintKey.DefaultValue;
        ToolBoxPlugin.CameraSpeed.Value = (float)ToolBoxPlugin.CameraSpeed.DefaultValue;
        ToolBoxPlugin.SpeedMultiplier.Value = (float)ToolBoxPlugin.SpeedMultiplier.DefaultValue;
        ToolBoxPlugin.HauntedGodMode.Value = (bool)ToolBoxPlugin.HauntedGodMode.DefaultValue;
        ToolBoxPlugin.UiLanguage.Value = (PluginLanguage)ToolBoxPlugin.UiLanguage.DefaultValue;
        ToolBoxPlugin.BannedModifiers.Value = (string)ToolBoxPlugin.BannedModifiers.DefaultValue;
        ModBanManager.EnsureSynced();
        ToolBoxPlugin.Instance?.Config.Save();
    }

    private void SetStatus(string msg)
    {
        _statusMsg = msg;
        _statusMsgUntil = Time.unscaledTime + 2.5f;
    }

    private void EnsureWindowInBounds()
    {
        float maxW = Mathf.Min(460f, Mathf.Max(320f, Screen.width - 24f));
        float maxH = Mathf.Min(595f, Mathf.Max(340f, Screen.height - 24f));
        _windowRect.width = maxW;
        _windowRect.height = maxH;

        if (!_windowInitialized)
        {
            _windowRect.x = Mathf.Clamp((Screen.width - maxW) * 0.5f, 12f, Mathf.Max(12f, Screen.width - maxW - 12f));
            _windowRect.y = Mathf.Clamp((Screen.height - maxH) * 0.5f, 12f, Mathf.Max(12f, Screen.height - maxH - 12f));
            _windowInitialized = true;
            return;
        }

        _windowRect.x = Mathf.Clamp(_windowRect.x, 8f, Mathf.Max(8f, Screen.width - _windowRect.width - 8f));
        _windowRect.y = Mathf.Clamp(_windowRect.y, 8f, Mathf.Max(8f, Screen.height - _windowRect.height - 8f));
    }

    private void EnsureStyles()
    {
        if (_stylesReady)
        {
            return;
        }

        _texWindowBg = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.94f));
        _texSectionBg = MakeSolidTexture(new Color(0.13f, 0.16f, 0.22f, 0.92f));
        _texBtnNormal = MakeSolidTexture(new Color(0.20f, 0.25f, 0.34f, 0.95f));
        _texBtnHover = MakeSolidTexture(new Color(0.27f, 0.33f, 0.45f, 0.98f));
        _texBtnActive = MakeSolidTexture(new Color(0.16f, 0.20f, 0.28f, 1f));
        _texTabActive = MakeSolidTexture(new Color(0.20f, 0.46f, 0.78f, 0.98f));
        _texOnBg = MakeSolidTexture(new Color(0.15f, 0.56f, 0.32f, 0.98f));
        _texOffBg = MakeSolidTexture(new Color(0.55f, 0.18f, 0.18f, 0.95f));
        _texHudOn = MakeSolidTexture(new Color(0.08f, 0.34f, 0.18f, 0.78f));
        _texHudOff = MakeSolidTexture(new Color(0.38f, 0.11f, 0.11f, 0.78f));
        _texInputBg = MakeSolidTexture(new Color(0.06f, 0.08f, 0.11f, 0.98f));

        _windowStyle = new GUIStyle(GUI.skin.window)
        {
            padding = new RectOffset(12, 12, 10, 10),
            border = new RectOffset(4, 4, 4, 4)
        };
        _windowStyle.normal.background = _texWindowBg;
        _windowStyle.onNormal.background = _texWindowBg;

        _sectionStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(10, 10, 8, 8),
            margin = new RectOffset(0, 0, 2, 2)
        };
        _sectionStyle.normal.background = _texSectionBg;

        _headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        _headerStyle.normal.textColor = new Color(0.95f, 0.97f, 1f, 1f);

        _labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft
        };
        _labelStyle.normal.textColor = new Color(0.92f, 0.94f, 0.98f, 1f);

        _dimLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft
        };
        _dimLabelStyle.normal.textColor = new Color(0.68f, 0.74f, 0.84f, 1f);

        _valueStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };
        _valueStyle.normal.textColor = new Color(0.55f, 0.86f, 1f, 1f);

        _buttonStyle = MakeButtonStyle(_texBtnNormal, _texBtnHover, _texBtnActive, Color.white, 12);
        _tabStyle = MakeButtonStyle(_texBtnNormal, _texBtnHover, _texBtnActive, new Color(0.85f, 0.90f, 0.96f, 1f), 13);
        _tabActiveStyle = MakeButtonStyle(_texTabActive, _texTabActive, _texTabActive, Color.white, 13, FontStyle.Bold);
        _toggleOnStyle = MakeButtonStyle(_texOnBg, _texOnBg, _texOnBg, Color.white, 12, FontStyle.Bold);
        _toggleOffStyle = MakeButtonStyle(_texOffBg, _texOffBg, _texOffBg, Color.white, 12, FontStyle.Bold);
        _closeBtnStyle = MakeButtonStyle(_texOffBg, _texBtnHover, _texOffBg, Color.white, 14, FontStyle.Bold);

        _inputStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(6, 6, 3, 3)
        };
        _inputStyle.normal.background = _texInputBg;
        _inputStyle.focused.background = _texInputBg;
        _inputStyle.normal.textColor = Color.white;
        _inputStyle.focused.textColor = Color.white;

        _hudStyle = new GUIStyle(GUI.skin.button)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(8, 8, 3, 3)
        };

        _stylesReady = true;
    }

    private static GUIStyle MakeButtonStyle(
        Texture2D normal,
        Texture2D hover,
        Texture2D active,
        Color textColor,
        int fontSize,
        FontStyle fontStyle = FontStyle.Normal)
    {
        GUIStyle style = new GUIStyle(GUI.skin.button)
        {
            fontSize = fontSize,
            fontStyle = fontStyle,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(6, 6, 3, 3)
        };
        style.normal.background = normal;
        style.hover.background = hover;
        style.active.background = active;
        style.normal.textColor = textColor;
        style.hover.textColor = Color.white;
        style.active.textColor = Color.white;
        return style;
    }

    private static Texture2D MakeSolidTexture(Color color)
    {
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, color);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    internal void Dispose()
    {
        DestroyTex(ref _texWindowBg);
        DestroyTex(ref _texSectionBg);
        DestroyTex(ref _texBtnNormal);
        DestroyTex(ref _texBtnHover);
        DestroyTex(ref _texBtnActive);
        DestroyTex(ref _texTabActive);
        DestroyTex(ref _texOnBg);
        DestroyTex(ref _texOffBg);
        DestroyTex(ref _texHudOn);
        DestroyTex(ref _texHudOff);
        DestroyTex(ref _texInputBg);
        _stylesReady = false;
    }

    private static void DestroyTex(ref Texture2D tex)
    {
        if (tex != null)
        {
            UnityEngine.Object.Destroy(tex);
            tex = null;
        }
    }
}
