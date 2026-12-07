using System;
using System.Collections.Generic;
using System.Threading;
using BeyondTheBlue.Character;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Modular O(N+M) visual presenter and standardized socket rig for both prototype rigs and Humanoid models.
    /// Uses explicit UnityEngine.Object null checks and cleans up all owned runtime materials cleanly.
    /// </summary>
    public class UnitVisualController : MonoBehaviour
    {
        [Header("Standardized Socket Rig")]
        [SerializeField] private Transform rightHandSocket;
        [SerializeField] private Transform leftHandSocket;
        [SerializeField] private Transform weaponTipSocket;
        [SerializeField] private Transform chestCoreSocket;
        [SerializeField] private Transform headAuraSocket;
        [SerializeField] private Transform feetGroundSocket;

        [Header("Rig Renderers & State Attachments")]
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Renderer weaponRenderer;
        [SerializeField] private GameObject phaseShellObject;
        [SerializeField] private GameObject shiftWingsObject;
        [SerializeField] private GameObject temperAuraObject;
        [SerializeField] private GameObject selectionRingObject;

        private static readonly int PropHitEffectBlend = Shader.PropertyToID("_HitEffectBlend");
        private static readonly int PropHitEffectColor = Shader.PropertyToID("_HitEffectColor");

        private readonly List<Material> _ownedRuntimeMaterials = new List<Material>();
        private readonly List<Material> _bodyMatInstances = new List<Material>();
        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private Vector3 _originalScale = Vector3.one;
        private Material _bodyMatInstance;
        private Material _weaponMatInstance;
        private Material _weaponCoreMatInstance;
        private Animator _animator;
        private AnimeSpringBone _springBone;
        private AnimeFacialExpressionController _facialController;
        private HeroIdentityController _heroIdentity;
        private Color _originalBodyColor = Color.white;
        private Color _originalBodyEmission = Color.black;
        private Color _originalWeaponColor = Color.gray;
        private Color _originalWeaponEmission = Color.black;
        private Color _originalCoreColor = new Color(0.20f, 0.88f, 1.0f, 1f);
        private CancellationTokenSource _hitReactCts;

        public event Action<bool, Color> OnWeaponTrailToggled;

        public AnimeSpringBone SpringBone => _springBone;
        public AnimeFacialExpressionController FacialController => _facialController;
        public HeroIdentityController HeroIdentity => _heroIdentity;

        private void Awake()
        {
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _originalScale = transform.localScale;
            AutoBindHumanoidSockets();
            ResolveReferences();
            if (Application.isPlaying)
                CacheMaterialsRuntime();
        }

        public void ResolveReferences()
        {
            if (_springBone == null) _springBone = GetComponentInChildren<AnimeSpringBone>();
            if (_facialController == null) _facialController = GetComponentInChildren<AnimeFacialExpressionController>();
            if (_heroIdentity == null) _heroIdentity = GetComponentInChildren<HeroIdentityController>();
        }

        public void TriggerFacialExpression(FacialMood mood, float duration = 0f)
        {
            if (_facialController == null) ResolveReferences();
            if (_facialController != null)
                _facialController.SetExpression(mood, duration);
        }

        public void AddSpringImpulse(Vector3 worldForce)
        {
            if (_springBone == null) ResolveReferences();
            if (_springBone != null)
                _springBone.AddBurstImpulse(worldForce);
        }

        public void SetWeaponTrailActive(bool active, Color trailColor)
        {
            OnWeaponTrailToggled?.Invoke(active, trailColor);
        }

        private void OnDestroy()
        {
            _hitReactCts?.Cancel();
            _hitReactCts?.Dispose();
            _hitReactCts = null;

            foreach (Material mat in _ownedRuntimeMaterials)
            {
                if (mat != null) Destroy(mat);
            }
            _ownedRuntimeMaterials.Clear();
            _bodyMatInstances.Clear();
            _bodyMatInstance = null;
            _weaponMatInstance = null;
            _weaponCoreMatInstance = null;
        }

        public void RegisterOwnedMaterials(IEnumerable<Material> materials)
        {
            if (materials == null) return;
            foreach (Material m in materials)
            {
                if (m != null && !_ownedRuntimeMaterials.Contains(m))
                    _ownedRuntimeMaterials.Add(m);
            }
        }

        public void ConfigurePrototypeParts(
            Renderer body,
            Renderer weapon,
            GameObject phaseShell,
            GameObject shiftWings,
            GameObject temperAura,
            GameObject selectionRing,
            Transform headSocket,
            Transform chestSocket,
            Transform handSocket)
        {
            bodyRenderer = body;
            weaponRenderer = weapon;
            phaseShellObject = phaseShell;
            shiftWingsObject = shiftWings;
            temperAuraObject = temperAura;
            selectionRingObject = selectionRing;
            headAuraSocket = headSocket;
            chestCoreSocket = chestSocket;
            rightHandSocket = handSocket;
            weaponTipSocket = handSocket != null ? handSocket : transform;
            feetGroundSocket = transform;

            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _originalScale = transform.localScale;
            ResolveReferences();

            // Never call renderer.material in EditMode!
            if (Application.isPlaying)
                CacheMaterialsRuntime();
        }

        private void AutoBindHumanoidSockets()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.isHuman)
            {
                if (rightHandSocket == null) rightHandSocket = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (leftHandSocket == null) leftHandSocket = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (chestCoreSocket == null) chestCoreSocket = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
                if (headAuraSocket == null) headAuraSocket = _animator.GetBoneTransform(HumanBodyBones.Head);
            }
            if (feetGroundSocket == null) feetGroundSocket = transform;
            if (weaponTipSocket == null) weaponTipSocket = rightHandSocket != null ? rightHandSocket : transform;
        }

        public void TriggerCastAnimation(CastArchetype archetype)
        {
            if (archetype == CastArchetype.UltimatePose)
            {
                TriggerFacialExpression(FacialMood.UltDecree, 2.6f);
                AddSpringImpulse(transform.forward * 2.4f + Vector3.up * 1.4f);
            }
            else
            {
                TriggerFacialExpression(FacialMood.CombatFocus, 1.25f);
                AddSpringImpulse(transform.forward * 1.8f + Vector3.up * 0.6f);
            }

            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            string trigger = archetype switch
            {
                CastArchetype.WeaponSweep => "Cast_WeaponSweep",
                CastArchetype.ChannelCast => "Cast_ChannelCast",
                CastArchetype.GroundSlam => "Cast_WeaponSweep",
                CastArchetype.SelfBuffStance => "Cast_ChannelCast",
                CastArchetype.UltimatePose => "Cast_UltimatePose",
                _ => "Cast_MeleeStrike"
            };
            _animator.SetTrigger(trigger);
        }

        public void SetDashing(bool dashing)
        {
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetBool("IsDashing", dashing);
        }

        public void TriggerHitReactAnim()
        {
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger("HitReact");
        }

        private void CacheMaterialsRuntime()
        {
            if (bodyRenderer == null)
                bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>();

            if (_bodyMatInstances.Count == 0)
            {
                SkinnedMeshRenderer[] allSmrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (allSmrs != null && allSmrs.Length > 0)
                {
                    foreach (SkinnedMeshRenderer s in allSmrs)
                    {
                        if (s == null) continue;
                        Material[] mats = s.materials;
                        if (mats == null) continue;
                        foreach (Material m in mats)
                        {
                            if (m == null) continue;
                            _bodyMatInstances.Add(m);
                            if (!_ownedRuntimeMaterials.Contains(m))
                                _ownedRuntimeMaterials.Add(m);
                        }
                    }
                }
                else if (bodyRenderer != null)
                {
                    Material m = bodyRenderer.material;
                    if (m != null)
                    {
                        _bodyMatInstances.Add(m);
                        if (!_ownedRuntimeMaterials.Contains(m))
                            _ownedRuntimeMaterials.Add(m);
                    }
                }

                if (_bodyMatInstances.Count > 0)
                {
                    _bodyMatInstance = _bodyMatInstances[0];
                    _originalBodyColor = GetMatColor(_bodyMatInstance);
                    _originalBodyEmission = GetMatEmission(_bodyMatInstance);
                }
            }

            if (weaponRenderer != null && _weaponMatInstance == null)
            {
                Material[] mats = weaponRenderer.materials;
                if (mats != null && mats.Length > 0)
                {
                    _weaponMatInstance = mats[0];
                    if (!_ownedRuntimeMaterials.Contains(_weaponMatInstance))
                        _ownedRuntimeMaterials.Add(_weaponMatInstance);
                    _originalWeaponColor = GetMatColor(_weaponMatInstance);
                    _originalWeaponEmission = GetMatEmission(_weaponMatInstance);

                    if (mats.Length > 1 && mats[1] != null)
                    {
                        _weaponCoreMatInstance = mats[1];
                        if (!_ownedRuntimeMaterials.Contains(_weaponCoreMatInstance))
                            _ownedRuntimeMaterials.Add(_weaponCoreMatInstance);
                        _originalCoreColor = GetMatColor(_weaponCoreMatInstance);
                    }
                }
            }
        }

        public Transform GetSocket(SocketType socket)
        {
            return socket switch
            {
                SocketType.RightHand => rightHandSocket != null ? rightHandSocket : transform,
                SocketType.LeftHand => leftHandSocket != null ? leftHandSocket : transform,
                SocketType.WeaponTip => weaponTipSocket != null ? weaponTipSocket : transform,
                SocketType.ChestCore => chestCoreSocket != null ? chestCoreSocket : transform,
                SocketType.HeadAura => headAuraSocket != null ? headAuraSocket : transform,
                _ => feetGroundSocket != null ? feetGroundSocket : transform
            };
        }

        public void SetActiveTurnHighlight(bool active)
        {
            if (selectionRingObject != null)
                selectionRingObject.SetActive(active);
        }

        public void SetTemperCoating(int temperTier)
        {
            bool active = temperTier > 0;
            if (temperAuraObject != null)
                temperAuraObject.SetActive(active);

            Color moltenGold = temperTier >= 2
                ? new Color(1.0f, 0.42f, 0.12f)
                : new Color(0.96f, 0.72f, 0.18f);

            foreach (Material bm in _bodyMatInstances)
            {
                if (bm != null && bm.HasProperty("_TemperAmount"))
                {
                    bm.SetFloat("_TemperAmount", temperTier >= 2 ? 0.95f : (temperTier == 1 ? 0.55f : 0f));
                    if (bm.HasProperty("_TemperColor"))
                        bm.SetColor("_TemperColor", moltenGold * (temperTier >= 2 ? 2.2f : 1.4f));
                }
            }

            if (_weaponMatInstance != null)
            {
                if (_weaponMatInstance.HasProperty("_TemperAmount"))
                {
                    _weaponMatInstance.SetFloat("_TemperAmount", temperTier >= 2 ? 0.95f : (temperTier == 1 ? 0.55f : 0f));
                    if (_weaponMatInstance.HasProperty("_TemperColor"))
                        _weaponMatInstance.SetColor("_TemperColor", moltenGold * (temperTier >= 2 ? 2.6f : 1.6f));
                }
                else
                {
                    SetMatColor(_weaponMatInstance, active ? moltenGold : _originalWeaponColor);
                    SetMatEmission(_weaponMatInstance, active ? moltenGold * (temperTier >= 2 ? 2.4f : 1.5f) : _originalWeaponEmission);
                }
            }

            if (_weaponCoreMatInstance != null)
            {
                Color coreTint = active ? moltenGold * (temperTier >= 2 ? 3.0f : 2.1f) : _originalCoreColor;
                SetMatColor(_weaponCoreMatInstance, coreTint);
                SetMatEmission(_weaponCoreMatInstance, coreTint);
            }
        }

        public void RefreshStateVisuals(CombatUnitRuntime unit)
        {
            if (unit == null || this == null) return;

            if (phaseShellObject != null)
                phaseShellObject.SetActive(unit.IsAlive && unit.IsPhased);

            if (shiftWingsObject != null)
                shiftWingsObject.SetActive(unit.IsAlive && unit.HasStatus(StatusType.ShiftStance));

            if (!unit.IsAlive)
            {
                if (_animator != null && _animator.runtimeAnimatorController != null)
                    _animator.SetBool("IsDead", true);
                else
                    transform.localScale = new Vector3(_originalScale.x, _originalScale.y * 0.25f, _originalScale.z);

                if (selectionRingObject != null) selectionRingObject.SetActive(false);
                SetTemperCoating(0);
            }
            else
            {
                if (_animator != null && _animator.runtimeAnimatorController != null)
                    _animator.SetBool("IsDead", false);
                transform.localScale = _originalScale;
            }
        }

        public async Awaitable PlayAttackDashAsync(Vector3 targetPosition, float durationSeconds, bool isNonContact, CancellationToken ct)
        {
            Vector3 start = _homePosition;
            Vector3 dir = targetPosition - start;
            dir.y = 0f;
            float dist = dir.magnitude;
            Vector3 dest = isNonContact || dist < 1.8f
                ? start + (dist > 0.01f ? dir.normalized * 0.45f : transform.forward * 0.45f)
                : targetPosition - (dir.normalized * 1.8f);

            float half = Mathf.Max(0.12f, durationSeconds * 0.35f);
            TriggerFacialExpression(FacialMood.CombatFocus, durationSeconds + 0.45f);
            Vector3 launchDir = dist > 0.01f ? dir.normalized : transform.forward;
            AddSpringImpulse(-launchDir * 2.6f + Vector3.up * 0.5f);
            SetDashing(true);
            await LerpPositionAsync(start, dest, half, ct);
            SetDashing(false);
        }

        public async Awaitable ReturnHomeAsync(float durationSeconds, CancellationToken ct)
        {
            await LerpPositionAsync(transform.position, _homePosition, Mathf.Max(0.12f, durationSeconds), ct);
            if (this != null) transform.rotation = _homeRotation;
        }

        public async Awaitable PlayHitReactAsync(bool wasPhased, CancellationToken battleCt)
        {
            _hitReactCts?.Cancel();
            _hitReactCts?.Dispose();
            _hitReactCts = CancellationTokenSource.CreateLinkedTokenSource(battleCt, destroyCancellationToken);
            CancellationToken ct = _hitReactCts.Token;

            try
            {
                TriggerHitReactAnim();
                TriggerFacialExpression(FacialMood.HitWince, wasPhased ? 0.35f : 0.65f);
                AddSpringImpulse(-transform.forward * (wasPhased ? 3.2f : 6.4f) + Vector3.up * 1.3f);
                Vector3 offset = -transform.forward * (wasPhased ? 0.15f : 0.45f);
                Color flash = wasPhased ? new Color(0.32f, 0.85f, 1.0f) : new Color(1.0f, 0.96f, 0.86f);
                foreach (Material bm in _bodyMatInstances)
                {
                    if (bm == null) continue;
                    if (bm.HasProperty(PropHitEffectBlend))
                    {
                        bm.SetFloat(PropHitEffectBlend, 0.88f);
                        if (bm.HasProperty(PropHitEffectColor))
                            bm.SetColor(PropHitEffectColor, flash * 2.2f);
                    }
                    else
                    {
                        SetMatEmission(bm, flash * 1.6f);
                    }
                }

                await LerpPositionAsync(_homePosition, _homePosition + offset, 0.08f, ct);
                await LerpPositionAsync(transform.position, _homePosition, 0.12f, ct);
            }
            catch (System.OperationCanceledException)
            {
                if (this != null) transform.position = _homePosition;
            }
            finally
            {
                foreach (Material bm in _bodyMatInstances)
                {
                    if (bm == null) continue;
                    if (bm.HasProperty(PropHitEffectBlend))
                        bm.SetFloat(PropHitEffectBlend, 0f);
                    SetMatEmission(bm, _originalBodyEmission);
                }
            }
        }

        private async Awaitable LerpPositionAsync(Vector3 from, Vector3 to, float seconds, CancellationToken ct)
        {
            if (seconds <= 0.001f)
            {
                if (this != null) transform.position = to;
                return;
            }

            float elapsed = 0f;
            while (elapsed < seconds)
            {
                ct.ThrowIfCancellationRequested();
                if (this == null) return;
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / seconds));
                transform.position = Vector3.Lerp(from, to, t);
                await Awaitable.NextFrameAsync(ct);
            }
            if (this != null) transform.position = to;
        }

        private static Color GetMatColor(Material mat)
        {
            if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
            if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
            return Color.white;
        }

        private static Color GetMatEmission(Material mat)
        {
            return mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
        }

        private static void SetMatColor(Material mat, Color c)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        private static void SetMatEmission(Material mat, Color emission)
        {
            if (!mat.HasProperty("_EmissionColor")) return;
            if (emission.maxColorComponent > 0.01f) mat.EnableKeyword("_EMISSION");
            else mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
    }
}
