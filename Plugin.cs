using System;
using System.Collections.Generic;
using System.Linq;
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
        public const string Version = "1.0.1";

        // QoL's prefixes change the skip mode. The prefixes here that must see its result run after it.
        private const string QolHarmonyId = "io.github.vitaxses.qol";

        internal static Plugin Instance;
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> SkipEndingSequences;
        internal static ConfigEntry<string> KeepRoomVideos;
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
                "Make the ending videos, the Mr Mushroom video and the end credits skippable.");
            KeepRoomVideos = BindKeepRoomVideos(Config);
            HoldToSkip = Config.Bind("Hold", "HoldToSkip", true,
                "Hold to skip. Turn off to get the game's skip prompt back.");
            HoldSeconds = Config.Bind("Hold", "HoldSeconds", 1f,
                new ConfigDescription("How long to hold, in seconds.", new AcceptableValueRange<float>(0.3f, 3f)));
            PromptText = Config.Bind("Hold", "PromptText", "",
                "Your own prompt text, it overrides default strings for all languages. Leave empty for the mod's prompt in your game's "
                + "language.");
            PromptInsteadOfForcedInstantSkip = Config.Bind("Compatibility", "PromptInsteadOfForcedInstantSkip", true,
                "When another mod forces an instant skip (QoL's Skip Cutscenes does), show the hold prompt instead. "
                + "The game's own instant skips are left alone.");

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

        // In consideration of future versions, do not go back to a list of the rooms that are on: a saved list hides each room that a later version adds.
        internal static ConfigEntry<string> BindKeepRoomVideos(ConfigFile config)
        {
            // The setting of an earlier version was such a list. Take over the names that the player removed from it.
            const string earlier = "Belltown_Room_doctor, Belltown_Room_Spare, Bone_East_Umbrella, Room_Pinstress, Room_Diving_Bell, Last_Dive";
            ConfigEntry<string> old = config.Bind("Skips", "RoomVideos", earlier);
            HashSet<string> on = SceneList(old.Value);
            string removed = string.Join(", ", SceneList(earlier).Where(n => !on.Contains(n)));
            config.Remove(old.Definition);

            ConfigEntry<string> keep = config.Bind("Skips", "KeepRoomVideos", "",
                "Room videos to keep unskippable, separated by commas. Leave empty to skip them all. Names: "
                + CinematicSkip.RoomNames + ".");
            if (removed.Length > 0)
                keep.Value = removed;
            return keep;
        }

        internal static HashSet<string> SceneList(string names)
        {
            return new HashSet<string>(names.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0),
                StringComparer.OrdinalIgnoreCase);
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
