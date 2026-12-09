using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TeamCherry.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SilksongHoldToSkip
{
    /// <summary>
    /// The picture of the hold: the text of the game's skip prompt, a thin bar below it, the cue near the end of the
    /// hold, and the confirm animation.
    /// The bar is a child of the prompt text, so it has the position, the scale and the fade of the prompt.
    /// </summary>
    internal static class SkipPromptView
    {
        // The prompt line for each language of the game. More to come after consultation.
        private static readonly Dictionary<LanguageCode, string> HoldTexts = new Dictionary<LanguageCode, string>
        {
            { LanguageCode.EN, "Hold any button to skip" }, // Not the power button!
            { LanguageCode.ZH, "按住任意按键跳过" },
        };

        private const float BarHeight = 3f;
        private const float BarGap = 5f;
        private const float TrackAlpha = 0.25f;
        // The last part of the hold leads into the confirm animation: the bar grows and goes white.
        private const float CueStart = 0.75f;
        private const float CueSwell = 1f;
        private const float CueTrackAlpha = 0.5f;
        // The confirm animation, in parts of its length: a thick bar that falls back fast, a line that spreads out
        // from the bar and fades, then the fade of the prompt.
        private const float PunchSwell = 2f;
        private const float PunchPart = 0.5f;
        private const float BurstPart = 0.7f;
        private const float BurstAlpha = 0.7f;
        private const float FadeStart = 0.5f;

        private static readonly FieldInfo TextGroupsField = AccessTools.Field(typeof(CinematicSkipPopup), "textGroups");

        private static CanvasGroup _group;
        private static Text[] _texts;
        private static Text _content;
        private static Color _textColor;
        private static RectTransform _bar;
        private static RectTransform _fill;
        private static Image _trackImage;
        private static Image _fillImage;
        private static Image _burstImage;

        private static bool _warned;
        private static string _wanted;
        private static string _wantedCustom;
        private static LanguageCode _wantedLanguage;
        private static bool _wantedKnown;
        private static string _measured;

        internal static void Attach(UIManager ui)
        {
            if (_bar != null)
                return;
            CinematicSkipPopup popup = ui.GetComponentInChildren<CinematicSkipPopup>(true);
            GameObject[] groups = popup == null || TextGroupsField == null ? null : TextGroupsField.GetValue(popup) as GameObject[];
            GameObject skipGroup = groups == null || groups.Length == 0 ? null : groups[(int)CinematicSkipPopup.Texts.Skip];
            _texts = skipGroup == null ? null : skipGroup.GetComponentsInChildren<Text>(true);
            if (_texts == null || _texts.Length == 0)
            {
                if (!_warned)
                    Plugin.Log.LogWarning("[SkipPromptView] The text of the skip prompt was not found. The hold works without the bar and the new text.");
                _warned = true;
                return;
            }

            // The last text in the hierarchy is the one that the game draws on top of its shadow.
            _content = _texts[_texts.Length - 1];
            _textColor = _content.color;
            _group = popup.GetComponent<CanvasGroup>();

            _trackImage = NewImage("HoldSkipBar", _content.rectTransform);
            _bar = _trackImage.rectTransform;
            _bar.anchorMin = _bar.anchorMax = _bar.pivot = new Vector2(0.5f, 0.5f);
            _fillImage = NewImage("Fill", _bar);
            _fill = _fillImage.rectTransform;
            _fill.anchorMin = Vector2.zero;
            _fill.offsetMin = _fill.offsetMax = Vector2.zero;
            _burstImage = NewImage("Burst", _bar);
            RectTransform burst = _burstImage.rectTransform;
            burst.anchorMin = Vector2.zero;
            burst.anchorMax = Vector2.one;
            burst.offsetMin = burst.offsetMax = Vector2.zero;
            _measured = null;
            Reset();
        }

        private static Image NewImage(string name, RectTransform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            // A UI camera draws only its own layer.
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        internal static void Show()
        {
            if (_bar == null)
                return;
            _bar.gameObject.SetActive(true);
            ApplyText();
        }

        internal static void HideBar()
        {
            if (_bar != null && _bar.gameObject.activeSelf)
                _bar.gameObject.SetActive(false);
        }

        /// <summary>The bar at zero and each changed colour back to its own value.</summary>
        internal static void Reset()
        {
            if (_bar == null)
                return;
            _fill.anchorMax = new Vector2(0f, 1f);
            _bar.localScale = Vector3.one;
            _trackImage.color = new Color(_textColor.r, _textColor.g, _textColor.b, TrackAlpha);
            _fillImage.color = _textColor;
            _burstImage.color = Color.clear;
            _burstImage.rectTransform.localScale = Vector3.one;
            _content.color = _textColor;
        }

        /// <param name="progress">The hold progress, 0 to 1.</param>
        /// <param name="confirm">The confirm animation, 0 to 1; negative when it does not play.</param>
        internal static void Render(float progress, float confirm)
        {
            if (_bar == null || _content == null)
                return;
            ApplyText();
            if (confirm < 0f)
            {
                // The cue follows the progress, so a release takes it back with the bar.
                float cue = Mathf.InverseLerp(CueStart, 1f, progress);
                cue *= cue;
                _fill.anchorMax = new Vector2(progress, 1f);
                _bar.localScale = new Vector3(1f, 1f + CueSwell * cue, 1f);
                _fillImage.color = Color.Lerp(_textColor, Color.white, cue);
                float trackAlpha = Mathf.Lerp(TrackAlpha, CueTrackAlpha, cue);
                _trackImage.color = new Color(_textColor.r, _textColor.g, _textColor.b, trackAlpha);
                _content.color = Color.Lerp(_textColor, Color.white, cue);
                return;
            }

            // The confirm continues from the end of the cue: the bar and the text are white, and the bar falls back to
            // the height that the cue gave it.
            float t = Mathf.Clamp01(confirm);
            float punch = 1f - Mathf.Clamp01(t / PunchPart);
            punch *= punch * punch;
            float burst = Mathf.Clamp01(t / BurstPart);
            float spread = 1f - (1f - burst) * (1f - burst);
            _fill.anchorMax = Vector2.one;
            _fillImage.color = Color.white;
            _trackImage.color = Color.clear;
            _bar.localScale = new Vector3(1f, 1f + CueSwell + PunchSwell * punch, 1f);
            _burstImage.color = new Color(1f, 1f, 1f, BurstAlpha * (1f - burst));
            _burstImage.rectTransform.localScale = new Vector3(1f + 0.35f * spread, 1f + 1.5f * spread, 1f);
            _content.color = Color.Lerp(Color.white, _textColor, Mathf.Clamp01(t / FadeStart));
            if (_group != null)
                _group.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeStart, 1f, t));
        }

        // The game writes its own text again at each activation of the prompt and at a language change.
        private static void ApplyText()
        {
            string wanted = WantedText();
            if (wanted != null)
            {
                for (int i = 0; i < _texts.Length; i++)
                {
                    if (_texts[i] != null && _texts[i].text != wanted)
                        _texts[i].text = wanted;
                }
            }
            if (_content.text != _measured)
            {
                _measured = _content.text;
                Layout();
            }
        }

        // Null keeps the text of the game.
        private static string WantedText()
        {
            string custom = Plugin.PromptText.Value;
            LanguageCode language = Language.CurrentLanguage();
            if (_wantedKnown && custom == _wantedCustom && language == _wantedLanguage)
                return _wanted;
            _wantedKnown = true;
            _wantedCustom = custom;
            _wantedLanguage = language;

            if (!string.IsNullOrWhiteSpace(custom))
                _wanted = custom.Trim();
            else if (HoldTexts.TryGetValue(language, out string text))
                _wanted = text;
            else if (Language.Has("BUTTON_DESC_HOLD", "Prompts") && Language.Has("TEXT_SKIP_PROMPT", "MainMenu"))
                // A language without a line: the game's word for "Hold" goes before its own prompt line.
                _wanted = Language.Get("BUTTON_DESC_HOLD", "Prompts") + ": " + Language.Get("TEXT_SKIP_PROMPT", "MainMenu");
            else
                _wanted = null;
            return _wanted;
        }

        // The bar has the width of the text line and sits below it, for each alignment of the text.
        private static void Layout()
        {
            Rect rect = _content.rectTransform.rect;
            float width = Mathf.Min(_content.preferredWidth, rect.width);
            float height = Mathf.Min(_content.preferredHeight, rect.height);
            int column = (int)_content.alignment % 3;
            int row = (int)_content.alignment / 3;
            float x = (column - 1) * (rect.width - width) * 0.5f;
            float y = (1 - row) * (rect.height - height) * 0.5f - height * 0.5f - BarGap;
            _bar.sizeDelta = new Vector2(width, BarHeight);
            _bar.anchoredPosition = new Vector2(x, y);
        }
    }
}
