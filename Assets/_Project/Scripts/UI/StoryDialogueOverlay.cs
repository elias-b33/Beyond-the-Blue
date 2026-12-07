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
    /// Milestone 5: Arknights / Honkai-style Expressive 2D Portrait Visual Novel Dialogue Overlay.
    /// Renders over the live 3D High-Blue Sky Sanctuary with crisp URP Toon Bust Portraits,
    /// [SPACE / CLICK] advance, instant SKIP, and zero leaked sky dim or input lock on destroy.
    /// </summary>
    public class StoryDialogueOverlay : MonoBehaviour
    {
        [SerializeField] private UiThemeAssets uiTheme;

        private static readonly Color ColBgBox = new Color(0.04f, 0.08f, 0.17f, 0.84f);
        private static readonly Color ColBgFrame = new Color(0.06f, 0.11f, 0.22f, 0.88f);
        private static readonly Color ColTextIce = new Color(0.90f, 0.95f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.80f, 0.22f, 1f);
        private static readonly Color ColSkyCyan = new Color(0.30f, 0.88f, 1.00f, 1f);

        private AnimeUiSprites _sprites;
        private TMP_FontAsset _font;
        private TMP_FontAsset _displayFont;

        public void ConfigureTheme(UiThemeAssets theme)
        {
            if (theme != null) uiTheme = theme;
        }
        private Canvas _canvas;
        private RectTransform _canvasRect;

        private GameObject _rootPanel;
        private TextMeshProUGUI _chapterTagText;
        private TextMeshProUGUI _progressText;
        private Image _accentBar;
        private TextMeshProUGUI _speakerNameText;
        private TextMeshProUGUI _speakerTitleText;
        private TextMeshProUGUI _dialogueBodyText;

        private RectTransform _leftPortraitFrame;
        private Image _leftPortraitBorder;
        private Image _leftPortraitImg;
        private TextMeshProUGUI _leftFallbackMonogram;

        private RectTransform _rightPortraitFrame;
        private Image _rightPortraitBorder;
        private Image _rightPortraitImg;
        private TextMeshProUGUI _rightFallbackMonogram;

        private StorySceneDefinition _activeScene;
        private Func<string, CharacterDefinitionSO> _heroResolver;
        private int _lineIndex;
        private int _sceneGeneration;
        private TaskCompletionSource<bool> _sceneDoneTcs;
        private Action _onCompleteCallback;
        private CombatAudioService _audio;
        private SkyArenaAtmosphereController _atmosphere;
        private bool _restoreSkyOnEnd;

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
            else if (advance) AdvanceLine();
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
            if (applySkyDim && _atmosphere != null)
                _atmosphere.SetDecreeDomainDim(scene.SkyDimAmount);

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _sceneDoneTcs = tcs;

            _rootPanel.SetActive(true);
            RenderCurrentLine();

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
            if (applySkyDim && _atmosphere != null)
                _atmosphere.SetDecreeDomainDim(scene.SkyDimAmount);

            _rootPanel.SetActive(true);
            RenderCurrentLine();
        }

        public void ShowPreviewLine(StorySceneDefinition scene, int lineIdx, Func<string, CharacterDefinitionSO> heroResolver)
        {
            EnsureBuilt();
            _activeScene = scene;
            _heroResolver = heroResolver;
            _lineIndex = Mathf.Clamp(lineIdx, 0, Mathf.Max(0, scene.Lines.Count - 1));
            _rootPanel.SetActive(true);
            RenderCurrentLine();
            Canvas.ForceUpdateCanvases();
        }

        public void HidePreview()
        {
            if (_rootPanel != null) _rootPanel.SetActive(false);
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
            RenderCurrentLine();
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
            _sceneDoneTcs?.TrySetResult(true);
            _sceneDoneTcs = null;
            if (_rootPanel != null) _rootPanel.SetActive(false);
            if (restoreSky && _atmosphere != null) _atmosphere.SetDecreeDomainDim(0f);
        }

        private void RenderCurrentLine()
        {
            if (_activeScene == null || _lineIndex < 0 || _lineIndex >= _activeScene.Lines.Count) return;
            StoryLine line = _activeScene.Lines[_lineIndex];
            CharacterDefinitionSO charDef = _heroResolver?.Invoke(line.SpeakerCharId);
            Sprite portrait = charDef != null ? charDef.PortraitSprite : null;

            _chapterTagText.text = $"{_activeScene.ChapterTag}   |   {_activeScene.SceneTitle.ToUpperInvariant()}";
            _progressText.text = $"LINE {_lineIndex + 1} / {_activeScene.Lines.Count}";
            _accentBar.color = line.AccentColor;
            _speakerNameText.text = line.SpeakerName.ToUpperInvariant();
            _speakerNameText.color = line.AccentColor;
            _speakerTitleText.text = line.SpeakerTitle;
            _dialogueBodyText.text = line.Text;

            bool isLeft = line.Side == SpeakerAlignment.LeftAlly;
            _leftPortraitFrame.gameObject.SetActive(isLeft);
            _rightPortraitFrame.gameObject.SetActive(!isLeft);

            if (isLeft)
                ApplyPortrait(_leftPortraitBorder, _leftPortraitImg, _leftFallbackMonogram, portrait, line.SpeakerName, line.AccentColor);
            else
                ApplyPortrait(_rightPortraitBorder, _rightPortraitImg, _rightFallbackMonogram, portrait, line.SpeakerName, line.AccentColor);
        }

        private static void ApplyPortrait(Image border, Image img, TextMeshProUGUI mono, Sprite sp, string name, Color accent)
        {
            border.color = accent;
            if (sp != null)
            {
                img.sprite = sp;
                img.color = Color.white;
                img.preserveAspect = true;
                img.gameObject.SetActive(true);
                mono.gameObject.SetActive(false);
            }
            else
            {
                img.gameObject.SetActive(false);
                mono.text = !string.IsNullOrEmpty(name) ? name.Substring(0, 1).ToUpperInvariant() : "?";
                mono.color = accent;
                mono.gameObject.SetActive(true);
            }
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

            var canvasGo = new GameObject("BeyondTheBlue_StoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 35;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1.0f;

            // Subtle vignette click-to-advance backdrop
            var rootGo = new GameObject("StoryRoot", typeof(RectTransform), typeof(Image), typeof(Button));
            rootGo.transform.SetParent(_canvasRect, false);
            var rootRt = rootGo.GetComponent<RectTransform>();
            StretchFull(rootRt);
            rootGo.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.05f, 0.34f);
            var bgBtn = rootGo.GetComponent<Button>();
            bgBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            bgBtn.onClick.AddListener(AdvanceLine);
            _rootPanel = rootGo;

            // Top Chapter Pill + Skip Button
            RectTransform topPill = CreatePanel("ChapterPill", rootRt, ColBgBox, new Vector2(620f, 38f));
            SetAnchored(topPill, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -16f), new Vector2(620f, 38f));
            _chapterTagText = CreateTmp("ChapterTag", topPill, "ACT 0  //  THE SILENT MERIDIAN", 14.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11.5f);
            SetAnchored(_chapterTagText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), new Vector2(-24f, 0f));

            Button skipBtn = CreatePanelButton("SkipStoryBtn", rootRt, new Color(0.06f, 0.10f, 0.18f, 0.94f), FinishScene);
            SetAnchored(skipBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -16f), new Vector2(154f, 38f));
            TextMeshProUGUI skipTxt = CreateTmp("SkipTxt", skipBtn.GetComponent<RectTransform>(), "SKIP  [ESC]", 14.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(skipTxt.rectTransform);

            // Large Left & Right Expressive URP Toon Bust Portrait Frames right above the dialogue box!
            (_leftPortraitFrame, _leftPortraitBorder, _leftPortraitImg, _leftFallbackMonogram) =
                BuildPortraitCard("LeftPortrait", rootRt, isLeft: true);
            (_rightPortraitFrame, _rightPortraitBorder, _rightPortraitImg, _rightFallbackMonogram) =
                BuildPortraitCard("RightPortrait", rootRt, isLeft: false);

            // Sleek Bottom Visual Novel Celestial Glass Dialogue Box (1140 x 186)
            RectTransform box = CreatePanel("DialogueBox", rootRt, ColBgBox, new Vector2(1140f, 186f), withGoldFiligree: true);
            SetAnchored(box, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1140f, 186f));

            _accentBar = CreateImage("AccentBar", box, null, ColGold);
            SetAnchored(_accentBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-24f, 4f));

            _speakerNameText = CreateTmp("SpeakerName", box, "SORAIA KAEL", 25f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 18f, fontOverride: _displayFont);
            SetAnchored(_speakerNameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(360f, 34f));

            _speakerTitleText = CreateTmp("SpeakerTitle", box, "Unbitten Breaker", 15f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
            SetAnchored(_speakerTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(390f, -17f), new Vector2(360f, 26f));

            _progressText = CreateTmp("ProgressTxt", box, "LINE 1 / 4", 13.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineRight);
            SetAnchored(_progressText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -17f), new Vector2(160f, 24f));

            _dialogueBodyText = CreateTmp("BodyTxt", box, "", 20f, FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 15f);
            _dialogueBodyText.lineSpacing = 8f;
            SetAnchored(_dialogueBodyText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(-56f, -72f));

            Button nextBtn = CreatePanelButton("NextLineBtn", box, new Color(0.84f, 0.52f, 0.10f, 0.98f), AdvanceLine);
            SetAnchored(nextBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 14f), new Vector2(188f, 36f));
            TextMeshProUGUI nextTxt = CreateTmp("NextTxt", nextBtn.GetComponent<RectTransform>(), "NEXT  [SPACE]  >", 14.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(nextTxt.rectTransform);

            _rootPanel.SetActive(false);
        }

        private (RectTransform frame, Image border, Image img, TextMeshProUGUI mono) BuildPortraitCard(string name, RectTransform parent, bool isLeft)
        {
            RectTransform frame = CreatePanel(name, parent, ColBgFrame, new Vector2(246f, 254f), withGoldFiligree: true);
            float xAnchor = isLeft ? 0f : 1f;
            float xOff = isLeft ? 74f : -74f;
            SetAnchored(frame, new Vector2(xAnchor, 0f), new Vector2(xAnchor, 0f), new Vector2(xAnchor, 0f), new Vector2(xOff, 212f), new Vector2(246f, 254f));

            Image border = CreateImage("Border", frame, null, ColGold);
            SetAnchored(border.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-12f, 5f));

            Image portraitImg = CreateImage("BustImg", frame, null, Color.white);
            SetAnchored(portraitImg.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(-12f, -14f));

            TextMeshProUGUI mono = CreateTmp("Monogram", frame, "K", 72f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center);
            StretchFull(mono.rectTransform);
            mono.gameObject.SetActive(false);

            frame.gameObject.SetActive(false);
            return (frame, border, portraitImg, mono);
        }

        private RectTransform CreatePanel(string name, Transform parent, Color color, Vector2 size, bool withGoldFiligree = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = (uiTheme != null && uiTheme.CelestialPanelSprite != null) ? uiTheme.CelestialPanelSprite : _sprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = color;
            if (uiTheme != null && uiTheme.CelestialGlassMat != null && color.r < 0.35f && color.g < 0.42f)
                img.material = uiTheme.CelestialGlassMat;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            if (withGoldFiligree && uiTheme != null && uiTheme.GoldFiligreeFrameSprite != null)
            {
                var rim = new GameObject("GoldFiligreeRim", typeof(RectTransform), typeof(Image));
                rim.transform.SetParent(rt, false);
                var rimImg = rim.GetComponent<Image>();
                rimImg.sprite = uiTheme.GoldFiligreeFrameSprite;
                rimImg.type = Image.Type.Sliced;
                rimImg.color = new Color(1f, 0.96f, 0.85f, 0.86f);
                rimImg.raycastTarget = false;
                StretchFull(rim.GetComponent<RectTransform>());
            }
            return rt;
        }

        private Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Button CreatePanelButton(string name, Transform parent, Color bg, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiHoverPulse));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = (uiTheme != null && uiTheme.CelestialPanelSprite != null) ? uiTheme.CelestialPanelSprite : _sprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = bg;
            if (uiTheme != null && uiTheme.CelestialGlassMat != null && bg.r < 0.35f && bg.g < 0.42f)
                img.material = uiTheme.CelestialGlassMat;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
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
            TMP_FontAsset fontOverride = null)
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
