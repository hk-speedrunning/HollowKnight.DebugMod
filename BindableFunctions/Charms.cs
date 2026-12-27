using DebugMod.Helpers;
using DebugMod.Keybinds;
using HutongGames.PlayMaker.Actions;
using JetBrains.Annotations;
using System;

namespace DebugMod;

public static partial class BindableFunctions
{
    [PublicAPI]
    public static event Action OnGiveAllCharms;
    [PublicAPI]
    public static event Action OnRemoveAllCharms;

    internal static bool EquipAnywhere;

    [BindableMethod(name = "CHARMS_GIVEALLCHARMS", category = "CATEGORY_CHARMS")]
    public static void GiveAllCharms() // TODO: Switch to Toggle All Charms
    {
        for (int id = 1; id <= 40; id++)
        {
            PlayerData.instance.SetBool($"gotCharm_{id}", true);
        }
        SetCharmState(23, CharmStateUnbreakable);
        SetCharmState(24, CharmStateUnbreakable);
        SetCharmState(25, CharmStateUnbreakable);
        SetCharmState(36, RoyalCharmStateVoidHeart);
        SetCharmState(40, GrimmchildStateCarefreeMelody);

        PlayerData.instance.SetInt(nameof(PlayerData.charmSlots), 11);  // TODO: version dependent

        PlayerData.instance.CountCharms();
        PlayerData.instance.SetBool(nameof(PlayerData.hasCharm), true);

        DebugMod.LogConsole("Giving player all charms");

        OnGiveAllCharms?.Invoke();
    }

    [BindableMethod(name = "CHARMS_OVERCHARMED", category = "CATEGORY_CHARMS")]
    public static void ToggleOvercharmed()
    {
        PlayerData.instance.canOvercharm = true;
        PlayerData.instance.overcharmed = !PlayerData.instance.overcharmed;

        PlayMakerFSM.BroadcastEvent("CHARM INDICATOR CHECK");
        PlayMakerFSM.BroadcastEvent("CHARM EQUIP CHECK");

        DebugMod.LogConsole($"Overcharm {(PlayerData.instance.overcharmed ? "enabled" : "disabled")}");
    }

    [BindableMethod(name = "CHARMS_EQUIPANYWHERE", category = "CATEGORY_CHARMS")]
    public static void ToggleEquipAnywhere()
    {
        var fsm = GameCameras.instance.hudCamera.transform.Find("Inventory/Charms").gameObject.LocateMyFSM("UI Charms");
        if (!fsm)
        {
            DebugMod.LogConsole("Failed to toggle equip anywhere; no FSM found");
            return;
        }

        EquipAnywhere = !EquipAnywhere;

        // Prevent bench & binding reminder on main UI
        foreach (var act in fsm.GetState("Deactivate UI").Actions)
        {
            if (act is PlayerDataBoolTest { boolName.value: "atBench" } || act.GetType().Name == "GGCheckBoundCharms")
                act.Enabled = !EquipAnywhere;
        }

        // Prevent bench reminder on top UI
        foreach (var act in fsm.GetState("Set Current Item Num").Actions)
        {
            if (act is PlayerDataBoolTest { boolName.value: "atBench" })
                act.Enabled = !EquipAnywhere;

        }

        DebugMod.LogConsole($"Equip Anywhere {(EquipAnywhere ? "enabled" : "disabled")}");
    }

    internal static void ToggleCharm(int id)
    {
        PlayerData pd = PlayerData.instance;
        if (!pd.GetBool($"gotCharm_{id}"))
        {
            pd.SetBool($"gotCharm_{id}", true);
        }
        else
        {
            pd.SetBool($"gotCharm_{id}", false);
            if (pd.GetBool($"equippedCharm_{id}"))
            {
                pd.SetBool($"equippedCharm_{id}", false);
                pd.UnequipCharm(id);
                UpdateEquippedCharms();
            }
        }
        pd.CountCharms();
        pd.SetBool(nameof(PlayerData.hasCharm), pd.charmsOwned > 0);
    }

    private const int CharmStateBroken = 1;
    private const int CharmStateUnbreakable = 2;
    private const int RoyalCharmStateKingsoul = 3;
    private const int RoyalCharmStateVoidHeart = 4;
    private const int GrimmchildStateCarefreeMelody = 4;

    private const int VoidHeartCost = 0;
    private const int KingsoulCost = 5;
    private const int CarefreeMelodyCost = 3;
    private const int GrimmchildCost = 2;

    internal static int GetCharmState(int id)
    {
        PlayerData pd = PlayerData.instance;
        return id switch
        {
            23 => pd.fragileHealth_unbreakable ? CharmStateUnbreakable : pd.brokenCharm_23 ? CharmStateBroken : 0,
            24 => pd.fragileGreed_unbreakable ? CharmStateUnbreakable : pd.brokenCharm_24 ? CharmStateBroken : 0,
            25 => pd.fragileStrength_unbreakable ? CharmStateUnbreakable : pd.brokenCharm_25 ? CharmStateBroken : 0,
            36 => pd.royalCharmState,
            40 => pd.grimmChildLevel - 1,
            _ => 0,
        };
    }

    private static void SetCharmState(int id, int state)
    {
        PlayerData pd = PlayerData.instance;
        switch (id)
        {
            case 23:
                pd.SetBool(nameof(PlayerData.brokenCharm_23), state == CharmStateBroken);
                pd.SetBool(nameof(PlayerData.fragileHealth_unbreakable), state == CharmStateUnbreakable);
                break;
            case 24:
                pd.SetBool(nameof(PlayerData.brokenCharm_24), state == CharmStateBroken);
                pd.SetBool(nameof(PlayerData.fragileGreed_unbreakable), state == CharmStateUnbreakable);
                break;
            case 25:
                pd.SetBool(nameof(PlayerData.brokenCharm_25), state == CharmStateBroken);
                pd.SetBool(nameof(PlayerData.fragileStrength_unbreakable), state == CharmStateUnbreakable);
                break;
            case 36:
                pd.SetInt(nameof(PlayerData.royalCharmState), state);
                pd.SetInt(nameof(PlayerData.charmCost_36), state == RoyalCharmStateVoidHeart ? VoidHeartCost : KingsoulCost);
                pd.SetBool(nameof(PlayerData.gotShadeCharm), state == RoyalCharmStateVoidHeart);
                break;
            case 40:
                pd.SetInt(nameof(PlayerData.grimmChildLevel), state + 1);
                pd.SetInt(nameof(PlayerData.charmCost_40), state == GrimmchildStateCarefreeMelody ? CarefreeMelodyCost : GrimmchildCost);
                pd.SetBool(nameof(PlayerData.destroyedNightmareLantern), state == GrimmchildStateCarefreeMelody);
                // TODO: orig kills Grimmchild & runs a coroutine to force a re-check after a few frames.
                // It may be worth delaying all UpdateEquippedCharms() calls by a few frames to ensure
                // equip state settles.
                break;
        }

        if (pd.GetBool($"equippedCharm_{id}"))
        {
            if (id is 23 or 24 or 25 && state == CharmStateBroken)
            {
                pd.SetBool($"equippedCharm_{id}", false);
                pd.UnequipCharm(id);
            }
            UpdateEquippedCharms();
        }
    }

    internal static void CycleCharm(int id, int stateCount)
    {
        // royalCharmState 0 never happens
        int firstState = id == 36 ? 1 : 0;

        int state = GetCharmState(id);
        if (!PlayerData.instance.GetBool($"gotCharm_{id}"))
        {
            ToggleCharm(id);
            SetCharmState(id, firstState);
        }
        else if (state < stateCount - 1)
        {
            SetCharmState(id, state + 1);
        }
        else
        {
            ToggleCharm(id);
            SetCharmState(id, 0);
        }
    }

    private static void UpdateEquippedCharms()
    {
        PlayerData.instance.CalculateNotchesUsed();
        HeroController.instance.CharmUpdate();
        PlayMakerFSM.BroadcastEvent("CHARM INDICATOR CHECK");
        PlayMakerFSM.BroadcastEvent("CHARM EQUIP CHECK");
    }
}