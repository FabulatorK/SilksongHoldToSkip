using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace SilksongHoldToSkip
{
    [BepInPlugin(Guid, Name, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "Fabulator_K.SilksongHoldToSkip";
        public const string Name = "Hold to Skip";
        public const string Version = "1.0.0";

        // QoL's prefixes change the skip mode. The prefixes here that must see its result run after it.
        private const string QolHarmonyId = "io.github.vitaxses.qol";

        internal static Plugin Instance;
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> SkipEndingSequences;
        internal static ConfigEntry<string> SkipRoomVideos;
        internal static ConfigEntry<bool> HoldToSkip;
        internal static ConfigEntry<float> HoldSeconds;
        internal static ConfigEntry<string> PromptText;
        internal static ConfigEntry<bool> PromptInsteadOfForcedInstantSkip;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            SkipEndingSequences = Config.Bind("Skips", "EndingSequences", true,
                "The ending sequences show the skip prompt of the game: the ending videos (Cinematic_Ending_A to "
                + "Cinematic_Ending_E), the Mr Mushroom video after ending E, and the end credits.");
            SkipRoomVideos = Config.Bind("Skips", "RoomVideos",
                "Belltown_Room_doctor, Belltown_Room_Spare, Bone_East_Umbrella, Room_Pinstress, Room_Diving_Bell, Last_Dive",
                "The scenes whose room video shows the skip prompt of the game. Remove a name to keep that video as it "
                + "is in the game. Only the six names of the default have an effect.");
            HoldToSkip = Config.Bind("Hold", "HoldToSkip", true,
                "Each cutscene with a skip prompt skips after a hold of one key or button. With false, the game's two "
                + "presses skip it.");
            HoldSeconds = Config.Bind("Hold", "HoldSeconds", 1f,
                new ConfigDescription("The length of the hold, in seconds.", new AcceptableValueRange<float>(0.3f, 3f)));
            PromptText = Config.Bind("Hold", "PromptText", "",
                "The text of the hold prompt. Empty: \"Hold any button to skip\" in English; in each other language, "
                + "the game's word for \"Hold\" before the game's own prompt line.");
            PromptInsteadOfForcedInstantSkip = Config.Bind("Compatibility", "PromptInsteadOfForcedInstantSkip", true,
                "When another mod changes a skip mode to instant skip (QoL does, with its setting Skip Cutscenes), "
                + "the skip prompt shows in its place. An instant skip that the game itself asks for does not change.");

            _harmony = new Harmony(Guid);

            // Each feature arms only when every patch that it needs is in place.
            bool shared = Patch(typeof(InputHandler), "SetSkipMode", null, nameof(CutsceneSkip.AfterSetSkipMode), typeof(CutsceneSkip))
                & Patch(typeof(InputHandler), "SetSkipMode", nameof(CutsceneSkip.RecordRequestedMode), null, typeof(CutsceneSkip), Priority.First)
                & Patch(typeof(InputHandler), "SetSkipMode", nameof(CutsceneSkip.KeepSkipMode), null, typeof(CutsceneSkip), Priority.Last)
                & Patch(typeof(GameManager), "SkipCutscene", nameof(CutsceneSkip.BeforeSkipCutscene), null, typeof(CutsceneSkip));
            if (shared)
            {
                SceneManager.activeSceneChanged += CutsceneSkip.OnActiveSceneChanged;
                CinematicSkip.Ready = Patch(typeof(GameCameras), "OnCinematicEnd", null, nameof(CinematicSkip.AfterCinematicEnd), typeof(CinematicSkip))
                    && Patch(typeof(CinematicPlayer), "Start", nameof(CinematicSkip.BeforeStart), null, typeof(CinematicSkip))
                    && Patch(typeof(CinematicPlayer), "TriggerStartVideo", nameof(CinematicSkip.BeforeTriggerStartVideo), null, typeof(CinematicSkip));
                CreditsSkip.Ready = Patch(typeof(CutsceneHelper), "Skip", nameof(CreditsSkip.BeforeSkip), null, typeof(CreditsSkip))
                    && Patch(typeof(CutsceneHelper), "Start", nameof(CreditsSkip.BeforeStart), null, typeof(CreditsSkip), Priority.Last);
            }
            HoldSkip.Ready = Patch(typeof(InputHandler), "CutsceneInput", nameof(HoldSkip.BeforeCutsceneInput), null, typeof(HoldSkip))
                && Patch(typeof(UIManager), "HideCutscenePrompt", nameof(HoldSkip.BeforeHidePrompt), null, typeof(HoldSkip));

            Log.LogInfo($"[Plugin] {Name} {Version}: ending and room videos {OnOff(CinematicSkip.Ready)}, end credits {OnOff(CreditsSkip.Ready)}, "
                + $"hold to skip {OnOff(HoldSkip.Ready)}.");
        }

        private void LateUpdate()
        {
            HoldSkip.LateTick();
        }

        private static string OnOff(bool ready) => ready ? "ready" : "OFF (a game method was not found)";

        private bool Patch(Type type, string method, string prefix, string postfix, Type patches, int priority = Priority.Normal)
        {
            MethodInfo original = AccessTools.Method(type, method);
            if (original == null)
            {
                // Houston, we have a problem.
                Log.LogWarning($"[Plugin] {type.Name}.{method} was not found. The feature that needs it won't run.");
                return false;
            }
            HarmonyMethod pre = prefix == null ? null : new HarmonyMethod(patches, prefix) { priority = priority };
            if (pre != null && priority == Priority.Last)
                pre.after = new[] { QolHarmonyId };
            _harmony.Patch(original, pre, postfix == null ? null : new HarmonyMethod(patches, postfix));
            return true;
        }
    }
}
