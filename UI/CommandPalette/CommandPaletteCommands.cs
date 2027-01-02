using DebugMod.Helpers;
using DebugMod.SaveStates;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace DebugMod.UI.CommandPalette;

public static class CommandPaletteCommands
{
    public static void Initialize()
    {
        CommandPaletteRegistry registry = DebugMod.CommandPaletteRegistry;

        foreach (var category in DebugMod.bindActions.Values.GroupBy(action => action.Category))
        {
            registry.RegisterSubmenu(
                () => Localization.Get(category.Key),
                () => category.Where(action => !action.IsHeld)
                    .Select(action => new CommandPaletteItem.ActionItem(action.LocalizeName, action.Invoke))
            );
        }

        registry.RegisterSubmenu(() => Localization.Get("COMMANDPALETTE_SAVESTATE_FILES"), FileSavestates);
        registry.RegisterSubmenu(() => Localization.Get("COMMANDPALETTE_WARP"), TeleportPoints);
    }

    #region Teleport

    private static readonly Lazy<Dictionary<string, List<string>>> scenesByArea =
        new(() => JsonUtil.Deserialize<Dictionary<string, List<string>>>("DebugMod.Resources.scenes_by_area.jsonc"));

    private static readonly string[] sceneBlacklist = [];

    // the dreamReturnScene usually set by the entrypoint's `Dream Enter` Control FSM, which acts as the return scene on death
    private static readonly Dictionary<string, string> dreamReturnScenes = new()
    {
        ["Dream_01_False_Knight"] = "Crossroads_10",
        ["Dream_02_Mage_Lord"] = "Ruins1_24",
        ["Dream_03_Infected_Knight"] = "Abyss_19",
        ["Dream_04_White_Defender"] = "Waterways_15",
        ["Dream_Backer_Shrine"] = "RestingGrounds_08",
        ["Dream_Guardian_Hegemol"] = "Deepnest_Spider_Town",
        ["Dream_Guardian_Lurien"] = "Ruins2_Watcher_Room",
        ["Dream_Guardian_Monomon"] = "Fungus3_archive_02",
        ["Dream_Mighty_Zote"] = "Room_Bretta_Basement",
        ["Grimm_Nightmare"] = "Grimm_Main_Tent",
        ["White_Palace_03_hub"] = "Abyss_05",
        ["White_Palace_11"] = "Abyss_05",
    };

    private static IEnumerable<CommandPaletteItem> TeleportPoints()
    {
        Dictionary<string, SceneTeleportMap.SceneInfo> teleportMap = SceneTeleportMap.GetTeleportMap();
        if (teleportMap == null) yield break;

        HashSet<string> uncategorizedScenes = [..teleportMap.Keys];

        foreach ((string area, List<string> scenes) in scenesByArea.Value)
        {
            List<string> toAdd = [.. scenes.Where(teleportMap.ContainsKey)];
            if (toAdd.Count == 0) continue;
            
            foreach (string scene in toAdd)
            {
                if (!uncategorizedScenes.Contains(scene)) { continue; }
                uncategorizedScenes.Remove(scene);
            }
            
            yield return new CommandPaletteItem.SubmenuItem(area, () => scenes.Select(scene =>
                new CommandPaletteItem.SubmenuItem(
                    scene,
                    () => teleportMap[scene].TransitionGates.OrderBy(g => g).Select(gate =>
                        new CommandPaletteItem.ActionItem(gate, () => GameManager.instance.StartCoroutine(Teleport(scene, gate)))),
                    searchChildren: false
                )));
        }
        
        foreach (string scene in sceneBlacklist) uncategorizedScenes.Remove(scene);
        uncategorizedScenes.RemoveWhere(scene => teleportMap[scene].TransitionGates.Count == 0);
        
        // When a DLC releases, accept any scenes we don't yet know about to remain searchable
        if (uncategorizedScenes.Count > 0)
        {
            uncategorizedScenes = [.. uncategorizedScenes.OrderBy(scene => scene)];
            
            DebugMod.LogDebug($"Uncategorized scenes found: [{string.Join(", ", uncategorizedScenes)}]"); 
            
            yield return new CommandPaletteItem.SubmenuItem("Uncategorized", () => uncategorizedScenes.Select(scene =>
                new CommandPaletteItem.SubmenuItem(
                    scene,
                    () => teleportMap[scene].TransitionGates.OrderBy(g => g).Select(gate =>
                        new CommandPaletteItem.ActionItem(gate, () => GameManager.instance.StartCoroutine(Teleport(scene, gate)))),
                    searchChildren: false
            )));
        }
    }

    private static IEnumerator Teleport(string scene, string gate)
    {
        if (UIManager.instance.uiState.ToString() == "PAUSED")
            yield return GameManager.instance.PauseGameToggle();
        HudHelper.CloseDialogue();
        
        SceneLoadInfo info = new()
        {
            SceneName = scene,
            EntryGateName = gate,
            PreventCameraFadeOut = true,
        };
        if (dreamReturnScenes.TryGetValue(scene, out string dreamReturnScene))
        {
            PlayerData.instance.dreamReturnScene = dreamReturnScene;
        }

#if !HK1315_OR_OLDER
        if (gate == "door_dreamEnter")
        {
            info.Visualization = GameManager.SceneLoadVisualizations.GodsAndGlory;

            PlayerData.instance.dreamReturnScene = "GG_Workshop";
            PlayerData.instance.bossReturnEntryGate = "left1"; // TODO: enter at the correct statue
        }
#endif
        if (gate == "elev_entrance")
        {
            PlayerData.instance.liftArrival = true;
        }

        SaveState.SaveStateGlitchFixes();

#if !HK1221_OR_OLDER
        info.EntryGateName = "dreamGate"; // skips the entry animation, works with inactive TransitionPoints
        GameManager.instance.BeginSceneTransition(info);

#if !HK1221_OR_OLDER
        GameManager.instance.sceneLoad.ActivationComplete += () =>
        {
            HeroController.instance.transform.position = TransitionSpawnPosition(info.SceneName, gate);
            // Without this, some locations like Dream_01_False_Knight/door1 make the player invisible and run a wakeup animation.
            DisableDreamEntry();
        };
#endif
    }

#if !HK1221_OR_OLDER
    private static void DisableDreamEntry()
    {
        foreach (PlayMakerFSM fsm in PlayMakerFSM.FsmList.Where(IsDreamEntry).ToList())
            fsm.enabled = false;
    }

    private static bool IsDreamEntry(PlayMakerFSM fsm) => fsm.FsmName == "Control" && fsm.gameObject.name is "Dream Entry" or "Dream Entry Grimm";

    private static Vector2 TransitionSpawnPosition(string scene, string gateName)
    {
        TransitionPoint gate = USceneManager.GetSceneByName(scene).GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<TransitionPoint>(true))
            .FirstOrDefault(tp => tp.name == gateName)
            ?? throw new InvalidOperationException($"No TransitionPoint {gateName} in {scene}");

        if (gate.GetGatePosition() == GlobalEnums.GatePosition.door)
        {
            return HeroController.instance.FindGroundPoint(gate.transform.position);
        }

        // every transition either has a respawnMarker or is a door
        return gate.respawnMarker.transform.position;
    }

    #endregion

    #region Savestates

    private static IEnumerable<CommandPaletteItem> FileSavestates()
    {
        foreach (SaveState state in SaveStateManager.AllSavestates)
        {
            SaveState snapshot = new() { data = state.data.DeepCopy() };
            yield return new CommandPaletteItem.ActionItem(state.ToString(), () =>
            {
                SaveStateManager.SetQuickState(snapshot);
                SaveStateManager.LoadState(SaveStateManager.GetQuickState());
            });
        }
    }

    #endregion
}
