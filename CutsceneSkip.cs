using GlobalEnums;
using UnityEngine.SceneManagement;

namespace SilksongHoldToSkip
{
    /// <summary>
    /// The state of the one sequence that this plugin made skippable in the current scene, and its log lines.
    /// </summary>
    internal static class CutsceneSkip
    {
        private static string _armedScene;
        private static bool _offered;
        private static bool _everOffered;
        private static SkipPromptMode _requested;
        private static string _promptScene;

        /// <summary>True from the moment the game accepts the player's skip input in the armed scene.</summary>
        internal static bool Used { get; private set; }

        /// <summary>True while the armed skip mode is the mode of the input handler.</summary>
        internal static bool Offered => _offered;

        // An armed room video does not run for the whole time in the room.
        private static bool Running => CinematicSkip.Live || CreditsSkip.IsAlive;

        internal static void Arm(string scene, string what, SkipPromptMode was)
        {
            // Close the previous scene here too: the order of a scene's Start calls and activeSceneChanged is Unity's.
            if (_armedScene != null && _armedScene != scene)
                Leave(scene);
            _armedScene = scene;
            _offered = false;
            _everOffered = false;
            Used = false;
            Plugin.Log.LogInfo($"[CutsceneSkip] {scene}: {what} changed from {was} to SKIP_PROMPT.");
        }

        // Runs before the prefixes of other mods: the mode that the game asks for.
        internal static void RecordRequestedMode(SkipPromptMode newMode)
        {
            _requested = newMode;
        }

        // Runs after the prefixes of other mods. The input handler must never get an instant skip that the game did not
        // ask for: a single key press would skip the cutscene.
        internal static void KeepSkipMode(ref SkipPromptMode newMode)
        {
            if (newMode != _requested)
            {
                if (Running)
                {
                    // An armed sequence keeps the game's modes: its end path was checked with them.
                    newMode = _requested;
                }
                else if (newMode == SkipPromptMode.SKIP_INSTANT && Plugin.PromptInsteadOfForcedInstantSkip.Value)
                {
                    newMode = SkipPromptMode.SKIP_PROMPT; // Instant skip? In this economy?
                    string scene = SceneManager.GetActiveScene().name;
                    if (scene != _promptScene)
                    {
                        _promptScene = scene;
                        Plugin.Log.LogInfo($"[CutsceneSkip] {scene}: another mod changed {_requested} to SKIP_INSTANT. "
                            + "The skip prompt shows in its place.");
                    }
                }
            }
            // The credits have no instant skip in the game. Another mod can write one to the armed helper.
            if (newMode == SkipPromptMode.SKIP_INSTANT && CreditsSkip.IsArmed)
                newMode = SkipPromptMode.SKIP_PROMPT;
        }

        // The log line proves that the armed mode reached the input handler.
        internal static void AfterSetSkipMode(SkipPromptMode newMode)
        {
            if (_armedScene == null || _offered || !Running || newMode != SkipPromptMode.SKIP_PROMPT)
                return;
            _offered = true;
            _everOffered = true;
            Plugin.Log.LogInfo($"[CutsceneSkip] Skip offered in {_armedScene} (game state {GameStateName()}).");
        }

        internal static void BeforeSkipCutscene()
        {
            // Without a live offer, the skip is of another cutscene in the same room.
            if (_armedScene == null || !_offered || Used)
                return;
            Used = true;
            Plugin.Log.LogInfo($"[CutsceneSkip] Skip used in {_armedScene} (game state {GameStateName()}).");
            CinematicSkip.OnSkipUsed();
        }

        /// <summary>The armed video ended. A later skip in the same scene is not a skip of the same video.</summary>
        internal static void VideoEnded()
        {
            _offered = false;
        }

        internal static void OnActiveSceneChanged(Scene previous, Scene next)
        {
            if (_armedScene == null || next.name == _armedScene)
                return;
            Leave(next.name);
        }

        private static void Leave(string nextScene)
        {
            // "watched in full": either a person of culture, or emergency services should be called.
            string how = Used ? "skip used" : _everOffered ? "watched in full" : "not played";
            Plugin.Log.LogInfo($"[CutsceneSkip] Left {_armedScene} ({how}). Next scene: {nextScene}.");
            _armedScene = null;
            _offered = false;
            _everOffered = false;
            Used = false;
        }

        private static string GameStateName()
        {
            GameManager gm = GameManager.UnsafeInstance;
            return gm == null ? "no GameManager" : gm.GameState.ToString();
        }
    }
}
