using System.Collections.Generic;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEngine;

namespace BeyondTheBlue.Overworld
{
    public enum PatrolAlertState
    {
        Idle = 0,
        Patrolling = 1,
        Alerted = 2,
        Chasing = 3,
        Returning = 4,
        Defeated = 5
    }

    /// <summary>
    /// Roaming overworld sentinel patrol with sight-cone + proximity awareness, alert meter windup,
    /// chase/leash behavior, contact battle trigger, post-retreat grace immunity, and HSR-style Ambush
    /// when struck by the player's overworld technique attack.
    /// Strictly uses AC_CombatMaster's IsDashing (Bool) and HitReact (Trigger) parameters only.
    /// </summary>
    public class OverworldEnemyPatrol : MonoBehaviour
    {
        [Header("Encounter Configuration")]
        public string EnemyId = "patrol_sentinel_01";
        public string EncounterDisplayName = "High-Blue Sentinel Patrol";
        public List<CharacterDefinitionSO> EncounterEnemies = new List<CharacterDefinitionSO>();
        public bool IsBossEncounter;
        public int VictoryGemReward = 240;
        public int VictoryTokenReward = 2;

        [Header("Patrol & Detection")]
        public Transform[] Waypoints;
        public float PatrolSpeed = 2.1f;
        public float ChaseSpeed = 4.6f;
        public float SightRange = 10.5f;
        public float SightHalfAngleDeg = 62f;
        public float LeashRadius = 15.5f;
        public float ContactTriggerRadius = 1.65f;
        public float AlertWindupSeconds = 0.72f;

        [Header("Visuals")]
        public GameObject WorldModelRoot;
        public Vector3 AlertMarkerOffset = new Vector3(0f, 2.35f, 0f);

        private const int IgnoreRaycastLayer = 2;
        private static readonly int AnimIsDashing = Animator.StringToHash("IsDashing");
        private static readonly int AnimHitReact = Animator.StringToHash("HitReact");

        [SerializeField] private SkyHubController skyHub;
        [SerializeField] private OverworldExplorationController playerExplorer;
        [SerializeField] private CombatVfxController combatVfx;
        [SerializeField] private CombatAudioService combatAudio;

        private UnitVisualController _visuals;
        private Animator _animator;
        private Vector3 _homePosition;
        private Quaternion _homeRotation = Quaternion.identity;
        private int _waypointIndex;
        private float _idleWaitTimer;
        private float _graceTimer;
        private bool _isPaused;
        private bool _encounterTriggered;
        private bool _wasMovingAnim;

        public PatrolAlertState State { get; private set; } = PatrolAlertState.Idle;
        public bool IsDefeated => State == PatrolAlertState.Defeated;
        public float AlertFill01 { get; private set; }

        private void Awake()
        {
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            CacheVisualComponents();
        }

        public void Configure(
            string id,
            string title,
            List<CharacterDefinitionSO> enemies,
            Transform[] waypoints,
            GameObject modelRoot,
            SkyHubController hub,
            OverworldExplorationController player,
            CombatVfxController vfx,
            CombatAudioService audio,
            int gemReward = 240,
            int tokenReward = 2)
        {
            EnemyId = id;
            EncounterDisplayName = title;
            EncounterEnemies = enemies != null ? new List<CharacterDefinitionSO>(enemies) : new List<CharacterDefinitionSO>();
            Waypoints = waypoints;
            WorldModelRoot = modelRoot;
            skyHub = hub;
            playerExplorer = player;
            combatVfx = vfx;
            combatAudio = audio;
            VictoryGemReward = gemReward;
            VictoryTokenReward = tokenReward;

            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            CacheVisualComponents();
        }

        public void InitializeFromSave(PlayerSaveData save)
        {
            CacheVisualComponents();
            _encounterTriggered = false;
            _graceTimer = 0f;
            AlertFill01 = 0f;

            bool defeated = save != null &&
                            save.DefeatedOverworldIds != null &&
                            !string.IsNullOrEmpty(EnemyId) &&
                            save.DefeatedOverworldIds.Contains(EnemyId);

            if (defeated)
            {
                MarkDefeated();
            }
            else
            {
                State = HasValidWaypoints() ? PatrolAlertState.Patrolling : PatrolAlertState.Idle;
                SetWorldVisible(true);
            }
        }

        public void SetOverworldPaused(bool paused)
        {
            _isPaused = paused;
            if (paused)
            {
                SetMovingAnim(false);
            }
            else if (!IsDefeated && _encounterTriggered)
            {
                _encounterTriggered = false;
                AlertFill01 = 0f;
                _graceTimer = Mathf.Max(_graceTimer, 2.0f);
                State = PatrolAlertState.Returning;
            }
        }

        public void SetWorldVisible(bool visible)
        {
            bool effectiveVisible = visible && !IsDefeated;
            if (WorldModelRoot != null)
            {
                WorldModelRoot.SetActive(effectiveVisible);
            }
            else
            {
                Renderer[] rends = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] != null) rends[i].enabled = effectiveVisible;
                }
            }

            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = effectiveVisible;
            }
        }

        public void ApplyPostRetreatGrace(float seconds = 3.5f)
        {
            if (IsDefeated) return;
            _encounterTriggered = false;
            _graceTimer = Mathf.Max(_graceTimer, Mathf.Max(0.5f, seconds));
            AlertFill01 = 0f;
            State = PatrolAlertState.Returning;
            SetMovingAnim(false);
        }

        public void OnStruckByOverworldAttack(OverworldExplorationController player)
        {
            if (IsDefeated || _encounterTriggered) return;

            _encounterTriggered = true;
            _isPaused = true;
            AlertFill01 = 1f;
            SetMovingAnim(false);
            TriggerHitReact();

            if (player != null)
            {
                playerExplorer = player;
                Vector3 faceDir = player.PlayerWorldPosition - transform.position;
                faceDir.y = 0f;
                if (faceDir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            }

            ResolveServices();
            combatVfx?.SpawnHitFlare(transform.position, temperTier: 1, isCrit: true, wasPhased: false);
            combatVfx?.SpawnVeilShatter(transform.position);
            combatAudio?.PlayHitImpact(temperTier: 1, isCrit: true, wasPhased: false);

            skyHub?.TriggerOverworldBattle(this, isAmbush: true);
        }

        public void MarkDefeated()
        {
            State = PatrolAlertState.Defeated;
            AlertFill01 = 0f;
            _isPaused = true;
            _encounterTriggered = false;
            SetMovingAnim(false);
            SetWorldVisible(false);
        }

        private void Update()
        {
            if (_isPaused || IsDefeated || _encounterTriggered)
            {
                SetMovingAnim(false);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            ResolveServices();

            if (_graceTimer > 0f)
                _graceTimer = Mathf.Max(0f, _graceTimer - dt);

            bool canSensePlayer = _graceTimer <= 0f &&
                                  playerExplorer != null &&
                                  playerExplorer.IsExplorationEnabled &&
                                  (skyHub == null || skyHub.IsOverworldActive);

            switch (State)
            {
                case PatrolAlertState.Idle:
                    UpdateIdle(dt, canSensePlayer);
                    break;
                case PatrolAlertState.Patrolling:
                    UpdatePatrolling(dt, canSensePlayer);
                    break;
                case PatrolAlertState.Alerted:
                    UpdateAlerted(dt, canSensePlayer);
                    break;
                case PatrolAlertState.Chasing:
                    UpdateChasing(dt, canSensePlayer);
                    break;
                case PatrolAlertState.Returning:
                    UpdateReturning(dt, canSensePlayer);
                    break;
            }
        }

        private void UpdateIdle(float dt, bool canSensePlayer)
        {
            SetMovingAnim(false);
            AlertFill01 = Mathf.MoveTowards(AlertFill01, 0f, dt * 1.4f);

            if (canSensePlayer && CanSpotPlayer())
            {
                EnterAlertedState();
                return;
            }

            if (HasValidWaypoints())
            {
                _idleWaitTimer -= dt;
                if (_idleWaitTimer <= 0f)
                    State = PatrolAlertState.Patrolling;
            }
        }

        private void UpdatePatrolling(float dt, bool canSensePlayer)
        {
            AlertFill01 = Mathf.MoveTowards(AlertFill01, 0f, dt * 1.4f);

            if (canSensePlayer && CanSpotPlayer())
            {
                EnterAlertedState();
                return;
            }

            if (!HasValidWaypoints())
            {
                State = PatrolAlertState.Idle;
                SetMovingAnim(false);
                return;
            }

            Transform wp = Waypoints[_waypointIndex % Waypoints.Length];
            if (wp == null)
            {
                _waypointIndex = (_waypointIndex + 1) % Waypoints.Length;
                return;
            }

            bool arrived = MoveTowardPlanar(wp.position, PatrolSpeed, dt, stopDistance: 0.45f);
            SetMovingAnim(!arrived);
            if (arrived)
            {
                _waypointIndex = (_waypointIndex + 1) % Waypoints.Length;
                _idleWaitTimer = 1.15f;
                State = PatrolAlertState.Idle;
            }
        }

        private void UpdateAlerted(float dt, bool canSensePlayer)
        {
            SetMovingAnim(false);

            if (!canSensePlayer || playerExplorer == null)
            {
                AlertFill01 = Mathf.MoveTowards(AlertFill01, 0f, dt * 1.6f);
                if (AlertFill01 <= 0.01f)
                    State = HasValidWaypoints() ? PatrolAlertState.Patrolling : PatrolAlertState.Idle;
                return;
            }

            FaceTargetPlanar(playerExplorer.PlayerWorldPosition, dt, turnSpeedDeg: 420f);

            Vector3 toPlayer = playerExplorer.PlayerWorldPosition - transform.position;
            float horizDist = new Vector2(toPlayer.x, toPlayer.z).magnitude;
            bool withinAlertHold = horizDist <= SightRange * 1.25f && Mathf.Abs(toPlayer.y) <= 3.8f;

            if (withinAlertHold)
            {
                float rate = 1f / Mathf.Max(0.15f, AlertWindupSeconds);
                AlertFill01 = Mathf.Clamp01(AlertFill01 + rate * dt);
                if (AlertFill01 >= 1f)
                {
                    State = PatrolAlertState.Chasing;
                    combatAudio?.PlaySlashWhoosh(heavy: false);
                }
            }
            else
            {
                AlertFill01 = Mathf.MoveTowards(AlertFill01, 0f, dt * 1.35f);
                if (AlertFill01 <= 0.01f)
                    State = HasValidWaypoints() ? PatrolAlertState.Patrolling : PatrolAlertState.Idle;
            }
        }

        private void UpdateChasing(float dt, bool canSensePlayer)
        {
            if (!canSensePlayer || playerExplorer == null)
            {
                State = PatrolAlertState.Returning;
                AlertFill01 = 0f;
                return;
            }

            Vector3 playerPos = playerExplorer.PlayerWorldPosition;
            Vector3 fromHome = transform.position - _homePosition;
            float distFromHome = new Vector2(fromHome.x, fromHome.z).magnitude;

            Vector3 toPlayer = playerPos - transform.position;
            float horizDistToPlayer = new Vector2(toPlayer.x, toPlayer.z).magnitude;
            float vertDiff = Mathf.Abs(toPlayer.y);

            if (distFromHome > LeashRadius || horizDistToPlayer > SightRange * 1.65f || vertDiff > 4.5f)
            {
                AlertFill01 = 0f;
                State = PatrolAlertState.Returning;
                return;
            }

            AlertFill01 = 1f;

            if (horizDistToPlayer <= ContactTriggerRadius && vertDiff <= 2.2f)
            {
                _encounterTriggered = true;
                _isPaused = true;
                SetMovingAnim(false);
                skyHub?.TriggerOverworldBattle(this, isAmbush: false);
                return;
            }

            MoveTowardPlanar(playerPos, ChaseSpeed, dt, stopDistance: ContactTriggerRadius * 0.65f);
            SetMovingAnim(true);
        }

        private void UpdateReturning(float dt, bool canSensePlayer)
        {
            AlertFill01 = Mathf.MoveTowards(AlertFill01, 0f, dt * 1.8f);

            if (canSensePlayer && _graceTimer <= 0f && CanSpotPlayer())
            {
                Vector3 fromHome = transform.position - _homePosition;
                if (new Vector2(fromHome.x, fromHome.z).magnitude < LeashRadius * 0.65f)
                {
                    EnterAlertedState();
                    return;
                }
            }

            bool arrivedHome = MoveTowardPlanar(_homePosition, PatrolSpeed * 1.25f, dt, stopDistance: 0.45f);
            SetMovingAnim(!arrivedHome);
            if (arrivedHome)
            {
                transform.rotation = _homeRotation;
                _idleWaitTimer = 0.8f;
                State = HasValidWaypoints() ? PatrolAlertState.Patrolling : PatrolAlertState.Idle;
            }
        }

        private void EnterAlertedState()
        {
            State = PatrolAlertState.Alerted;
            SetMovingAnim(false);
            combatAudio?.PlayUiClick();
        }

        private bool CanSpotPlayer()
        {
            if (playerExplorer == null) return false;

            Vector3 playerPos = playerExplorer.PlayerWorldPosition;
            Vector3 toPlayer = playerPos - transform.position;
            if (Mathf.Abs(toPlayer.y) > 3.5f) return false;

            Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
            float dist = flatToPlayer.magnitude;
            if (dist > SightRange) return false;

            Vector3 playerFromHome = playerPos - _homePosition;
            if (new Vector2(playerFromHome.x, playerFromHome.z).magnitude > LeashRadius + 2.0f)
                return false;

            if (dist > 2.8f)
            {
                float angle = Vector3.Angle(transform.forward, flatToPlayer.normalized);
                if (angle > SightHalfAngleDeg)
                    return false;
            }

            // Line-of-sight check ignoring triggers, Layer 2, self, and player hierarchy
            Vector3 eyePos = transform.position + Vector3.up * 1.25f;
            Vector3 targetPos = playerPos + Vector3.up * 1.15f;
            Vector3 dir = targetPos - eyePos;
            float rayLen = dir.magnitude;
            if (rayLen > 0.2f)
            {
                RaycastHit[] hits = Physics.RaycastAll(eyePos, dir / rayLen, rayLen, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null || col.isTrigger || col.gameObject.layer == IgnoreRaycastLayer)
                        continue;
                    if (IsDescendantOf(col.transform, transform) || IsDescendantOf(col.transform, playerExplorer.transform))
                        continue;
                    return false;
                }
            }

            return true;
        }

        private bool MoveTowardPlanar(Vector3 destination, float speed, float dt, float stopDistance)
        {
            Vector3 delta = destination - transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist <= stopDistance)
                return true;

            Vector3 dir = delta / dist;
            float step = Mathf.Min(dist, speed * dt);
            Vector3 nextPos = transform.position + dir * step;
            nextPos.y = SampleGroundHeight(nextPos, transform.position.y);
            transform.position = nextPos;

            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 460f * dt);
            return false;
        }

        private void FaceTargetPlanar(Vector3 targetPos, float dt, float turnSpeedDeg)
        {
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;

            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDeg * dt);
        }

        private float SampleGroundHeight(Vector3 pos, float fallbackY)
        {
            Vector3 origin = new Vector3(pos.x, fallbackY + 1.4f, pos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 3.6f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return fallbackY;

            float bestDist = float.MaxValue;
            float bestY = fallbackY;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.isTrigger || col.gameObject.layer == IgnoreRaycastLayer)
                    continue;
                if (IsDescendantOf(col.transform, transform))
                    continue;
                if (playerExplorer != null && IsDescendantOf(col.transform, playerExplorer.transform))
                    continue;

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    bestY = hits[i].point.y;
                }
            }

            return bestY;
        }

        private bool HasValidWaypoints()
        {
            if (Waypoints == null || Waypoints.Length < 2) return false;
            int validCount = 0;
            for (int i = 0; i < Waypoints.Length; i++)
            {
                if (Waypoints[i] != null) validCount++;
            }
            return validCount >= 2;
        }

        private void CacheVisualComponents()
        {
            Transform searchRoot = WorldModelRoot != null ? WorldModelRoot.transform : transform;
            if (_visuals == null)
                _visuals = searchRoot.GetComponentInChildren<UnitVisualController>(true);
            if (_animator == null)
            {
                _animator = searchRoot.GetComponentInChildren<Animator>(true);
                if (_animator != null)
                    _animator.applyRootMotion = false;
            }
        }

        private void ResolveServices()
        {
            if (skyHub == null) skyHub = FindAnyObjectByType<SkyHubController>();
            if (playerExplorer == null) playerExplorer = FindAnyObjectByType<OverworldExplorationController>();
            if (combatVfx == null) combatVfx = FindAnyObjectByType<CombatVfxController>();
            if (combatAudio == null) combatAudio = FindAnyObjectByType<CombatAudioService>();
        }

        private void SetMovingAnim(bool moving)
        {
            if (_wasMovingAnim == moving) return;
            _wasMovingAnim = moving;

            if (_visuals != null)
                _visuals.SetDashing(moving);
            else if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetBool(AnimIsDashing, moving);
        }

        private void TriggerHitReact()
        {
            if (_visuals != null)
                _visuals.TriggerHitReactAnim();
            else if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger(AnimHitReact);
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
