using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpunkStockToolBox;

[HarmonyPatch(typeof(HauntedCharacter))]
internal static class HauntedGodModePatch
{
    private static HauntedCharacter _activeCharacter;

    internal static bool IsInHauntedHall => _activeCharacter != null;

    internal static void ResetState()
    {
        _activeCharacter = null;
    }

    [HarmonyPrefix]
    [HarmonyPatch("OnTriggerEnter2D")]
    private static bool OnTriggerEnter2DPrefix(Collider2D other)
    {
        if (!ToolBoxPlugin.HauntedGodMode.Value || other == null)
        {
            return true;
        }

        string tag = other.tag;
        if (tag == "Doom" || tag == "Needle" || tag == "Mine")
        {
            return false;
        }

        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch("GameOver")]
    private static bool GameOverPrefix()
    {
        return !ToolBoxPlugin.HauntedGodMode.Value;
    }

    [HarmonyPostfix]
    [HarmonyPatch("Update")]
    private static void UpdatePostfix(
        HauntedCharacter __instance,
        CharacterMovement ___movement,
        TentacleMovement ___tentacle,
        SlimeMovement ___slime)
    {
        _activeCharacter = __instance;

        if (!ToolBoxPlugin.HauntedGodMode.Value)
        {
            return;
        }

        bool trapped = false;
        if (___tentacle != null && ___tentacle.enabled)
        {
            ___tentacle.enabled = false;
            trapped = true;
        }

        if (___slime != null && ___slime.enabled)
        {
            ___slime.enabled = false;
            trapped = true;
        }

        if (trapped && ___movement != null)
        {
            ___movement.enabled = true;
        }
    }
}

[HarmonyPatch(typeof(MonsterAI))]
internal static class HauntedMonsterPatch
{
    private static readonly Action<MonsterAI> RollWaypointAction = CreateRollWaypointDelegate();

    private static Action<MonsterAI> CreateRollWaypointDelegate()
    {
        MethodInfo mi = AccessTools.Method(typeof(MonsterAI), "RollWaypoint");
        if (mi == null)
        {
            return null;
        }

        try
        {
            return (Action<MonsterAI>)Delegate.CreateDelegate(typeof(Action<MonsterAI>), mi);
        }
        catch
        {
            return null;
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch("Update")]
    private static void UpdatePrefix(MonsterAI __instance)
    {
        if (!ToolBoxPlugin.HauntedGodMode.Value || __instance == null)
        {
            return;
        }

        if (__instance.pathingState == "Search" || __instance.pathingState == "Chase")
        {
            __instance.pathingState = "Patrol";
            if (__instance.yuSong != null)
            {
                __instance.yuSong.pitch = 1f;
            }

            if (__instance.colorFader != null)
            {
                __instance.colorFader.color = new Color(1f, 1f, 0f, 0f);
            }

            if (__instance.pathingDest != null && __instance.pathingDest.Length > 0)
            {
                RollWaypointAction?.Invoke(__instance);
            }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch("Patrolling")]
    private static void PatrollingPostfix(MonsterAI __instance)
    {
        if (!ToolBoxPlugin.HauntedGodMode.Value || __instance == null)
        {
            return;
        }

        if (__instance.pathingState == "Search")
        {
            __instance.pathingState = "Patrol";
        }
    }
}
