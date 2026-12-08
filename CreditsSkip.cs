using System.Reflection;
using GlobalEnums;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace SilksongHoldToSkip
{
    /// <summary>
    /// Makes the credits after the endings skippable. The credits of the Extras menu have the game's own prompt and
    /// get only the hold.
    /// The patch changes only the serialized skip mode of the scene's CutsceneHelper before its Start.
    /// The credits end by CutsceneHelper.Skip (the cards) or CutsceneHelper.LoadNextScene (the scroll); a player's
    /// skip runs CutsceneHelper.Skip, so each path ends in the same scene load.
    /// </summary>
    internal static class CreditsSkip
    {
        // Equal to the wait of CutsceneHelper.Skip before it loads the next scene.
        private const float SkipFadeSeconds = 0.5f;

        internal static bool Ready;

        /// <summary>True while the armed credits helper is alive.</summary>
        internal static bool IsAlive => _helper != null;

        /// <summary>True while the armed credits helper is alive in the active scene.</summary>
        internal static bool IsArmed => _helper != null && _helper.gameObject.scene == SceneManager.GetActiveScene();

        private static readonly FieldInfo SilentSnapshotField = AccessTools.Field(typeof(CreditsHelper), "silentSnapshot");

        private static CutsceneHelper _helper;
        private static bool _endDone;

        internal static void BeforeStart(CutsceneHelper __instance)
        {
            if (!Ready || __instance == null || !Plugin.SkipEndingSequences.Value)
                return;
            // Only the two credits scenes lead to the completion screen. Their mode in the game is NOT_SKIPPABLE;
            // another mod can change it to SKIP_INSTANT before this prefix.
            if (__instance.skipMode == SkipPromptMode.SKIP_PROMPT
                || __instance.nextSceneType != CutsceneHelper.NextScene.GameCompletionScreen)
                return;

            SkipPromptMode was = __instance.skipMode;
            __instance.skipMode = SkipPromptMode.SKIP_PROMPT;
            // A locked helper sets NOT_SKIPPABLE in its Start, and nothing in the credits scene unlocks it.
            __instance.startSkipLocked = false;
            _helper = __instance;
            _endDone = false;
            CutsceneSkip.Arm(__instance.gameObject.scene.name, $"CutsceneHelper '{__instance.name}'", was);
        }

        // CreditsHelper ends with two steps that CutsceneHelper.Skip does not do: it releases the camera's forced bloom
        // and moves the audio mixer to the silent snapshot. A skip must do both. A change at the end of
        // CreditsHelper.Sequence needs the same change here.
        internal static void BeforeSkip(CutsceneHelper __instance)
        {
            if (__instance == null || __instance != _helper || !CutsceneSkip.Used || _endDone)
                return;
            _endDone = true;

            CreditsHelper credits = Object.FindAnyObjectByType<CreditsHelper>();
            if (credits == null)
                return;

            // Stop the card sequence: before the scene load it can still start the music and undo the silent snapshot.
            // Its only other work is the end that this method does.
            credits.StopAllCoroutines();

            GameCameras cameras = GameCameras.SilentInstance;
            if (cameras != null && cameras.cameraController != null)
                cameras.cameraController.IsBloomForced = false;

            if (SilentSnapshotField == null)
            {
                Plugin.Log.LogWarning("[CreditsSkip] CreditsHelper.silentSnapshot was not found. The music does not fade at the skip.");
                return;
            }
            AudioMixerSnapshot silent = SilentSnapshotField.GetValue(credits) as AudioMixerSnapshot;
            if (silent != null)
                silent.TransitionTo(SkipFadeSeconds);
        }
    }
}
