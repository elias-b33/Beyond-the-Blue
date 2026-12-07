using System;
using System.Threading;
using System.Threading.Tasks;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Data;
using BeyondTheBlue.Story;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Phase 4 AAA Visual Novel Cutout Dialogue Overlay (Honkai: Star Rail / Genshin / WuWa presentation).
    /// Renders large zero-box transparent character cutouts flowing into a full-width borderless
    /// sapphire-midnight gradient ribbon with simultaneous active + dimmed opposing speakers,
    /// tapered antique-gold hairline, dynamic speaker-name + subheader title layout, typewriter reveal,
    /// bobbing golden advance chevron, and zero leaked sky dim or input lock on destroy.
    /// </summary>
    public class StoryDialogueOverlay : MonoBehaviour
    {
        [SerializeField] private UiThemeAssets uiTheme;

        private static readonly Color ColRibbonDeep = new Color(0.025f, 0.055f, 0.135f, 0.96f);
        private static readonly Color ColRibbonLowerDepth = new Color(0.015f, 0.035f, 0.095f, 0.88f);
        private static readonly Color ColTextIce = new Color(0.92f, 0.96f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.80f, 0.24f, 1f);
        private static readonly Color ColGoldSoft = new Color(0.96f, 0.85f, 0.54f, 1f);
        private static readonly Color ColSkyCyan = new Color(0.46f, 0.90f, 1.00f, 1f);
        private static readonly Color ColOutlineNavy = new Color(0.02f, 0.04f, 0.10f, 0.94f);
        private static readonly Color ColSpeakerDimmed = new Color(0.54f, 0.58f, 0.68f, 0.85f);

        private const float CutoutWidth = 380f;
        private const float CutoutHeight = 460f;
        private const float CutoutBaseY = 98f;
        private const float CutoutBaseX = 236f;
        private const float ActiveSlideInPx = 18f;
        private const float ActiveScale = 1.00f;
        private const float DimmedScale = 0.94f;
        private const float RibbonHeight = 252f;
        private const float TypewriterCharsPerSecond = 56f;

        private AnimeUiSprites _sprites;
        private TMP_FontAsset _font;
        private TMP_FontAsset _displayFont;
        private TMP_FontAsset _subheaderFont;
        private TMP_FontAsset _numericFont;

        public void ConfigureTheme(UiThemeAssets theme)
        {
            if (theme != null) uiTheme = theme;
        }

        private Canvas _canvas;
        private RectTransform _canvasRect;

        private GameObject _rootPanel;
        private RectTransform _speakersLayer;
        private TextMeshProUGUI _chapterTagText;
        private TextMeshProUGUI _progressText;
        private Image _accentBar;
        private TextMeshProUGUI _speakerNameText;
        private Image _speakerDiamondPip;
        private TextMeshProUGUI _speakerTitleText;
        private TextMeshProUGUI _dialogueBodyText;

        private RectTransform _advanceChevronRect;
        private Vector2 _advanceChevronBasePos;

        private SpeakerCutoutSlot _leftSlot;
        private SpeakerCutoutSlot _rightSlot;

        private StorySceneDefinition _activeScene;
        private Func<string, CharacterDefinitionSO> _heroResolver;
        private int _lineIndex;
        private int _sceneGeneration;
        private TaskCompletionSource<bool> _sceneDoneTcs;
        private Action _onCompleteCallback;
        private CombatAudioService _audio;
        private SkyArenaAtmosphereController _atmosphere;
        private bool _restoreSkyOnEnd;

        // Typewriter state
        private float _typewriterElapsed;
        private int _totalVisibleChars;
        private bool _isTyping;

        private sealed class SpeakerCutoutSlot
        {
            public bool IsLeft;
            public RectTransform Root;
            public Image CutoutImg;
            public TextMeshProUGUI FallbackMonogram;
            public bool HasSpeaker;
            public string SpeakerCharId;
            public bool IsActive;
            public Color CurrentColor;
            public Color TargetColor;
            public float CurrentScale;
            public float TargetScale;
            public float CurrentX;
            public float TargetX;
        }

        public bool IsPlaying => _rootPanel != null && _rootPanel.activeSelf;
        public Canvas StoryCanvas => _canvas;

        private void Awake()
        {
            ResolveServices();
        }

        private void ResolveServices()
        {
            if (_audio == null)
            {
                _audio = GetComponent<CombatAudioService>();
                if (_audio == null) _audio = FindAnyObjectByType<CombatAudioService>();
            }
            if (_atmosphere == null)
                _atmosphere = FindAnyObjectByType<SkyArenaAtmosphereController>();
        }

        private void OnDestroy()
        {
            _sceneDoneTcs?.TrySetCanceled();
            _sceneDoneTcs = null;
            if (_canvas != null)
            {
                if (Application.isPlaying) Destroy(_canvas.gameObject);
                else DestroyImmediate(_canvas.gameObject);
                _canvas = null;
            }
            _sprites?.Dispose();
            _sprites = null;
        }

        private void Update()
        {
            if (!IsPlaying || _activeScene == null) return;

            float dt = Time.unscaledDeltaTime;
            UpdateTypewriter(dt);
            UpdateSpeakerTransitions(dt);
            UpdateAdvanceChevronBob();

            bool advance = false;
            bool skip = false;
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                advance = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
                skip = kb.escapeKey.wasPressedThisFrame;
            }
#else
            advance = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
            skip = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (skip) FinishScene();
            else if (advance) HandleAdvanceInput();
        }

        public async Awaitable PlaySceneAsync(
            StorySceneDefinition scene,
            Func<string, CharacterDefinitionSO> heroResolver,
            bool applySkyDim,
            CancellationToken ct)
        {
            if (scene == null || scene.Lines == null || scene.Lines.Count == 0) return;

            ResolveServices();
            EnsureBuilt();
            FinishSceneSilent();

            int myGen = ++_sceneGeneration;
            _activeScene = scene;
            _heroResolver = heroResolver;
            _lineIndex = 0;
            _restoreSkyOnEnd = applySkyDim;
            ResetSpeakerSlots();

            if (applySkyDim && _atmosphere != null)
                _atmosphere.SetDecreeDomainDim(scene.SkyDimAmount);

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _sceneDoneTcs = tcs;

            _rootPanel.SetActive(true);
            RenderCurrentLine(instantReveal: false, snapSpeakers: false);

            using (ct.Register(() => tcs.TrySetCanceled()))
            {
                try
                {
                    await tcs.Task;
                }
                finally
                {
                    if (myGen == _sceneGeneration)
                    {
                        if (_sceneDoneTcs == tcs) _sceneDoneTcs = null;
                        _activeScene = null;
                        _restoreSkyOnEnd = false;
                        if (_rootPanel != null) _rootPanel.SetActive(false);
                        if (applySkyDim && _atmosphere != null)
                            _atmosphere.SetDecreeDomainDim(0f);
                    }
                }
            }
        }

        public void PlaySceneFireAndForget(
            StorySceneDefinition scene,
            Func<string, CharacterDefinitionSO> heroResolver,
            bool applySkyDim,
            Action onComplete = null)
        {
            if (scene == null || scene.Lines == null || scene.Lines.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            ResolveServices();
            EnsureBuilt();
            FinishSceneSilent();

            _sceneGeneration++;
            _activeScene = scene;
            _heroResolver = heroResolver;
            _lineIndex = 0;
            _onCompleteCallback = onComplete;
            _restoreSkyOnEnd = applySkyDim;
            ResetSpeakerSlots();

            if (applySkyDim && _atmosphere != null)
                _atmosphere.SetDecreeDomainDim(scene.SkyDimAmount);

            _rootPanel.SetActive(true);
            RenderCurrentLine(instantReveal: false, snapSpeakers: false);
        }

        public void ShowPreviewLine(StorySceneDefinition scene, int lineIdx, Func<string, CharacterDefinitionSO> heroResolver)
        {
            if (scene == null || scene.Lines == null || scene.Lines.Count == 0) return;

            EnsureBuilt();
            _activeScene = scene;
            _heroResolver = heroResolver;
            _lineIndex = Mathf.Clamp(lineIdx, 0, scene.Lines.Count - 1);
            ResetSpeakerSlots();

            // Populate the most recent opposing-side speaker from earlier lines so batch preview captures
            // showcase simultaneous active + dimmed dual-speaker staging cleanly!
            StoryLine currentLine = scene.Lines[_lineIndex];
            for (int i = _lineIndex - 1; i >= 0; i--)
            {
                StoryLine prev = scene.Lines[i];
                if (prev != null && prev.Side != currentLine.Side)
                {
                    SpeakerCutoutSlot prevSlot = prev.Side == SpeakerAlignment.LeftAlly ? _leftSlot : _rightSlot;
                    PopulateSpeakerSlot(prevSlot, prev, isActive: false, snapImmediate: true);
                    break;
                }
            }

            _rootPanel.SetActive(true);
            RenderCurrentLine(instantReveal: true, snapSpeakers: true);
            Canvas.ForceUpdateCanvases();
        }

        public void HidePreview()
        {
            if (_rootPanel != null) _rootPanel.SetActive(false);
        }

        private void HandleAdvanceInput()
        {
            if (_activeScene == null) { FinishScene(); return; }

            // First press while typewriter is still streaming completes the current line cleanly
            if (_isTyping)
            {
                CompleteTypewriterImmediate();
                return;
            }

            AdvanceLine();
        }

        private void AdvanceLine()
        {
            if (_activeScene == null) { FinishScene(); return; }
            if (_audio != null) _audio.PlayUiClick();
            _lineIndex++;
            if (_lineIndex >= _activeScene.Lines.Count)
            {
                FinishScene();
                return;
            }
            RenderCurrentLine(instantReveal: false, snapSpeakers: false);
        }

        private void FinishScene()
        {
            if (_audio != null) _audio.PlayUiClick();
            Action cb = _onCompleteCallback;
            TaskCompletionSource<bool> tcs = _sceneDoneTcs;
            bool restoreSky = _restoreSkyOnEnd;

            _sceneGeneration++;
            _activeScene = null;
            _onCompleteCallback = null;
            _sceneDoneTcs = null;
            _restoreSkyOnEnd = false;
            _isTyping = false;

            if (_rootPanel != null) _rootPanel.SetActive(false);
            if (restoreSky && _atmosphere != null) _atmosphere.SetDecreeDomainDim(0f);

            tcs?.TrySetResult(true);
            cb?.Invoke();
        }

        private void FinishSceneSilent()
        {
            bool restoreSky = _restoreSkyOnEnd;
            _sceneGeneration++;
            _activeScene = null;
            _onCompleteCallback = null;
            _restoreSkyOnEnd = false;
            _isTyping = false;
            _sceneDoneTcs?.TrySetResult(true);
            _sceneDoneTcs = null;
            if (_rootPanel != null) _rootPanel.SetActive(false);
            if (restoreSky && _atmosphere != null) _atmosphere.SetDecreeDomainDim(0f);
        }

        private void ResetSpeakerSlots()
        {
            ResetSlot(_leftSlot);
            ResetSlot(_rightSlot);
        }

        private static void ResetSlot(SpeakerCutoutSlot slot)
        {
            if (slot == null) return;
            slot.HasSpeaker = false;
            slot.SpeakerCharId = null;
            slot.IsActive = false;
            slot.CurrentColor = ColSpeakerDimmed;
            slot.TargetColor = ColSpeakerDimmed;
            slot.CurrentScale = DimmedScale;
            slot.TargetScale = DimmedScale;
            float baseX = slot.IsLeft ? CutoutBaseX : -CutoutBaseX;
            slot.CurrentX = baseX;
            slot.TargetX = baseX;
            if (slot.Root != null)
            {
                slot.Root.anchoredPosition = new Vector2(baseX, CutoutBaseY);
                slot.Root.localScale = Vector3.one * DimmedScale;
                slot.Root.gameObject.SetActive(false);
            }
        }

        private void RenderCurrentLine(bool instantReveal, bool snapSpeakers)
        {
            if (_activeScene == null || _lineIndex < 0 || _lineIndex >= _activeScene.Lines.Count) return;
            StoryLine line = _activeScene.Lines[_lineIndex];

            // Top-left borderless floating chapter title
            _chapterTagText.text = $"{_activeScene.ChapterTag}   |   {_activeScene.SceneTitle.ToUpperInvariant()}";
            _progressText.text = $"{_lineIndex + 1} / {_activeScene.Lines.Count}";

            if (_accentBar != null)
                _accentBar.color = new Color(line.AccentColor.r, line.AccentColor.g, line.AccentColor.b, 0.92f);

            // Dynamic Speaker Name + Diamond Pip + Subheader Title layout (zero hardcoded gap!)
            string speakerUpper = string.IsNullOrWhiteSpace(line.SpeakerName)
                ? "WAYFARER"
                : line.SpeakerName.ToUpperInvariant();
            _speakerNameText.text = speakerUpper;
            _speakerNameText.color = line.AccentColor;
            _speakerNameText.ForceMeshUpdate();

            float nameWidth = Mathf.Clamp(_speakerNameText.preferredWidth, 48f, 520f);
            _speakerNameText.rectTransform.sizeDelta = new Vector2(nameWidth + 6f, 36f);

            bool hasTitle = !string.IsNullOrWhiteSpace(line.SpeakerTitle);
            if (_speakerDiamondPip != null)
            {
                _speakerDiamondPip.gameObject.SetActive(hasTitle);
                if (hasTitle)
                {
                    _speakerDiamondPip.color = ColGold;
                    _speakerDiamondPip.rectTransform.anchoredPosition = new Vector2(nameWidth + 16f, -24f);
                }
            }

            if (_speakerTitleText != null)
            {
                _speakerTitleText.gameObject.SetActive(hasTitle);
                if (hasTitle)
                {
                    _speakerTitleText.text = line.SpeakerTitle;
                    float titleX = nameWidth + 34f;
                    float maxTitleWidth = Mathf.Max(140f, 880f - titleX);
                    _speakerTitleText.rectTransform.anchoredPosition = new Vector2(titleX, -24f);
                    _speakerTitleText.rectTransform.sizeDelta = new Vector2(maxTitleWidth, 26f);
                }
            }

            // Dialogue body + typewriter reveal
            _dialogueBodyText.text = line.Text ?? string.Empty;
            _dialogueBodyText.ForceMeshUpdate();
            _totalVisibleChars = _dialogueBodyText.textInfo != null
                ? _dialogueBodyText.textInfo.characterCount
                : _dialogueBodyText.text.Length;

            if (instantReveal || !Application.isPlaying)
            {
                CompleteTypewriterImmediate();
            }
            else
            {
                _typewriterElapsed = 0f;
                _isTyping = _totalVisibleChars > 0;
                _dialogueBodyText.maxVisibleCharacters = _isTyping ? 1 : int.MaxValue;
            }

            // Simultaneous Active + Dimmed Previous Speaker Cutouts
            bool isLeft = line.Side == SpeakerAlignment.LeftAlly;
            SpeakerCutoutSlot activeSlot = isLeft ? _leftSlot : _rightSlot;
            SpeakerCutoutSlot opposingSlot = isLeft ? _rightSlot : _leftSlot;

            PopulateSpeakerSlot(activeSlot, line, isActive: true, snapImmediate: snapSpeakers || !Application.isPlaying);

            if (opposingSlot != null && opposingSlot.HasSpeaker)
                SetSlotActiveState(opposingSlot, isActive: false, isFreshEntry: false, snapImmediate: snapSpeakers || !Application.isPlaying);
            else if (opposingSlot != null && opposingSlot.Root != null)
                opposingSlot.Root.gameObject.SetActive(false);

            // Bring active speaker cutout cleanly to the front of the speakers layer
            if (activeSlot != null && activeSlot.Root != null)
                activeSlot.Root.SetAsLastSibling();
        }

        private void PopulateSpeakerSlot(SpeakerCutoutSlot slot, StoryLine line, bool isActive, bool snapImmediate)
        {
            if (slot == null || line == null) return;

            CharacterDefinitionSO charDef = _heroResolver?.Invoke(line.SpeakerCharId);
            Sprite cutout = charDef != null
                ? (charDef.SplashCutoutSprite != null ? charDef.SplashCutoutSprite : charDef.PortraitSprite)
                : null;

            bool isNewCharacter = !slot.HasSpeaker || !string.Equals(slot.SpeakerCharId, line.SpeakerCharId, StringComparison.Ordinal);
            slot.HasSpeaker = true;
            slot.SpeakerCharId = line.SpeakerCharId;
            slot.Root.gameObject.SetActive(true);

            if (cutout != null)
            {
                slot.CutoutImg.sprite = cutout;
                slot.CutoutImg.preserveAspect = true;
                slot.CutoutImg.gameObject.SetActive(true);
                slot.FallbackMonogram.gameObject.SetActive(false);
            }
            else
            {
                slot.CutoutImg.gameObject.SetActive(false);
                slot.FallbackMonogram.text = !string.IsNullOrEmpty(line.SpeakerName)
                    ? line.SpeakerName.Substring(0, 1).ToUpperInvariant()
                    : "?";
                slot.FallbackMonogram.color = new Color(line.AccentColor.r, line.AccentColor.g, line.AccentColor.b, 0.85f);
                slot.FallbackMonogram.gameObject.SetActive(true);
            }

            SetSlotActiveState(slot, isActive, isFreshEntry: isNewCharacter, snapImmediate: snapImmediate);
        }

        private static void SetSlotActiveState(SpeakerCutoutSlot slot, bool isActive, bool isFreshEntry, bool snapImmediate)
        {
            if (slot == null || slot.Root == null) return;

            slot.IsActive = isActive;
            float baseX = slot.IsLeft ? CutoutBaseX : -CutoutBaseX;
            float inwardDir = slot.IsLeft ? 1f : -1f;

            slot.TargetColor = isActive ? Color.white : ColSpeakerDimmed;
            slot.TargetScale = isActive ? ActiveScale : DimmedScale;
            slot.TargetX = isActive ? (baseX + inwardDir * ActiveSlideInPx) : baseX;

            if (snapImmediate)
            {
                slot.CurrentColor = slot.TargetColor;
                slot.CurrentScale = slot.TargetScale;
                slot.CurrentX = slot.TargetX;
                ApplySlotVisuals(slot);
            }
            else if (isActive && isFreshEntry)
            {
                // Start +18px outward so the newly entering active speaker glides smoothly inward
                slot.CurrentX = baseX;
                slot.CurrentScale = 0.96f;
                slot.CurrentColor = new Color(1f, 1f, 1f, 0.05f);
                ApplySlotVisuals(slot);
            }
        }

        private static void ApplySlotVisuals(SpeakerCutoutSlot slot)
        {
            if (slot == null || slot.Root == null) return;
            slot.Root.anchoredPosition = new Vector2(slot.CurrentX, CutoutBaseY);
            slot.Root.localScale = Vector3.one * slot.CurrentScale;
            if (slot.CutoutImg != null && slot.CutoutImg.gameObject.activeSelf)
                slot.CutoutImg.color = slot.CurrentColor;
        }

        private void UpdateSpeakerTransitions(float dt)
        {
            float t = 1f - Mathf.Exp(-12f * dt);
            TickSlotTransition(_leftSlot, t);
            TickSlotTransition(_rightSlot, t);
        }

        private static void TickSlotTransition(SpeakerCutoutSlot slot, float t)
        {
            if (slot == null || !slot.HasSpeaker || slot.Root == null || !slot.Root.gameObject.activeSelf) return;

            slot.CurrentX = Mathf.Lerp(slot.CurrentX, slot.TargetX, t);
            slot.CurrentScale = Mathf.Lerp(slot.CurrentScale, slot.TargetScale, t);
            slot.CurrentColor = Color.Lerp(slot.CurrentColor, slot.TargetColor, t);
            ApplySlotVisuals(slot);
        }

        private void UpdateTypewriter(float dt)
        {
            if (!_isTyping || _dialogueBodyText == null) return;

            _typewriterElapsed += dt;
            int visible = Mathf.FloorToInt(_typewriterElapsed * TypewriterCharsPerSecond) + 1;
            if (visible >= _totalVisibleChars)
            {
                CompleteTypewriterImmediate();
            }
            else
            {
                _dialogueBodyText.maxVisibleCharacters = visible;
            }
        }

        private void CompleteTypewriterImmediate()
        {
            _isTyping = false;
            if (_dialogueBodyText != null)
                _dialogueBodyText.maxVisibleCharacters = int.MaxValue;
        }

        private void UpdateAdvanceChevronBob()
        {
            if (_advanceChevronRect == null) return;
            float bob = _isTyping ? 0f : Mathf.Sin(Time.unscaledTime * 4.4f) * 3.5f;
            _advanceChevronRect.anchoredPosition = new Vector2(_advanceChevronBasePos.x, _advanceChevronBasePos.y + bob);
        }

        private void EnsureBuilt()
        {
            if (_canvas != null) return;
            _sprites = new AnimeUiSprites();

            TMP_FontAsset fallbackFont = TMP_Settings.defaultFontAsset != null
                ? TMP_Settings.defaultFontAsset
                : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            _font = (uiTheme != null && uiTheme.BodyFont != null) ? uiTheme.BodyFont : fallbackFont;
            _displayFont = (uiTheme != null && uiTheme.DisplayFont != null) ? uiTheme.DisplayFont : _font;
            _subheaderFont = (uiTheme != null && uiTheme.SubheaderFont != null) ? uiTheme.SubheaderFont : _font;
            _numericFont = (uiTheme != null && uiTheme.NumericFont != null) ? uiTheme.NumericFont : _font;

            var canvasGo = new GameObject("BeyondTheBlue_StoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 35;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1.0f;

            // Subtle click-to-advance backdrop scrim (keeps live 3D sunlit High-Blue sky clear behind speakers!)
            var rootGo = new GameObject("StoryRoot", typeof(RectTransform), typeof(Image), typeof(Button));
            rootGo.transform.SetParent(_canvasRect, false);
            var rootRt = rootGo.GetComponent<RectTransform>();
            StretchFull(rootRt);
            rootGo.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.06f, 0.22f);
            var bgBtn = rootGo.GetComponent<Button>();
            bgBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            bgBtn.onClick.AddListener(HandleAdvanceInput);
            _rootPanel = rootGo;

            // Layer 1 (BEHIND ribbon): Large 380x460 Zero-Box Transparent Character Cutouts
            var speakersGo = new GameObject("CutoutSpeakersLayer", typeof(RectTransform));
            speakersGo.transform.SetParent(rootRt, false);
            _speakersLayer = speakersGo.GetComponent<RectTransform>();
            StretchFull(_speakersLayer);

            _leftSlot = BuildCutoutSlot("LeftSpeakerCutout", _speakersLayer, isLeft: true);
            _rightSlot = BuildCutoutSlot("RightSpeakerCutout", _speakersLayer, isLeft: false);

            // Layer 2: Full-Width (100% x 228px) Borderless Cinematic Bottom Gradient Ribbon
            var ribbonGo = new GameObject("DialogueGradientRibbon", typeof(RectTransform), typeof(Image));
            ribbonGo.transform.SetParent(rootRt, false);
            RectTransform ribbonRt = ribbonGo.GetComponent<RectTransform>();
            SetAnchored(ribbonRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, RibbonHeight));
            Image ribbonImg = ribbonGo.GetComponent<Image>();
            ribbonImg.sprite = AnimeUiSprites.SoftVerticalGradient;
            ribbonImg.color = ColRibbonDeep;
            ribbonImg.raycastTarget = false;

            // Secondary lower grounding scrim inside bottom 204px for rock-solid white dialogue & speaker name legibility
            Image lowerScrim = CreateImage("RibbonLowerDepth", ribbonRt, AnimeUiSprites.SoftVerticalGradient, ColRibbonLowerDepth);
            SetAnchored(lowerScrim.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 206f));

            // Single razor-thin tapered golden hairline crowning the readable ribbon crest
            BuildTaperedGoldenHairline(ribbonRt, topOffsetY: -62f);

            // Centered Dialogue Content Band inside full-width ribbon (1060 x 176)
            var contentGo = new GameObject("DialogueContentBand", typeof(RectTransform));
            contentGo.transform.SetParent(ribbonRt, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            SetAnchored(contentRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1060f, 176f));

            // Dynamic speaker accent hairline right under speaker name bar
            _accentBar = CreateImage("SpeakerAccentBar", contentRt, AnimeUiSprites.SoftHorizontalGradient, ColGold);
            SetAnchored(_accentBar.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -43f), new Vector2(360f, 2f));

            // Speaker Name (DisplayFont, strong dark navy SDF outline for razor contrast over portraits)
            _speakerNameText = CreateTmp("SpeakerName", contentRt, "SORAIA KAEL", 25f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, fontOverride: _displayFont, outlineWidth: 0.25f);
            SetAnchored(_speakerNameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, -22f), new Vector2(280f, 36f));

            // Crisp procedural golden diamond separator (positioned dynamically right after _speakerNameText!)
            _speakerDiamondPip = CreateImage("SpeakerDiamondPip", contentRt, _sprites.DiamondPip, ColGold);
            SetAnchored(_speakerDiamondPip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(240f, -24f), new Vector2(9f, 9f));

            // Speaker Title (SubheaderFont ?? BodyFont, positioned dynamically right after diamond pip!)
            _speakerTitleText = CreateTmp("SpeakerTitle", contentRt, "Unbitten Breaker", 15.5f, FontStyles.Normal, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f, fontOverride: _subheaderFont, outlineWidth: 0.16f);
            SetAnchored(_speakerTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(260f, -24f), new Vector2(420f, 26f));

            // Subtle Line Progress Counter top-right of dialogue band
            _progressText = CreateTmp("ProgressTxt", contentRt, "1 / 4", 12.5f, FontStyles.Bold, new Color(0.84f, 0.90f, 0.98f, 0.72f), TextAlignmentOptions.MidlineRight, fontOverride: _numericFont, outlineWidth: 0.14f);
            SetAnchored(_progressText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(0f, -24f), new Vector2(110f, 22f));

            // Main Dialogue Body (clean generous breathing room, crisp SDF readability)
            _dialogueBodyText = CreateTmp("BodyTxt", contentRt, "", 20.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 15.5f, outlineWidth: 0.14f);
            _dialogueBodyText.lineSpacing = 8f;
            SetAnchored(_dialogueBodyText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(-12f, -66f));

            // Sleek Bottom-Right Bobbing Golden Vector Chevron + Subtle "SPACE" Hint (NO heavy orange box!)
            var advanceGo = new GameObject("AdvancePrompt", typeof(RectTransform), typeof(Button));
            advanceGo.transform.SetParent(contentRt, false);
            RectTransform advRt = advanceGo.GetComponent<RectTransform>();
            SetAnchored(advRt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), new Vector2(88f, 26f));
            Button advBtn = advanceGo.GetComponent<Button>();
            advBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            advBtn.onClick.AddListener(HandleAdvanceInput);

            TextMeshProUGUI spaceHint = CreateTmp("SpaceHint", advRt, "SPACE", 11.5f, FontStyles.Bold, new Color(0.96f, 0.86f, 0.56f, 0.76f), TextAlignmentOptions.MidlineRight, fontOverride: _numericFont, outlineWidth: 0.16f);
            SetAnchored(spaceHint.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(-24f, 20f));

            Image chevronImg = CreateImage("AdvanceChevron", advRt, AnimeUiSprites.ChevronDownIcon, ColGold);
            _advanceChevronRect = chevronImg.rectTransform;
            _advanceChevronBasePos = new Vector2(-10f, 0f);
            SetAnchored(_advanceChevronRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), _advanceChevronBasePos, new Vector2(16f, 16f));

            // Layer 3: Top-Left Borderless Floating Chapter Typography (SubheaderFont ?? BodyFont + crisp drop outline!)
            var chapContainer = new GameObject("ChapterFloatingHeader", typeof(RectTransform));
            chapContainer.transform.SetParent(rootRt, false);
            RectTransform chapRt = chapContainer.GetComponent<RectTransform>();
            SetAnchored(chapRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(680f, 32f));

            Image chapTick = CreateImage("ChapterGoldTick", chapRt, null, ColGold);
            SetAnchored(chapTick.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(3f, 20f));

            _chapterTagText = CreateTmp("ChapterTag", chapRt, "ACT 0  //  THE SILENT MERIDIAN", 14.5f, FontStyles.Bold, ColGoldSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11.5f, fontOverride: _subheaderFont, outlineWidth: 0.22f);
            _chapterTagText.characterSpacing = 3.5f;
            SetAnchored(_chapterTagText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(-14f, 0f));

            // Top-Right Minimal Translucent SKIP [ESC] Button
            Button skipBtn = CreateMinimalSkipButton("SkipStoryBtn", rootRt, FinishScene);
            SetAnchored(skipBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(122f, 32f));

            _rootPanel.SetActive(false);
        }

        private SpeakerCutoutSlot BuildCutoutSlot(string name, RectTransform parent, bool isLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            float xAnchor = isLeft ? 0f : 1f;
            float baseX = isLeft ? CutoutBaseX : -CutoutBaseX;
            SetAnchored(rt, new Vector2(xAnchor, 0f), new Vector2(xAnchor, 0f), new Vector2(0.5f, 0f), new Vector2(baseX, CutoutBaseY), new Vector2(CutoutWidth, CutoutHeight));

            // Zero-box transparent character cutout image (preserveAspect = true)
            Image cutoutImg = CreateImage("CutoutBust", rt, null, Color.white);
            cutoutImg.preserveAspect = true;
            StretchFull(cutoutImg.rectTransform);

            // Borderless fallback monogram if a character has no cutout/portrait sprite assigned
            TextMeshProUGUI mono = CreateTmp("FallbackMonogram", rt, "?", 96f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, fontOverride: _displayFont, outlineWidth: 0.22f);
            SetAnchored(mono.rectTransform, new Vector2(0f, 0.35f), new Vector2(1f, 0.90f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            mono.gameObject.SetActive(false);

            go.SetActive(false);
            return new SpeakerCutoutSlot
            {
                IsLeft = isLeft,
                Root = rt,
                CutoutImg = cutoutImg,
                FallbackMonogram = mono,
                CurrentColor = ColSpeakerDimmed,
                TargetColor = ColSpeakerDimmed,
                CurrentScale = DimmedScale,
                TargetScale = DimmedScale,
                CurrentX = baseX,
                TargetX = baseX
            };
        }

        private static void BuildTaperedGoldenHairline(RectTransform ribbonRt, float topOffsetY)
        {
            // Left half: fades from center (alpha 1.0) outward to left edge (alpha 0.0) by mirroring SoftHorizontalGradient in-place around center pivot
            Image leftLine = CreateImage("GoldHairlineLeft", ribbonRt, AnimeUiSprites.SoftHorizontalGradient, new Color(1.00f, 0.84f, 0.36f, 0.86f));
            SetAnchored(leftLine.rectTransform, new Vector2(0.05f, 1f), new Vector2(0.50f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, topOffsetY), new Vector2(0f, 1.8f));
            leftLine.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

            // Right half: fades from center (alpha 1.0) outward to right edge (alpha 0.0)
            Image rightLine = CreateImage("GoldHairlineRight", ribbonRt, AnimeUiSprites.SoftHorizontalGradient, new Color(1.00f, 0.84f, 0.36f, 0.86f));
            SetAnchored(rightLine.rectTransform, new Vector2(0.50f, 1f), new Vector2(0.95f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, topOffsetY), new Vector2(0f, 1.8f));
        }

        private Button CreateMinimalSkipButton(string name, Transform parent, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiHoverPulse));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = _sprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.03f, 0.06f, 0.14f, 0.64f);

            Image topHair = CreateImage("SkipTopHair", go.transform, AnimeUiSprites.SoftHorizontalGradient, new Color(1f, 0.82f, 0.30f, 0.55f));
            SetAnchored(topHair.rectTransform, new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1.5f));

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            TextMeshProUGUI txt = CreateTmp("SkipTxt", go.transform, "SKIP  [ESC]", 12.5f, FontStyles.Bold, ColGoldSoft, TextAlignmentOptions.Center, fontOverride: _numericFont, outlineWidth: 0.16f);
            StretchFull(txt.rectTransform);
            return btn;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI CreateTmp(
            string name,
            Transform parent,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions align,
            bool wrap = false,
            float autoSizeMin = 0f,
            TMP_FontAsset fontOverride = null,
            float outlineWidth = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset chosen = fontOverride != null ? fontOverride : _font;
            if (chosen != null) tmp.font = chosen;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.extraPadding = true;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            if (autoSizeMin > 0f)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = autoSizeMin;
                tmp.fontSizeMax = fontSize;
            }
            if (outlineWidth > 0f)
            {
                tmp.outlineWidth = outlineWidth;
                tmp.outlineColor = ColOutlineNavy;
            }
            return tmp;
        }

        private static void SetAnchored(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
