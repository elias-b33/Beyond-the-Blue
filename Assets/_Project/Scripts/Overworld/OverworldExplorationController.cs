using System;
using System.Collections.Generic;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BeyondTheBlue.Overworld
{
    /// <summary>
    /// Semi-Open-World third-person exploration controller for "Beyond the Blue".
    /// Features CharacterController locomotion (camera-relative WASD/Arrows, Shift sprint, Space jump with coyote time),
    /// instant [1/2/3/4] leader swapping with pooled hero avatars, LMB Technique Attack with soft-assist targeting
    /// (shattering BreakableAmphorae & ambushing OverworldEnemyPatrols), [E]/[F] interaction focus (suppressing E camera orbit),
    /// automatic district zone detection, fall fail-safe, and [M]/[Tab]/[H] shortcuts.
    /// Uses New Input System ONLY and AC_CombatMaster's verified Animator parameters ONLY.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class OverworldExplorationController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private OverworldCameraController overworldCamera;
        [SerializeField] private SkyHubController skyHub;
        [SerializeField] private OverworldHudController overworldHud;
        [SerializeField] private CombatVfxController combatVfx;
        [SerializeField] private CombatAudioService combatAudio;
        [SerializeField] private Transform defaultSpawnPoint;

        [Header("Locomotion Tuning")]
        [SerializeField] private float walkSpeed = 4.9f;
        [SerializeField] private float sprintSpeed = 8.0f;
        [SerializeField] private float jumpSpeed = 6.7f;
        [SerializeField] private float gravity = -19.0f;
        [SerializeField] private float turnSmoothSpeed = 14f;
        [SerializeField] private float coyoteTimeSeconds = 0.10f;
        [SerializeField] private float fallResetThresholdY = -10.5f;

        [Header("Overworld Technique Attack")]
        [SerializeField] private float attackCooldownSeconds = 0.46f;
        [SerializeField] private float softAssistRadius = 4.5f;
        [SerializeField] private float strikeOverlapRadius = 2.15f;
        [SerializeField] private float strikeForwardOffset = 1.40f;

        private const string AvatarContainerName = "OverworldAvatarMount";
        private static readonly int AnimIsDashing = Animator.StringToHash("IsDashing");
        private static readonly int AnimCastSweep = Animator.StringToHash("Cast_WeaponSweep");
        private static readonly int AnimCastMelee = Animator.StringToHash("Cast_MeleeStrike");
        private static readonly Color ColUpdraftCyan = new Color(0.30f, 0.88f, 1.00f, 1f);

        private CharacterController _cc;
        private Transform _avatarMount;
        private readonly List<CharacterDefinitionSO> _explorationParty = new List<CharacterDefinitionSO>();
        private readonly Dictionary<string, GameObject> _avatarPool = new Dictionary<string, GameObject>();

        private GameObject _activeAvatarGo;
        private UnitVisualController _activeVisuals;
        private Animator _activeAnimator;
        private bool _avatarVisible = true;

        private float _verticalVelocity;
        private float _coyoteTimer;
        private float _attackCooldownTimer;
        private float _attackAnimLockTimer;
        private float _interactScanCacheTimer;
        private bool _wasMovingAnim;
        private bool _hasAnnouncedZone;
        private Vector3 _lastSafeGroundedPosition;
        private bool _hasSafeGroundedPosition;

        private OverworldInteractable[] _cachedInteractables = Array.Empty<OverworldInteractable>();

        public bool IsExplorationEnabled { get; private set; }
        public int ActiveLeaderIndex { get; private set; }
        public CharacterDefinitionSO ActiveLeaderDef =>
            ActiveLeaderIndex >= 0 && ActiveLeaderIndex < _explorationParty.Count
                ? _explorationParty[ActiveLeaderIndex]
                : null;
        public IReadOnlyList<CharacterDefinitionSO> ExplorationParty => _explorationParty;
        public OverworldInteractable FocusedInteractable { get; private set; }
        public string CurrentZoneName { get; private set; } = "Starlight Colonnade Plaza";
        public Vector3 PlayerWorldPosition => transform.position;
        public float PlayerYawDeg => transform.eulerAngles.y;

        internal SkyHubController HubService => skyHub;
        internal OverworldHudController HudService => overworldHud;
        internal CombatVfxController VfxService => combatVfx;
        internal CombatAudioService AudioService => combatAudio;

        public event Action<int, CharacterDefinitionSO> OnLeaderSwapped;
        public event Action<OverworldInteractable> OnFocusedInteractableChanged;
        public event Action<string> OnZoneChanged;

        private void Awake()
        {
            ConfigureCharacterController();
            EnsureAvatarMount();
            if (Application.isPlaying)
                ClearAvatarMountChildren();
            _lastSafeGroundedPosition = defaultSpawnPoint != null ? defaultSpawnPoint.position : transform.position;
            _hasSafeGroundedPosition = true;
            CurrentZoneName = ResolveZoneName(transform.position);
        }

        private void ClearAvatarMountChildren()
        {
            if (_avatarMount == null) return;
            for (int i = _avatarMount.childCount - 1; i >= 0; i--)
            {
                Transform child = _avatarMount.GetChild(i);
                if (child == null) continue;
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
            _avatarPool.Clear();
            _activeAvatarGo = null;
            _activeVisuals = null;
            _activeAnimator = null;
        }

        private void OnDestroy()
        {
            if (overworldCamera != null)
                overworldCamera.SuppressKeyOrbitE = false;
        }

        private void ConfigureCharacterController()
        {
            if (_cc == null) _cc = GetComponent<CharacterController>();
            if (_cc == null) _cc = gameObject.AddComponent<CharacterController>();

            _cc.height = 1.70f;
            _cc.radius = 0.34f;
            _cc.center = new Vector3(0f, 0.85f, 0f);
            _cc.stepOffset = 0.35f;
            _cc.slopeLimit = 38f;
            _cc.skinWidth = 0.04f;
        }

        private void EnsureAvatarMount()
        {
            if (_avatarMount != null) return;
            Transform existing = transform.Find(AvatarContainerName);
            if (existing != null)
            {
                _avatarMount = existing;
            }
            else
            {
                var mountGo = new GameObject(AvatarContainerName);
                mountGo.transform.SetParent(transform, false);
                mountGo.transform.localPosition = Vector3.zero;
                mountGo.transform.localRotation = Quaternion.identity;
                _avatarMount = mountGo.transform;
            }
        }

        public void Configure(
            OverworldCameraController cam,
            SkyHubController hub,
            OverworldHudController hud,
            CombatVfxController vfxCtrl,
            CombatAudioService audioCtrl,
            Transform spawnPt)
        {
            ConfigureCharacterController();
            EnsureAvatarMount();

            overworldCamera = cam;
            skyHub = hub;
            overworldHud = hud;
            combatVfx = vfxCtrl;
            combatAudio = audioCtrl;
            defaultSpawnPoint = spawnPt;

            if (overworldCamera != null)
                overworldCamera.Configure(transform);

            if (defaultSpawnPoint != null)
            {
                _lastSafeGroundedPosition = defaultSpawnPoint.position;
                _hasSafeGroundedPosition = true;
            }

            CurrentZoneName = ResolveZoneName(transform.position);
            RefreshInteractableCache();
        }

        public void SetExplorationEnabled(bool enabled)
        {
            IsExplorationEnabled = enabled;
            if (!enabled)
            {
                SetLocomotionAnim(false, false);
                if (overworldCamera != null)
                    overworldCamera.SuppressKeyOrbitE = false;
                if (FocusedInteractable != null)
                {
                    FocusedInteractable = null;
                    OnFocusedInteractableChanged?.Invoke(null);
                }
            }
            else
            {
                RefreshInteractableCache();
                UpdateZoneDetection(announceIfChanged: !_hasAnnouncedZone);
            }
        }

        public void SetAvatarVisible(bool visible)
        {
            _avatarVisible = visible;
            if (_avatarMount != null)
                _avatarMount.gameObject.SetActive(visible);
        }

        public void RefreshPartyRoster(List<CharacterDefinitionSO> partyDefs, int preferredLeaderIndex = 0)
        {
            EnsureAvatarMount();
            _explorationParty.Clear();
            if (partyDefs != null)
            {
                for (int i = 0; i < partyDefs.Count && _explorationParty.Count < 4; i++)
                {
                    if (partyDefs[i] != null && !_explorationParty.Contains(partyDefs[i]))
                        _explorationParty.Add(partyDefs[i]);
                }
            }

            if (_explorationParty.Count == 0)
            {
                ActiveLeaderIndex = 0;
                if (_activeAvatarGo != null)
                    _activeAvatarGo.SetActive(false);
                _activeAvatarGo = null;
                _activeVisuals = null;
                _activeAnimator = null;
                return;
            }

            int clampedIndex = Mathf.Clamp(preferredLeaderIndex, 0, _explorationParty.Count - 1);
            ActivateLeaderSlot(clampedIndex, playVfx: false, persistToSave: false);
        }

        public bool TrySwapLeader(int slotIndex, bool playVfx = true)
        {
            if (slotIndex < 0 || slotIndex >= _explorationParty.Count)
                return false;
            if (slotIndex == ActiveLeaderIndex && _activeAvatarGo != null)
                return false;

            ActivateLeaderSlot(slotIndex, playVfx: playVfx, persistToSave: true);
            return true;
        }

        public void TeleportTo(Vector3 pos, Quaternion rot)
        {
            ConfigureCharacterController();

            bool wasEnabled = _cc.enabled;
            _cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            _verticalVelocity = 0f;
            _coyoteTimer = 0f;
            _cc.enabled = wasEnabled;

            _lastSafeGroundedPosition = pos;
            _hasSafeGroundedPosition = true;

            UpdateZoneDetection(announceIfChanged: true);
            RefreshInteractableCache();
        }

        public void PerformOverworldTechniqueAttack()
        {
            if (!IsExplorationEnabled || _attackCooldownTimer > 0f)
                return;

            ResolveOptionalServices();
            _attackCooldownTimer = attackCooldownSeconds;
            _attackAnimLockTimer = 0.36f;

            // Soft-assist toward nearest breakable amphora or undefeated enemy patrol within 4.5m
            Transform softTarget = FindNearestAttackTarget(softAssistRadius);
            if (softTarget != null)
            {
                Vector3 toTarget = softTarget.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }

            // Trigger verified AC_CombatMaster attack parameter only (Cast_WeaponSweep / Cast_MeleeStrike)
            bool useSweep = ShouldUseWeaponSweep(ActiveLeaderDef);
            if (_activeVisuals != null)
            {
                _activeVisuals.TriggerCastAnimation(useSweep ? CastArchetype.WeaponSweep : CastArchetype.MeleeStrike);
            }
            else if (_activeAnimator != null && _activeAnimator.runtimeAnimatorController != null)
            {
                _activeAnimator.SetTrigger(useSweep ? AnimCastSweep : AnimCastMelee);
            }

            if (_activeAnimator != null)
                _activeAnimator.speed = 1f;

            Vector3 strikeTargetPos = softTarget != null
                ? softTarget.position
                : transform.position + transform.forward * 2.25f;

            ElementType elem = ActiveLeaderDef != null ? ActiveLeaderDef.NativeElement : ElementType.Iron;
            combatVfx?.SpawnSlashArc(transform.position, strikeTargetPos, temperTier: 1, element: elem, isHeavySweep: useSweep);
            combatAudio?.PlaySlashWhoosh(heavy: useSweep);

            // Detect amphorae & enemy patrols in strike arc via Physics.OverlapSphere
            Vector3 overlapCenter = transform.position + transform.forward * strikeForwardOffset + Vector3.up * 0.95f;
            Collider[] hits = Physics.OverlapSphere(overlapCenter, strikeOverlapRadius, ~0, QueryTriggerInteraction.Collide);

            var hitAmphorae = new HashSet<OverworldInteractable>();
            OverworldEnemyPatrol struckPatrol = null;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null || IsDescendantOf(col.transform, transform))
                    continue;

                OverworldInteractable inter = col.GetComponentInParent<OverworldInteractable>();
                if (inter != null && inter.Kind == InteractableKind.BreakableAmphora && !inter.IsConsumed)
                    hitAmphorae.Add(inter);

                if (struckPatrol == null)
                {
                    OverworldEnemyPatrol pat = col.GetComponentInParent<OverworldEnemyPatrol>();
                    if (pat != null && !pat.IsDefeated)
                        struckPatrol = pat;
                }
            }

            // Generous soft-assist direct reach fallback so visually-in-range targets never whiff
            if (softTarget != null)
            {
                Vector3 toSoft = softTarget.position - transform.position;
                float flatDist = new Vector2(toSoft.x, toSoft.z).magnitude;
                if (flatDist <= strikeForwardOffset + strikeOverlapRadius * 0.72f)
                {
                    OverworldInteractable softAmphora = softTarget.GetComponent<OverworldInteractable>();
                    if (softAmphora != null && softAmphora.Kind == InteractableKind.BreakableAmphora && !softAmphora.IsConsumed)
                        hitAmphorae.Add(softAmphora);

                    if (struckPatrol == null)
                    {
                        OverworldEnemyPatrol softPatrol = softTarget.GetComponent<OverworldEnemyPatrol>();
                        if (softPatrol != null && !softPatrol.IsDefeated)
                            struckPatrol = softPatrol;
                    }
                }
            }

            foreach (OverworldInteractable amphora in hitAmphorae)
                amphora.Shatter(this);

            if (struckPatrol != null)
                struckPatrol.OnStruckByOverworldAttack(this);
        }

        public GameObject SetupEditorPreviewLeader(CharacterDefinitionSO def, Vector3 pos, Quaternion rot, List<CharacterDefinitionSO> fullParty = null)
        {
            ConfigureCharacterController();
            EnsureAvatarMount();
            ClearAvatarMountChildren();

            bool wasEnabled = _cc.enabled;
            _cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            _cc.enabled = wasEnabled;

            _explorationParty.Clear();
            if (fullParty != null && fullParty.Count > 0)
            {
                for (int i = 0; i < fullParty.Count && _explorationParty.Count < 4; i++)
                {
                    if (fullParty[i] != null && !_explorationParty.Contains(fullParty[i]))
                        _explorationParty.Add(fullParty[i]);
                }
            }
            if (_explorationParty.Count == 0 && def != null)
                _explorationParty.Add(def);
            ActiveLeaderIndex = 0;

            GameObject avatar = InstantiateAvatarForDefinition(def);
            _activeAvatarGo = avatar;
            _activeVisuals = avatar != null ? avatar.GetComponentInChildren<UnitVisualController>(true) : null;
            _activeAnimator = avatar != null ? avatar.GetComponentInChildren<Animator>(true) : null;
            if (_activeAnimator != null)
                _activeAnimator.applyRootMotion = false;

            if (_avatarMount != null)
                _avatarMount.gameObject.SetActive(true);

            CurrentZoneName = ResolveZoneName(pos);
            return avatar;
        }

        private void Update()
        {
            if (_attackCooldownTimer > 0f)
                _attackCooldownTimer = Mathf.Max(0f, _attackCooldownTimer - Time.deltaTime);
            if (_attackAnimLockTimer > 0f)
                _attackAnimLockTimer = Mathf.Max(0f, _attackAnimLockTimer - Time.deltaTime);

            if (!IsExplorationEnabled)
                return;

            if (skyHub != null && !skyHub.IsOverworldActive)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateLocomotion(dt);
            UpdateFallFailSafe();
            UpdateZoneDetection(announceIfChanged: true);
            UpdateInteractableFocus(dt);
            HandleOverworldHotkeys();
        }

        private void UpdateLocomotion(float dt)
        {
            if (_cc == null || !_cc.enabled) return;

            Vector2 moveInput = Vector2.zero;
            bool sprintHeld = false;
            bool jumpPressed = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
                sprintHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
            }
#endif

            Vector3 camForward = Vector3.forward;
            Vector3 camRight = Vector3.right;
            if (overworldCamera != null)
            {
                camForward = overworldCamera.PlanarForward;
                camRight = overworldCamera.PlanarRight;
            }
            else if (Camera.main != null)
            {
                Vector3 fwd = Camera.main.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.001f) camForward = fwd.normalized;
                camRight = Vector3.Cross(Vector3.up, camForward).normalized;
            }

            Vector3 moveDir = camForward * moveInput.y + camRight * moveInput.x;
            float inputMag = Mathf.Clamp01(moveDir.magnitude);
            if (inputMag > 0.01f)
                moveDir.Normalize();
            else
                moveDir = Vector3.zero;

            if (_cc.isGrounded)
            {
                _coyoteTimer = coyoteTimeSeconds;
                if (_verticalVelocity < 0f)
                    _verticalVelocity = -2.5f;

                if (transform.position.y > -6.0f)
                {
                    _lastSafeGroundedPosition = transform.position;
                    _hasSafeGroundedPosition = true;
                }
            }
            else
            {
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);
            }

            if (jumpPressed && _coyoteTimer > 0f)
            {
                _verticalVelocity = jumpSpeed;
                _coyoteTimer = 0f;
            }

            _verticalVelocity += gravity * dt;

            float speed = sprintHeld ? sprintSpeed : walkSpeed;
            Vector3 horizontalVel = moveDir * (speed * inputMag);

            if (inputMag > 0.05f && _attackAnimLockTimer <= 0.08f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                float rotT = 1f - Mathf.Exp(-turnSmoothSpeed * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotT);
            }

            Vector3 motion = (horizontalVel + Vector3.up * _verticalVelocity) * dt;
            _cc.Move(motion);

            bool isMoving = inputMag > 0.08f;
            SetLocomotionAnim(isMoving, sprintHeld);
        }

        private void UpdateFallFailSafe()
        {
            if (transform.position.y >= fallResetThresholdY)
                return;

            Vector3 safePos = _hasSafeGroundedPosition
                ? _lastSafeGroundedPosition + Vector3.up * 0.25f
                : (defaultSpawnPoint != null ? defaultSpawnPoint.position : new Vector3(0f, 0.5f, -36f));

            TeleportTo(safePos, transform.rotation);
            overworldCamera?.SnapBehindTarget();
            combatVfx?.SpawnSupportPulse(transform.position, ColUpdraftCyan);
            combatAudio?.PlaySupportChime();
            overworldHud?.ShowToast("AETHERIC UPDRAFT", "Carried back to solid Citadel stone.", ColUpdraftCyan, 2.4f);
        }

        private void UpdateZoneDetection(bool announceIfChanged)
        {
            string zone = ResolveZoneName(transform.position);
            if (zone == CurrentZoneName && _hasAnnouncedZone)
                return;

            bool changed = zone != CurrentZoneName;
            CurrentZoneName = zone;
            _hasAnnouncedZone = true;

            if (changed)
                OnZoneChanged?.Invoke(CurrentZoneName);

            if (announceIfChanged && (changed || IsExplorationEnabled))
                overworldHud?.ShowZoneBanner(CurrentZoneName);
        }

        private void UpdateInteractableFocus(float dt)
        {
            _interactScanCacheTimer -= dt;
            if (_interactScanCacheTimer <= 0f || _cachedInteractables == null)
            {
                RefreshInteractableCache();
                _interactScanCacheTimer = 0.75f;
            }

            OverworldInteractable best = null;
            float bestScore = float.MaxValue;
            Vector3 myPos = transform.position;
            Vector3 myFwd = transform.forward;

            for (int i = 0; i < _cachedInteractables.Length; i++)
            {
                OverworldInteractable item = _cachedInteractables[i];
                if (item == null || !item.CanInteract) continue;

                Vector3 diff = item.transform.position - myPos;
                float dist = diff.magnitude;
                if (dist > item.InteractRadius) continue;

                // Slight facing bias so closely spaced interactables feel intuitive
                Vector3 flatDiff = new Vector3(diff.x, 0f, diff.z);
                float facingBonus = flatDiff.sqrMagnitude > 0.01f
                    ? (1f - Vector3.Dot(myFwd, flatDiff.normalized)) * 0.35f
                    : 0f;
                float score = dist + facingBonus;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = item;
                }
            }

            if (best != FocusedInteractable)
            {
                FocusedInteractable = best;
                OnFocusedInteractableChanged?.Invoke(FocusedInteractable);
            }

            if (overworldCamera != null)
                overworldCamera.SuppressKeyOrbitE = FocusedInteractable != null;
        }

        private void HandleOverworldHotkeys()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi)
                    PerformOverworldTechniqueAttack();
            }

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if ((kb.eKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame) && FocusedInteractable != null)
            {
                ResolveOptionalServices();
                OverworldInteractable target = FocusedInteractable;
                target.Interact(this, skyHub, overworldHud, combatVfx, combatAudio);

                // Re-evaluate immediately so consumed prompts disappear on the same frame
                if (target == null || !target.CanInteract)
                {
                    FocusedInteractable = null;
                    OnFocusedInteractableChanged?.Invoke(null);
                    if (overworldCamera != null)
                        overworldCamera.SuppressKeyOrbitE = false;
                }
            }

            if (kb.digit1Key.wasPressedThisFrame) TrySwapLeader(0, playVfx: true);
            else if (kb.digit2Key.wasPressedThisFrame) TrySwapLeader(1, playVfx: true);
            else if (kb.digit3Key.wasPressedThisFrame) TrySwapLeader(2, playVfx: true);
            else if (kb.digit4Key.wasPressedThisFrame) TrySwapLeader(3, playVfx: true);

            if (kb.mKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
                overworldHud?.ToggleFastTravelMap();

            if (kb.hKey.wasPressedThisFrame)
                skyHub?.ToggleOverworldAndHub();
#endif
        }

        private void ActivateLeaderSlot(int slotIndex, bool playVfx, bool persistToSave)
        {
            ActiveLeaderIndex = slotIndex;
            CharacterDefinitionSO def = _explorationParty[slotIndex];
            if (def == null) return;

            if (_activeAvatarGo != null)
                _activeAvatarGo.SetActive(false);

            string poolKey = !string.IsNullOrEmpty(def.CharacterId) ? def.CharacterId : def.DisplayName;
            if (!_avatarPool.TryGetValue(poolKey, out GameObject avatar) || avatar == null)
            {
                avatar = InstantiateAvatarForDefinition(def);
                _avatarPool[poolKey] = avatar;
            }

            avatar.transform.SetParent(_avatarMount, false);
            avatar.transform.localPosition = Vector3.zero;
            avatar.transform.localRotation = Quaternion.identity;
            avatar.SetActive(true);

            _activeAvatarGo = avatar;
            _activeVisuals = avatar.GetComponentInChildren<UnitVisualController>(true);
            _activeAnimator = avatar.GetComponentInChildren<Animator>(true);
            if (_activeAnimator != null)
                _activeAnimator.applyRootMotion = false;

            if (_activeVisuals != null)
            {
                _activeVisuals.SetActiveTurnHighlight(false);
                _activeVisuals.SetTemperCoating(0);
            }

            if (_avatarMount != null)
                _avatarMount.gameObject.SetActive(_avatarVisible);

            _wasMovingAnim = false;

            if (persistToSave && skyHub != null && skyHub.SaveData != null)
            {
                skyHub.SaveData.ActiveOverworldLeaderIndex = ActiveLeaderIndex;
                skyHub.SaveProgress();
            }

            if (playVfx)
            {
                ResolveOptionalServices();
                Color accent = def.SignatureAccentColor.maxColorComponent > 0.05f
                    ? def.SignatureAccentColor
                    : ColUpdraftCyan;
                combatVfx?.SpawnSupportPulse(transform.position, accent);
                combatAudio?.PlaySupportChime();
                _activeVisuals?.TriggerCastAnimation(CastArchetype.SelfBuffStance);
            }

            OnLeaderSwapped?.Invoke(ActiveLeaderIndex, def);
            overworldHud?.RefreshHudState();
        }

        private GameObject InstantiateAvatarForDefinition(CharacterDefinitionSO def)
        {
            GameObject avatar;
            if (def != null && def.CharacterPrefab != null)
            {
                avatar = Instantiate(def.CharacterPrefab, _avatarMount);
                avatar.name = $"OverworldLeader_{def.DisplayName}";
            }
            else
            {
                avatar = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                avatar.name = def != null ? $"OverworldLeader_{def.DisplayName}" : "OverworldLeader_Fallback";
                avatar.transform.SetParent(_avatarMount, false);
                avatar.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                avatar.transform.localScale = new Vector3(0.62f, 0.90f, 0.62f);
            }

            // Disable colliders on child visual rig so they never fight the root CharacterController
            Collider[] childCols = avatar.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < childCols.Length; i++)
            {
                if (childCols[i] != null) childCols[i].enabled = false;
            }

            UnitVisualController vis = avatar.GetComponentInChildren<UnitVisualController>(true);
            if (vis != null)
            {
                vis.SetActiveTurnHighlight(false);
                vis.SetTemperCoating(0);
            }

            Animator anim = avatar.GetComponentInChildren<Animator>(true);
            if (anim != null)
                anim.applyRootMotion = false;

            return avatar;
        }

        private Transform FindNearestAttackTarget(float maxRadius)
        {
            Transform best = null;
            float bestDistSq = maxRadius * maxRadius;
            Vector3 myPos = transform.position;

            OverworldEnemyPatrol[] patrols = FindObjectsByType<OverworldEnemyPatrol>();
            for (int i = 0; i < patrols.Length; i++)
            {
                OverworldEnemyPatrol pat = patrols[i];
                if (pat == null || pat.IsDefeated || !pat.gameObject.activeInHierarchy) continue;

                Vector3 diff = pat.transform.position - myPos;
                if (Mathf.Abs(diff.y) > 2.8f) continue;
                float dSq = diff.x * diff.x + diff.z * diff.z;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = pat.transform;
                }
            }

            if (_cachedInteractables == null || _cachedInteractables.Length == 0)
                RefreshInteractableCache();

            for (int i = 0; i < _cachedInteractables.Length; i++)
            {
                OverworldInteractable inter = _cachedInteractables[i];
                if (inter == null || inter.Kind != InteractableKind.BreakableAmphora || inter.IsConsumed || !inter.gameObject.activeInHierarchy)
                    continue;

                Vector3 diff = inter.transform.position - myPos;
                if (Mathf.Abs(diff.y) > 2.5f) continue;
                float dSq = diff.x * diff.x + diff.z * diff.z;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = inter.transform;
                }
            }

            return best;
        }

        private void SetLocomotionAnim(bool isMoving, bool isSprinting)
        {
            if (_wasMovingAnim != isMoving)
            {
                _wasMovingAnim = isMoving;
                if (_activeVisuals != null)
                    _activeVisuals.SetDashing(isMoving);
                else if (_activeAnimator != null && _activeAnimator.runtimeAnimatorController != null)
                    _activeAnimator.SetBool(AnimIsDashing, isMoving);
            }

            if (_activeAnimator != null && _attackAnimLockTimer <= 0f)
                _activeAnimator.speed = isMoving ? (isSprinting ? 1.18f : 0.88f) : 1.0f;
        }

        private void RefreshInteractableCache()
        {
            _cachedInteractables = FindObjectsByType<OverworldInteractable>();
        }

        private void ResolveOptionalServices()
        {
            if (skyHub == null) skyHub = FindAnyObjectByType<SkyHubController>();
            if (overworldHud == null) overworldHud = FindAnyObjectByType<OverworldHudController>();
            if (combatVfx == null) combatVfx = FindAnyObjectByType<CombatVfxController>();
            if (combatAudio == null) combatAudio = FindAnyObjectByType<CombatAudioService>();
        }

        private static bool ShouldUseWeaponSweep(CharacterDefinitionSO def)
        {
            if (def != null && def.BasicSkill != null)
                return def.BasicSkill.CastArchetype != CastArchetype.MeleeStrike;
            return true;
        }

        private static string ResolveZoneName(Vector3 pos)
        {
            if (pos.z < -52f) return "Meridian Skiff Wharf";
            if (pos.x < -22f) return "Whispering Blossom Garden";
            if (pos.x > 22f) return "Astral Observatory Deck";
            if (pos.z > -12f) return "Upper Meridian Gate Sanctum";
            return "Starlight Colonnade Plaza";
        }

        private static bool IsDescendantOf(Transform candidate, Transform root)
        {
            if (candidate == null || root == null) return false;
            Transform t = candidate;
            while (t != null)
            {
                if (t == root) return true;
                t = t.parent;
            }
            return false;
        }
    }
}
