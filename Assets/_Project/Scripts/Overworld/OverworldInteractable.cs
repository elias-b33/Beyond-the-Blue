using System;
using System.Collections.Generic;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEngine;

namespace BeyondTheBlue.Overworld
{
    public enum InteractableKind
    {
        WaypointBeacon = 0,
        TreasureChest = 1,
        BreakableAmphora = 2,
        ResonancePylon = 3,
        NpcDialogue = 4,
        BossChallenge = 5
    }

    public enum ChestTier
    {
        Common = 0,
        Bountiful = 1,
        Precious = 2,
        Luxurious = 3
    }

    /// <summary>
    /// Modular Overworld interactable supporting Fast-Travel Waypoint Beacons, 4-tier Treasure Chests,
    /// smashable Breakable Amphorae, Resonance Puzzle Pylons, NPC Story Dialogues, and Boss Challenge Anchors.
    /// Zero material leaks (uses MaterialPropertyBlock in EditMode and disposes owned PlayMode materials in OnDestroy).
    /// </summary>
    public class OverworldInteractable : MonoBehaviour
    {
        [Header("Identity & Interaction")]
        public string InteractableId = "interactable_default";
        public InteractableKind Kind = InteractableKind.TreasureChest;
        public ChestTier ChestRarity = ChestTier.Common;
        public string DisplayName = "Meridian Cache";
        public string ActionPrompt = "Open";
        public float InteractRadius = 2.8f;
        public Vector3 MarkerOffset = new Vector3(0f, 1.85f, 0f);
        public string ZoneName = "Starlight Colonnade Plaza";
        public Transform FastTravelSpawnPoint;

        [Header("Rewards")]
        public int GemReward = 160;
        public int TokenReward;

        [Header("Chest / Amphora / Beacon Visuals")]
        public Transform ChestLidPivot;
        public Renderer GlowAccentRenderer;
        public GameObject LockedSealVfx;
        public bool StartsLocked;
        public GameObject IntactVisualRoot;

        [Header("Resonance Pylon Puzzle")]
        public int PylonIndex;
        public GameObject PylonBeamEffect;
        public ResonancePuzzleBridgeController PuzzleController;

        [Header("NPC Dialogue")]
        public string NpcSpeakerId = "char_ren_vance";
        public string NpcTitle = "Sanctuary Guide";
        public Color NpcAccentColor = new Color(0.30f, 0.88f, 1.00f, 1f);
        public string[] DialogueLines = Array.Empty<string>();

        [Header("Boss Challenge")]
        public CharacterDefinitionSO BossDef;
        public int BossEncounterTier;

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color ColCyanActive = new Color(0.30f, 0.88f, 1.00f, 1f);
        private static readonly Color ColGoldActive = new Color(1.00f, 0.80f, 0.22f, 1f);
        private static readonly Color ColVioletSeal = new Color(0.76f, 0.48f, 1.00f, 1f);
        private static readonly Color ColDormant = new Color(0.36f, 0.44f, 0.56f, 1f);

        private Quaternion _lidClosedLocalRot = Quaternion.identity;
        private bool _hasCachedLidRot;
        private bool _isAnimatingLid;
        private float _lidAnimTimer;
        private Material _ownedGlowMat;
        private MaterialPropertyBlock _mpb;

        public bool IsConsumed { get; private set; }
        public bool IsLocked { get; private set; }
        public bool IsActivatedWaypoint { get; private set; }

        public bool CanInteract
        {
            get
            {
                if (!gameObject.activeInHierarchy) return false;
                switch (Kind)
                {
                    case InteractableKind.WaypointBeacon:
                    case InteractableKind.NpcDialogue:
                    case InteractableKind.BossChallenge:
                        return true;
                    case InteractableKind.TreasureChest:
                        return !IsConsumed && !IsLocked;
                    case InteractableKind.BreakableAmphora:
                    case InteractableKind.ResonancePylon:
                        return !IsConsumed;
                    default:
                        return !IsConsumed;
                }
            }
        }

        private void Awake()
        {
            CacheClosedLidRotation();
            IsLocked = StartsLocked;
        }

        private void OnDestroy()
        {
            if (_ownedGlowMat != null)
            {
                if (Application.isPlaying) Destroy(_ownedGlowMat);
                else DestroyImmediate(_ownedGlowMat);
                _ownedGlowMat = null;
            }
        }

        private void Update()
        {
            if (!_isAnimatingLid || ChestLidPivot == null) return;

            _lidAnimTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_lidAnimTimer / 0.42f);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);
            Quaternion openRot = _lidClosedLocalRot * Quaternion.Euler(-108f, 0f, 0f);
            ChestLidPivot.localRotation = Quaternion.Slerp(_lidClosedLocalRot, openRot, easeOut);

            if (t >= 1f)
                _isAnimatingLid = false;
        }

        private void CacheClosedLidRotation()
        {
            if (_hasCachedLidRot || ChestLidPivot == null) return;
            _lidClosedLocalRot = ChestLidPivot.localRotation;
            _hasCachedLidRot = true;
        }

        public void InitializeFromSave(PlayerSaveData save)
        {
            CacheClosedLidRotation();
            _isAnimatingLid = false;
            IsConsumed = false;
            IsActivatedWaypoint = false;
            IsLocked = StartsLocked;

            if (save != null && !string.IsNullOrEmpty(InteractableId))
            {
                switch (Kind)
                {
                    case InteractableKind.WaypointBeacon:
                        IsActivatedWaypoint = save.ActivatedWaypointIds != null && save.ActivatedWaypointIds.Contains(InteractableId);
                        break;
                    case InteractableKind.TreasureChest:
                        IsConsumed = save.OpenedChestIds != null && save.OpenedChestIds.Contains(InteractableId);
                        if (StartsLocked && save.SkyBridgeUnlocked)
                            IsLocked = false;
                        if (IsConsumed)
                            IsLocked = false;
                        break;
                    case InteractableKind.BreakableAmphora:
                        IsConsumed = save.OpenedChestIds != null && save.OpenedChestIds.Contains(InteractableId);
                        break;
                    case InteractableKind.ResonancePylon:
                        IsConsumed = save.ActivatedPylonIds != null && save.ActivatedPylonIds.Contains(InteractableId);
                        break;
                }
            }

            ApplyVisualState(snapImmediate: true);
        }

        public void Interact(
            OverworldExplorationController player,
            SkyHubController hub,
            OverworldHudController hud,
            CombatVfxController vfx,
            CombatAudioService audio)
        {
            switch (Kind)
            {
                case InteractableKind.WaypointBeacon:
                    HandleWaypointInteract(hub, hud, vfx, audio);
                    break;
                case InteractableKind.TreasureChest:
                    HandleChestInteract(hub, hud, vfx, audio);
                    break;
                case InteractableKind.BreakableAmphora:
                    ShatterInternal(hub, hud, vfx, audio);
                    break;
                case InteractableKind.ResonancePylon:
                    HandlePylonInteract(hub, hud, vfx, audio);
                    break;
                case InteractableKind.NpcDialogue:
                    HandleNpcInteract(hub, hud, audio);
                    break;
                case InteractableKind.BossChallenge:
                    HandleBossChallengeInteract(hub, vfx, audio);
                    break;
            }
        }

        public void Shatter(OverworldExplorationController player)
        {
            if (Kind != InteractableKind.BreakableAmphora || IsConsumed) return;

            SkyHubController hub = player != null ? player.HubService : FindAnyObjectByType<SkyHubController>();
            OverworldHudController hud = player != null ? player.HudService : FindAnyObjectByType<OverworldHudController>();
            CombatVfxController vfx = player != null ? player.VfxService : FindAnyObjectByType<CombatVfxController>();
            CombatAudioService audio = player != null ? player.AudioService : FindAnyObjectByType<CombatAudioService>();

            ShatterInternal(hub, hud, vfx, audio);
        }

        public void UnlockFromPuzzle()
        {
            IsLocked = false;
            ApplyVisualState(snapImmediate: true);
        }

        public void SetEditorPreviewActivated(bool active)
        {
            CacheClosedLidRotation();
            _isAnimatingLid = false;

            switch (Kind)
            {
                case InteractableKind.WaypointBeacon:
                    IsActivatedWaypoint = active;
                    break;
                case InteractableKind.TreasureChest:
                    IsConsumed = active;
                    IsLocked = !active && StartsLocked;
                    break;
                case InteractableKind.BreakableAmphora:
                case InteractableKind.ResonancePylon:
                    IsConsumed = active;
                    break;
            }

            ApplyVisualState(snapImmediate: true);
        }

        private void HandleWaypointInteract(SkyHubController hub, OverworldHudController hud, CombatVfxController vfx, CombatAudioService audio)
        {
            if (!IsActivatedWaypoint)
            {
                IsActivatedWaypoint = true;
                if (hub != null && hub.SaveData != null && !string.IsNullOrEmpty(InteractableId))
                {
                    if (hub.SaveData.ActivatedWaypointIds == null)
                        hub.SaveData.ActivatedWaypointIds = new List<string>();
                    if (!hub.SaveData.ActivatedWaypointIds.Contains(InteractableId))
                        hub.SaveData.ActivatedWaypointIds.Add(InteractableId);
                    hub.SaveProgress();
                }

                ApplyVisualState(snapImmediate: true);

                vfx?.SpawnDecreeHalo(transform.position, ColCyanActive, 0.88f);
                vfx?.SpawnSupportPulse(transform.position, ColCyanActive);
                audio?.PlayTemperCharge(2);
                audio?.PlaySupportChime();

                string title = $"WAYPOINT ATTUNED: {DisplayName.ToUpperInvariant()}";
                string sub = GemReward > 0
                    ? $"+{GemReward:N0} Gems  •  Fast-Travel Anchor Unlocked"
                    : "Fast-Travel Anchor Unlocked";

                if (hub != null && (GemReward > 0 || TokenReward > 0))
                    hub.AwardOverworldReward(GemReward, TokenReward, title, sub);
                else
                    hud?.ShowToast(title, sub, ColCyanActive, 3.2f);

                hud?.RefreshHudState();
            }
            else
            {
                audio?.PlayUiClick();
                hud?.ToggleFastTravelMap(true);
            }
        }

        private void HandleChestInteract(SkyHubController hub, OverworldHudController hud, CombatVfxController vfx, CombatAudioService audio)
        {
            if (IsConsumed) return;
            if (IsLocked)
            {
                audio?.PlayUiClick();
                hud?.ShowToast("RESONANCE SEAL ACTIVE", "Attune all 3 Resonance Pylons to unseal this treasure.", ColVioletSeal, 2.8f);
                return;
            }

            IsConsumed = true;
            if (hub != null && hub.SaveData != null && !string.IsNullOrEmpty(InteractableId))
            {
                if (hub.SaveData.OpenedChestIds == null)
                    hub.SaveData.OpenedChestIds = new List<string>();
                if (!hub.SaveData.OpenedChestIds.Contains(InteractableId))
                    hub.SaveData.OpenedChestIds.Add(InteractableId);
                hub.SaveProgress();
            }

            ApplyVisualState(snapImmediate: false);

            bool isHighTier = ChestRarity >= ChestTier.Precious;
            Color burstCol = GetChestAccentColor(ChestRarity);
            if (isHighTier)
            {
                vfx?.SpawnDecreeHalo(transform.position, burstCol, 0.96f);
                vfx?.SpawnVeilShatter(transform.position);
                audio?.PlayPullReveal5Star();
            }
            else
            {
                vfx?.SpawnSupportPulse(transform.position, burstCol);
                audio?.PlayTemperCharge(ChestRarity == ChestTier.Bountiful ? 2 : 1);
            }

            string tierLabel = GetChestTierLabel(ChestRarity);
            string subtitle = TokenReward > 0
                ? $"+{GemReward:N0} Gems  •  +{TokenReward} Resonance Tokens"
                : $"+{GemReward:N0} Gems";

            if (hub != null)
                hub.AwardOverworldReward(GemReward, TokenReward, $"{tierLabel} CHEST OPENED", subtitle);
            else
                hud?.ShowToast($"{tierLabel} CHEST OPENED", subtitle, burstCol, 3.0f);

            hud?.RefreshHudState();
        }

        private void ShatterInternal(SkyHubController hub, OverworldHudController hud, CombatVfxController vfx, CombatAudioService audio)
        {
            if (Kind != InteractableKind.BreakableAmphora || IsConsumed) return;

            IsConsumed = true;
            if (hub != null && hub.SaveData != null && !string.IsNullOrEmpty(InteractableId))
            {
                if (hub.SaveData.OpenedChestIds == null)
                    hub.SaveData.OpenedChestIds = new List<string>();
                if (!hub.SaveData.OpenedChestIds.Contains(InteractableId))
                    hub.SaveData.OpenedChestIds.Add(InteractableId);
                hub.SaveProgress();
            }

            ApplyVisualState(snapImmediate: true);

            vfx?.SpawnVeilShatter(transform.position);
            audio?.PlayVeilShatter();

            string title = $"SHATTERED {DisplayName.ToUpperInvariant()}";
            string sub = TokenReward > 0
                ? $"+{GemReward:N0} Gems  •  +{TokenReward} Tokens"
                : $"+{GemReward:N0} Gems";

            if (hub != null && (GemReward > 0 || TokenReward > 0))
                hub.AwardOverworldReward(GemReward, TokenReward, title, sub);
            else
                hud?.ShowToast(title, sub, ColCyanActive, 2.4f);

            hud?.RefreshHudState();
        }

        private void HandlePylonInteract(SkyHubController hub, OverworldHudController hud, CombatVfxController vfx, CombatAudioService audio)
        {
            if (IsConsumed) return;

            IsConsumed = true;
            if (hub != null && hub.SaveData != null && !string.IsNullOrEmpty(InteractableId))
            {
                if (hub.SaveData.ActivatedPylonIds == null)
                    hub.SaveData.ActivatedPylonIds = new List<string>();
                if (!hub.SaveData.ActivatedPylonIds.Contains(InteractableId))
                    hub.SaveData.ActivatedPylonIds.Add(InteractableId);
                hub.SaveProgress();
            }

            ApplyVisualState(snapImmediate: true);

            vfx?.SpawnSupportPulse(transform.position, ColCyanActive);
            vfx?.SpawnDecreeHalo(transform.position, ColCyanActive, 0.72f);
            audio?.PlayTemperCharge(2);

            if (hub != null && (GemReward > 0 || TokenReward > 0))
                hub.AwardOverworldReward(GemReward, TokenReward, null, null);

            if (PuzzleController != null)
            {
                PuzzleController.NotifyPylonActivated(this, hub, hud, vfx, audio);
            }
            else
            {
                hud?.ShowToast($"PYLON ATTUNED: {DisplayName.ToUpperInvariant()}", "Celestial conduit resonating!", ColCyanActive, 2.8f);
            }

            hud?.RefreshHudState();
        }

        private void HandleNpcInteract(SkyHubController hub, OverworldHudController hud, CombatAudioService audio)
        {
            audio?.PlayUiClick();
            if (hub != null && DialogueLines != null && DialogueLines.Length > 0)
            {
                hub.PlayOverworldNpcDialogue(NpcSpeakerId, NpcTitle, NpcAccentColor, DialogueLines);
            }
            else
            {
                hud?.ShowToast(DisplayName, "May the High-Blue skies guide your voyage.", NpcAccentColor, 2.6f);
            }
        }

        private void HandleBossChallengeInteract(SkyHubController hub, CombatVfxController vfx, CombatAudioService audio)
        {
            audio?.PlayBurstCutIn();
            vfx?.SpawnDecreeHalo(transform.position, new Color(1.00f, 0.48f, 0.16f, 1f), 0.85f);
            hub?.TriggerOverworldBossBattle(BossDef, BossEncounterTier);
        }

        private void ApplyVisualState(bool snapImmediate)
        {
            CacheClosedLidRotation();

            switch (Kind)
            {
                case InteractableKind.WaypointBeacon:
                {
                    if (PylonBeamEffect != null)
                        PylonBeamEffect.SetActive(IsActivatedWaypoint);
                    Color baseCol = IsActivatedWaypoint ? ColCyanActive : new Color(0.86f, 0.56f, 0.22f, 1f);
                    SetGlowColor(baseCol, IsActivatedWaypoint ? 2.4f : 0.75f);
                    break;
                }
                case InteractableKind.TreasureChest:
                {
                    if (LockedSealVfx != null)
                        LockedSealVfx.SetActive(IsLocked && !IsConsumed);

                    if (ChestLidPivot != null)
                    {
                        if (IsConsumed)
                        {
                            if (snapImmediate || !Application.isPlaying)
                            {
                                _isAnimatingLid = false;
                                ChestLidPivot.localRotation = _lidClosedLocalRot * Quaternion.Euler(-108f, 0f, 0f);
                            }
                            else
                            {
                                _lidAnimTimer = 0f;
                                _isAnimatingLid = true;
                            }
                        }
                        else
                        {
                            _isAnimatingLid = false;
                            ChestLidPivot.localRotation = _lidClosedLocalRot;
                        }
                    }

                    if (IsConsumed)
                        SetGlowColor(ColDormant, 0.12f);
                    else if (IsLocked)
                        SetGlowColor(ColVioletSeal, 1.5f);
                    else
                        SetGlowColor(GetChestAccentColor(ChestRarity), 2.1f);
                    break;
                }
                case InteractableKind.BreakableAmphora:
                {
                    bool intact = !IsConsumed;
                    if (IntactVisualRoot != null)
                    {
                        IntactVisualRoot.SetActive(intact);
                    }
                    else
                    {
                        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
                        for (int i = 0; i < rends.Length; i++)
                        {
                            if (rends[i] != null) rends[i].enabled = intact;
                        }
                    }

                    Collider[] cols = GetComponentsInChildren<Collider>(true);
                    for (int i = 0; i < cols.Length; i++)
                    {
                        if (cols[i] != null) cols[i].enabled = intact;
                    }
                    break;
                }
                case InteractableKind.ResonancePylon:
                {
                    if (PylonBeamEffect != null)
                        PylonBeamEffect.SetActive(IsConsumed);
                    Color col = IsConsumed ? ColCyanActive : new Color(0.68f, 0.56f, 0.94f, 1f);
                    SetGlowColor(col, IsConsumed ? 2.6f : 0.65f);
                    break;
                }
            }
        }

        private void SetGlowColor(Color baseColor, float emissionIntensity)
        {
            if (GlowAccentRenderer == null) return;
            Material shared = GlowAccentRenderer.sharedMaterial;
            if (shared == null) return;

            Color emission = baseColor * emissionIntensity;

            if (Application.isPlaying)
            {
                if (_ownedGlowMat == null)
                {
                    _ownedGlowMat = new Material(shared);
                    GlowAccentRenderer.sharedMaterial = _ownedGlowMat;
                }

                if (_ownedGlowMat.HasProperty(PropBaseColor)) _ownedGlowMat.SetColor(PropBaseColor, baseColor);
                else if (_ownedGlowMat.HasProperty(PropColor)) _ownedGlowMat.SetColor(PropColor, baseColor);

                if (_ownedGlowMat.HasProperty(PropEmissionColor))
                {
                    if (emissionIntensity > 0.05f) _ownedGlowMat.EnableKeyword("_EMISSION");
                    else _ownedGlowMat.DisableKeyword("_EMISSION");
                    _ownedGlowMat.SetColor(PropEmissionColor, emission);
                }
            }
            else
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                GlowAccentRenderer.GetPropertyBlock(_mpb);
                if (shared.HasProperty(PropBaseColor)) _mpb.SetColor(PropBaseColor, baseColor);
                else if (shared.HasProperty(PropColor)) _mpb.SetColor(PropColor, baseColor);
                if (shared.HasProperty(PropEmissionColor)) _mpb.SetColor(PropEmissionColor, emission);
                GlowAccentRenderer.SetPropertyBlock(_mpb);
            }
        }

        private static string GetChestTierLabel(ChestTier tier)
        {
            switch (tier)
            {
                case ChestTier.Luxurious: return "LUXURIOUS";
                case ChestTier.Precious: return "PRECIOUS";
                case ChestTier.Bountiful: return "BOUNTIFUL";
                default: return "COMMON";
            }
        }

        private static Color GetChestAccentColor(ChestTier tier)
        {
            switch (tier)
            {
                case ChestTier.Luxurious: return ColGoldActive;
                case ChestTier.Precious: return new Color(0.84f, 0.54f, 1.00f, 1f);
                case ChestTier.Bountiful: return ColCyanActive;
                default: return new Color(0.46f, 0.90f, 0.64f, 1f);
            }
        }
    }
}
