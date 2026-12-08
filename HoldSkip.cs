using System;
using GlobalEnums;
using InControl;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilksongHoldToSkip
{
    /// <summary>
    /// Replaces the game's two-press skip with one hold. Only the input of SKIP_PROMPT changes: the skip itself is
    /// still GameManager.SkipCutscene, and the other skip modes keep the game's input.
    /// </summary>
    internal static class HoldSkip
    {
        private enum Phase
        {
            Hidden,
            Idle,
            Holding,
            Confirm
        }

        // Equal to the time that the game keeps its prompt after a press.
        private const float IdleSeconds = 3f;
        // Shorter than the half second that CutsceneHelper.Skip waits before it loads the next scene.
        private const float ConfirmSeconds = 0.3f;
        private const float DrainPerSecond = 3f;

        internal static bool Ready;

        // Every key Unity knows. I wouldn't try the Clear CMOS button on the motherboard if I were you.
        private static readonly KeyCode[] Keys = (KeyCode[])Enum.GetValues(typeof(KeyCode));

        private static Phase _phase;
        private static float _held;
        private static float _shown;
        private static float _timer;
        private static int _inputFrame;
        private static KeyCode _key;
        private static InputControl _control;

        private static bool Enabled => Ready && Plugin.HoldToSkip.Value;

        // Returns false to replace the game's input for this frame.
        internal static bool BeforeCutsceneInput(InputHandler __instance)
        {
            if (!Enabled || __instance == null || __instance.SkipMode != SkipPromptMode.SKIP_PROMPT)
                return true;
            GameManager gm = GameManager.UnsafeInstance;
            if (gm == null || gm.ui == null)
                return true;
            if (__instance.skippingCutscene || _phase == Phase.Confirm)
                return false;

            _inputFrame = Time.frameCount;
            float seconds = Plugin.HoldSeconds.Value;
            if (_phase == Phase.Holding)
            {
                if (!SourceHeld())
                {
                    Release();
                    return false;
                }
                _held += Time.unscaledDeltaTime;
                if (_held >= seconds)
                    Complete(__instance, gm);
                return false;
            }

            InputDevice pad = __instance.gameController;
            if (!Input.anyKeyDown && (pad == null || !pad.AnyButtonWasPressed))
                return false;

            if (_phase == Phase.Hidden)
                Plugin.Log.LogInfo($"[HoldSkip] Hold prompt shown in {SceneManager.GetActiveScene().name} ({seconds:0.##} s).");
            gm.ui.ShowCutscenePrompt(CinematicSkipPopup.Texts.Skip);
            SkipPromptView.Attach(gm.ui);
            SkipPromptView.Show();
            if (CaptureSource(pad))
            {
                _phase = Phase.Holding;
                // A new hold continues from the level that the bar shows.
                _held = _shown * seconds;
            }
            else
            {
                Release();
            }
            return false;
        }

        // GameManager.SkipCutscene hides the prompt at once. The confirm animation needs it for a moment longer.
        internal static bool BeforeHidePrompt(bool isInstant, Action onEnd)
        {
            if (_phase == Phase.Hidden)
                return true;
            if (_phase == Phase.Confirm)
            {
                if (!isInstant)
                    return true;
                if (onEnd != null)
                    onEnd();
                return false;
            }
            _phase = Phase.Hidden;
            _shown = 0f;
            SkipPromptView.Reset();
            return true;
        }

        // Runs after the game's Update and its coroutines, so the alpha of the confirm animation is the last write.
        internal static void LateTick()
        {
            if (!Enabled)
                SkipPromptView.HideBar();
            if (_phase == Phase.Hidden)
                return;

            float dt = Time.unscaledDeltaTime;
            switch (_phase)
            {
                case Phase.Holding:
                    // No input call this frame: the game stopped the cutscene input (a mode change, a pause).
                    if (_inputFrame != Time.frameCount)
                        Release();
                    else
                        _shown = Mathf.Clamp01(_held / Plugin.HoldSeconds.Value);
                    break;
                case Phase.Idle:
                    _shown = Mathf.MoveTowards(_shown, 0f, DrainPerSecond * dt);
                    _timer += dt;
                    if (_timer >= IdleSeconds)
                    {
                        _phase = Phase.Hidden;
                        _shown = 0f;
                        SkipPromptView.Reset();
                        HidePrompt(false);
                        return;
                    }
                    break;
                case Phase.Confirm:
                    _timer += dt;
                    if (_timer >= ConfirmSeconds)
                    {
                        _phase = Phase.Hidden;
                        _shown = 0f;
                        SkipPromptView.Reset();
                        HidePrompt(true);
                        return;
                    }
                    break;
            }
            SkipPromptView.Render(_shown, _phase == Phase.Confirm ? _timer / ConfirmSeconds : -1f);
        }

        private static void Release()
        {
            _phase = Phase.Idle;
            _timer = 0f;
        }

        private static void Complete(InputHandler input, GameManager gm)
        {
            // Set the phase first: SkipCutscene hides the prompt in the same call.
            _phase = Phase.Confirm;
            _timer = 0f;
            _shown = 1f;
            Plugin.Log.LogInfo($"[HoldSkip] Hold complete in {SceneManager.GetActiveScene().name}.");
            input.skippingCutscene = true;
            gm.SkipCutscene();
        }

        private static void HidePrompt(bool isInstant)
        {
            GameManager gm = GameManager.UnsafeInstance;
            if (gm != null && gm.ui != null)
                gm.ui.HideCutscenePrompt(isInstant);
        }

        // The hold follows the one key or button of the press. A key held from before the prompt does not count.
        private static bool CaptureSource(InputDevice pad)
        {
            _control = null;
            _key = KeyCode.None;
            if (pad != null)
            {
                int count = pad.Controls.Count;
                for (int i = 0; i < count; i++)
                {
                    InputControl control = pad.Controls[i];
                    if (control != null && control.IsButton && control.WasPressed)
                    {
                        _control = control;
                        return true;
                    }
                }
            }
            for (int i = 0; i < Keys.Length; i++)
            {
                if (Keys[i] != KeyCode.None && Input.GetKeyDown(Keys[i]))
                {
                    _key = Keys[i];
                    return true;
                }
            }
            return false;
        }

        private static bool SourceHeld()
        {
            return _control != null ? _control.IsPressed : Input.GetKey(_key);
        }
    }
}
