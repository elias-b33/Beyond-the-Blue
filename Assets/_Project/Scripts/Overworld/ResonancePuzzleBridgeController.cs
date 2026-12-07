using System.Collections.Generic;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Gacha;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEngine;

namespace BeyondTheBlue.Overworld
{
    /// <summary>
    /// Coordinates the 3-Pylon Celestial Resonance puzzle that manifests the luminous Golden Meridian Sky-Bridge
    /// and unseals the Luxurious Meridian Relic Chest in the Whispering Blossom Garden.
    /// Dedicated file guarantees a permanent Unity MonoScript GUID across scene reloads and standalone builds.
    /// </summary>
    public class ResonancePuzzleBridgeController : MonoBehaviour
    {
        [SerializeField] private List<OverworldInteractable> pylons = new List<OverworldInteractable>();
        [SerializeField] private GameObject skyBridgeRoot;
        [SerializeField] private OverworldInteractable rewardChest;

        private static readonly Color ColBridgeCyan = new Color(0.30f, 0.88f, 1.00f, 1f);
        private static readonly Color ColBridgeGold = new Color(1.00f, 0.80f, 0.22f, 1f);

        public int ActivatedCount { get; private set; }
        public int TotalCount => pylons != null ? pylons.Count : 0;
        public bool IsSolved { get; private set; }

        public void Configure(List<OverworldInteractable> pylonList, GameObject bridgeRoot, OverworldInteractable chest)
        {
            pylons = pylonList != null ? new List<OverworldInteractable>(pylonList) : new List<OverworldInteractable>();
            skyBridgeRoot = bridgeRoot;
            rewardChest = chest;

            for (int i = 0; i < pylons.Count; i++)
            {
                if (pylons[i] != null)
                    pylons[i].PuzzleController = this;
            }

            if (skyBridgeRoot != null)
                skyBridgeRoot.SetActive(IsSolved);
        }

        public void InitializeFromSave(PlayerSaveData save)
        {
            int litCount = 0;
            if (pylons != null)
            {
                for (int i = 0; i < pylons.Count; i++)
                {
                    OverworldInteractable p = pylons[i];
                    if (p == null) continue;
                    p.PuzzleController = this;
                    bool isLit = p.IsConsumed ||
                                 (save != null && save.ActivatedPylonIds != null &&
                                  !string.IsNullOrEmpty(p.InteractableId) &&
                                  save.ActivatedPylonIds.Contains(p.InteractableId));
                    if (isLit) litCount++;
                }
            }

            ActivatedCount = litCount;
            IsSolved = (save != null && save.SkyBridgeUnlocked) || (TotalCount > 0 && ActivatedCount >= TotalCount);

            if (skyBridgeRoot != null)
                skyBridgeRoot.SetActive(IsSolved);

            if (IsSolved && rewardChest != null)
                rewardChest.UnlockFromPuzzle();
        }

        public void NotifyPylonActivated(
            OverworldInteractable pylon,
            SkyHubController hub,
            OverworldHudController hud,
            CombatVfxController vfx,
            CombatAudioService audio)
        {
            int litCount = 0;
            if (pylons != null)
            {
                for (int i = 0; i < pylons.Count; i++)
                {
                    if (pylons[i] != null && pylons[i].IsConsumed)
                        litCount++;
                }
            }

            ActivatedCount = litCount;

            if (!IsSolved && TotalCount > 0 && ActivatedCount >= TotalCount)
            {
                IsSolved = true;

                if (hub != null && hub.SaveData != null)
                {
                    hub.SaveData.SkyBridgeUnlocked = true;
                    hub.SaveProgress();
                }

                if (skyBridgeRoot != null)
                {
                    skyBridgeRoot.SetActive(true);
                    vfx?.SpawnDecreeHalo(skyBridgeRoot.transform.position, ColBridgeCyan, 1.15f);
                    vfx?.SpawnVeilShatter(skyBridgeRoot.transform.position);
                }

                if (rewardChest != null)
                {
                    rewardChest.UnlockFromPuzzle();
                    vfx?.SpawnSupportPulse(rewardChest.transform.position, ColBridgeGold);
                }

                audio?.PlayPullReveal5Star();
                hud?.ShowToast(
                    "RESONANCE SKY-BRIDGE MANIFESTED!",
                    "All 3 Pylons attuned  •  Luxurious Chest unsealed!",
                    ColBridgeGold,
                    4.0f);
                hud?.RefreshHudState();
            }
            else if (!IsSolved)
            {
                int remaining = Mathf.Max(0, TotalCount - ActivatedCount);
                hud?.ShowToast(
                    $"RESONANCE PYLON ATTUNED ({ActivatedCount}/{TotalCount})",
                    $"Attune {remaining} more {(remaining == 1 ? "Pylon" : "Pylons")} to manifest the Sky-Bridge",
                    ColBridgeCyan,
                    3.0f);
            }
        }

        public void SetEditorPreviewSolved(bool solved)
        {
            IsSolved = solved;
            if (pylons != null)
            {
                for (int i = 0; i < pylons.Count; i++)
                {
                    if (pylons[i] != null)
                        pylons[i].SetEditorPreviewActivated(solved);
                }
                ActivatedCount = solved ? pylons.Count : 0;
            }
            else
            {
                ActivatedCount = 0;
            }

            if (skyBridgeRoot != null)
                skyBridgeRoot.SetActive(solved);

            if (rewardChest != null && solved)
                rewardChest.UnlockFromPuzzle();
        }
    }
}
