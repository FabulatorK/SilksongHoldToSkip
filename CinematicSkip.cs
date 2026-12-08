using System;
using System.Collections;
using GlobalEnums;
using HutongGames.PlayMaker;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilksongHoldToSkip
{
    /// <summary>
    /// Makes the ending cutscene videos and the videos of some rooms skippable.
    /// The patch changes only the serialized skip mode of the CinematicPlayer before its Start.
    /// The game then applies the mode, shows the prompt and runs CinematicPlayer.Skip,
    /// which ends in the same finish routine as a finished video play.
    /// </summary>
    internal static class CinematicSkip
    {
        // Add a scene only after a check of its FSM: a skip must leave the room in the same state as a full watch.
        private sealed class RoomVideo
        {
            internal string Scene;
            // After the video, the scene's FSM waits for the end of an audio clip that plays from before the video.
            // A skip must end the wait too, or the screen stays black to the end of the clip.
            internal string EndTimeVariable;
        }

        // No Tut_04 (the shaman ritual before Red Memory): its FSM needs the first 6.2 s of the 7.6 s video, so a
        // skip saves next to nothing. Tested. Nothing burger. No fries.
        private static readonly RoomVideo[] RoomVideos =
        {
            new RoomVideo { Scene = "Belltown_Room_doctor" },
            new RoomVideo { Scene = "Belltown_Room_Spare" },
            new RoomVideo { Scene = "Bone_East_Umbrella" },
            new RoomVideo { Scene = "Room_Pinstress" },
            // The room's FSM has its own transition for a skip.
            new RoomVideo { Scene = "Room_Diving_Bell" },
            new RoomVideo { Scene = "Last_Dive", EndTimeVariable = "End Time" },
        };

        // Mr Mushroom does not wait in line.
        private const string MrMushroomScene = "Cinematic_MrMushroom";
        // Equal to the fade of CinematicPlayer.Skip.
        private const float SkipFadeSeconds = 0.3f;

        internal static bool Ready;

        /// <summary>True from the start of the armed video to its end, while its player is alive.</summary>
        internal static bool Live => _live && _player != null;

        private static bool _live;
        private static CinematicPlayer _player;
        private static RoomVideo _room;

        internal static void BeforeStart(CinematicPlayer __instance)
        {
            if (!Ready || __instance == null || __instance.skipMode != SkipPromptMode.NOT_SKIPPABLE)
                return;
            string scene = __instance.gameObject.scene.name;
            RoomVideo room = null;
            bool wanted;
            if (__instance.videoType == CinematicPlayer.VideoType.Ending
                || __instance.videoType == CinematicPlayer.VideoType.EndingE
                || scene == MrMushroomScene)
            {
                wanted = Plugin.SkipEndingSequences.Value;
            }
            else
            {
                room = __instance.videoType == CinematicPlayer.VideoType.InGameVideo ? FindRoom(scene) : null;
                wanted = room != null;
            }
            if (!wanted)
                return;

            __instance.skipMode = SkipPromptMode.SKIP_PROMPT;
            _player = __instance;
            _room = room;
            // A video that plays at Start has no trigger call.
            _live = __instance.playTrigger == CinematicPlayer.MovieTrigger.OnStart;
            CutsceneSkip.Arm(scene, $"CinematicPlayer '{__instance.name}' ({__instance.videoType})",
                SkipPromptMode.NOT_SKIPPABLE);
        }

        private static RoomVideo FindRoom(string scene)
        {
            RoomVideo room = Array.Find(RoomVideos, r => string.Equals(r.Scene, scene, StringComparison.OrdinalIgnoreCase));
            if (room == null)
                return null;
            foreach (string name in Plugin.SkipRoomVideos.Value.Split(','))
            {
                if (string.Equals(name.Trim(), scene, StringComparison.OrdinalIgnoreCase))
                    return room;
            }
            return null;
        }

        internal static void BeforeTriggerStartVideo(CinematicPlayer __instance)
        {
            if (__instance == null || __instance != _player)
                return;
            _live = true;
        }

        internal static void OnSkipUsed()
        {
            if (!Live || _room == null || _room.EndTimeVariable == null)
                return;
            Plugin.Instance.StartCoroutine(FadeSceneAudio(_player));
        }

        // Both finish routines of CinematicPlayer call GameCameras.OnCinematicEnd. Restore NOT_SKIPPABLE here, or a key
        // press in a later cutscene state of the scene shows a skip prompt that does nothing.
        internal static void AfterCinematicEnd()
        {
            if (!Live)
                return;
            CinematicPlayer player = _player;
            bool skipped = CutsceneSkip.Used;

            GameManager gm = GameManager.UnsafeInstance;
            if (gm != null && gm.inputHandler != null && CutsceneSkip.Offered)
            {
                InputHandler input = gm.inputHandler;
                // After an in-game video the game accepts input again, and the scene's FSM can change that when it
                // gets the end event. Keep the value as it is now: SetSkipMode stops the input.
                bool accepting = input.acceptingInput;
                input.SetSkipMode(SkipPromptMode.NOT_SKIPPABLE);
                if (player.videoType == CinematicPlayer.VideoType.InGameVideo)
                    input.acceptingInput = accepting;
            }
            _live = false;
            CutsceneSkip.VideoEnded();

            if (skipped && _room != null && _room.EndTimeVariable != null)
                EndAudioWait(player.gameObject.scene, _room.EndTimeVariable);
        }

        // The FSM moved to its wait state at the end event and compares Time.time with the variable in each frame.
        private static void EndAudioWait(Scene scene, string variable)
        {
            foreach (PlayMakerFSM fsm in PlayMakerFSM.FsmList)
            {
                if (fsm == null || fsm.gameObject.scene != scene)
                    continue;
                foreach (FsmFloat value in fsm.FsmVariables.FloatVariables)
                {
                    if (value.Name != variable)
                        continue;
                    value.Value = Time.time;
                    Plugin.Log.LogInfo($"[CinematicSkip] {scene.name}: FSM '{fsm.FsmName}' on '{fsm.name}' ends its wait for the audio.");
                    return;
                }
            }
            Plugin.Log.LogWarning($"[CinematicSkip] {scene.name}: no FSM has the variable '{variable}'. "
                + "The scene waits for the end of its audio.");
        }

        // The audio of the scene plays on its own source, from before the video. Fade it with the picture: the scene
        // ends a moment after the skip. Exit, pursued by a fade.
        private static IEnumerator FadeSceneAudio(CinematicPlayer player)
        {
            Scene scene = player.gameObject.scene;
            GameObject own = player.gameObject;
            AudioSource[] all = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            AudioSource[] sources = Array.FindAll(all, s => s.isPlaying && s.gameObject.scene == scene && s.gameObject != own);
            float[] volumes = Array.ConvertAll(sources, s => s.volume);
            for (float elapsed = 0f; elapsed < SkipFadeSeconds; elapsed += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i] != null)
                        sources[i].volume = volumes[i] * (1f - elapsed / SkipFadeSeconds);
                }
                yield return null;
            }
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] != null)
                    sources[i].volume = 0f;
            }
        }
    }
}
