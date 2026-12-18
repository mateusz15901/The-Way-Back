using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;
using TheWayBack.EditorTools;
using TheWayOut.Blake.Cinematics;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Adds the intro title sequence to scene 06 (second news report): "EM GAME PRODUCTIONS" decodes out of TV static,
    /// then "THE WAY OUT" slams in with a glitch, while the anchor and reporter keep talking. It does not change the
    /// scene's own builder or timing: it registers an addition (Chapter01SceneBuilder.SceneAdditions) that runs after
    /// the scene is built, adds a UI canvas, and adds tracks to the scene's existing Timeline (TL_06_NewsMissing).
    /// <para>
    /// Run "Tools > The Way Back > Rebuild Placeholder Prefabs and Scenes" to get it. All times come from the
    /// dialogue (DLG_06_NewsMissing), so the titles follow the voice lines if they change. Sounds are CC0, listed in
    /// Assets/Game/Blake/Audio/CREDITS.md; any file that is missing is skipped with a warning.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class NewsTitleSequenceBuilder
    {
        private const string Dialogue = "DLG_06_NewsMissing";
        private const double VoiceStart = 1.6; // BuildNews starts the first line at 1.6 s

        private const string FontFolder = "Assets/Game/Blake/Fonts";
        private const string MusicFolder = "Assets/Game/Blake/Audio/Music";
        private const string SfxFolder = "Assets/Game/Blake/Audio/SFX/06_NewsMissing";

        static NewsTitleSequenceBuilder()
        {
            var additions = Chapter01SceneBuilder.SceneAdditions;
            additions.TryGetValue(D.NewsMissingScene, out var existing);
            existing += Add;
            additions[D.NewsMissingScene] = existing;
        }

        private static void Add()
        {
            var dialogue = D.LoadDialogue(Dialogue);
            var directorObject = GameObject.Find("[Cinematic]");
            var director = directorObject != null ? directorObject.GetComponent<PlayableDirector>() : null;
            var timeline = director != null ? director.playableAsset as TimelineAsset : null;
            if (dialogue == null || dialogue.lines.Count < 3 || timeline == null)
            {
                Debug.LogWarning("[Blake] Title sequence skipped: scene 06 has no [Cinematic] timeline or its dialogue is missing.");
                return;
            }

            // Timing follows the voice lines: studio card over the first line, title as the reporter starts.
            double firstLine = TimelineBuilder.LineStart(dialogue, VoiceStart, 0);
            double reporterLine = TimelineBuilder.LineStart(dialogue, VoiceStart, 2);
            double end = TimelineBuilder.LineStart(dialogue, VoiceStart, dialogue.lines.Count);
            float studioStart = (float)(firstLine + 2.6);
            float studioEnd = studioStart + 7.2f;
            float titleStart = (float)(reporterLine + 1.0);
            float titleEnd = Mathf.Max(titleStart + 8f, (float)(end - 1.6));

            var overlay = BuildOverlay(studioStart, studioEnd, titleStart, titleEnd);
            AddTracks(timeline, director, overlay, studioStart, studioEnd, titleStart, titleEnd);
            Debug.Log($"[Blake] Title sequence added to 06_NewsMissing: studio card {studioStart:0.0}-{studioEnd:0.0}s, title {titleStart:0.0}-{titleEnd:0.0}s.");
        }

        // ------------------------------------------------------------------ UI

        private static TitleSequenceOverlay BuildOverlay(float studioStart, float studioEnd, float titleStart, float titleEnd)
        {
            var bebas = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/BebasNeue-Regular.ttf") ?? UIFont;
            var courier = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/CourierPrime-Regular.ttf") ?? UIFont;

            // Above the broadcast graphics (10), below the Systems UI (100: subtitles, fader).
            var canvas = UICanvas(null, "Title Sequence", 20);
            var overlay = canvas.gameObject.AddComponent<TitleSequenceOverlay>();
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var root = canvas.transform;

            var dimmer = UIImage(UIStretch(root, "Dimmer"), new Color(0f, 0f, 0f, 0f));
            var staticImage = FullRaw(root, "Static");
            var scanlines = FullRaw(root, "Scanlines");
            var rollBar = FullRaw(root, "Roll Bar");

            var studioText = UIText(UIRect(root, "Studio Name", new Vector2(0.05f, 0.52f), new Vector2(0.95f, 0.64f)),
                "", 70, TextAnchor.MiddleCenter, Color.white, shadow: false);
            studioText.font = courier;
            studioText.horizontalOverflow = HorizontalWrapMode.Overflow;

            var studioRule = UIRect(root, "Studio Rule", new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f));
            studioRule.sizeDelta = new Vector2(820f, 3f);
            studioRule.anchoredPosition = new Vector2(0f, -4f);
            UIImage(studioRule, new Color(1f, 1f, 1f, 0f));

            var titleGroup = UIRect(root, "Game Title", new Vector2(0.03f, 0.5f), new Vector2(0.97f, 0.84f));
            var titleRed = TitleText(titleGroup, "Red", bebas);
            var titleCyan = TitleText(titleGroup, "Cyan", bebas);
            var titleMain = TitleText(titleGroup, "Main", bebas);

            var chapter = UIText(UIRect(root, "Chapter Line", new Vector2(0.1f, 0.4f), new Vector2(0.9f, 0.5f)),
                "", 38, TextAnchor.MiddleCenter, Color.white, shadow: false);
            chapter.font = courier;
            chapter.horizontalOverflow = HorizontalWrapMode.Overflow;

            var flash = UIImage(UIStretch(root, "Flash"), new Color(1f, 1f, 1f, 0f));

            Set(overlay, "root", group);
            Set(overlay, "staticImage", staticImage);
            Set(overlay, "scanlines", scanlines);
            Set(overlay, "rollBar", rollBar);
            Set(overlay, "dimmer", dimmer);
            Set(overlay, "flash", flash);
            Set(overlay, "studioText", studioText);
            Set(overlay, "studioRule", studioRule);
            Set(overlay, "titleGroup", titleGroup);
            Set(overlay, "titleMain", titleMain);
            Set(overlay, "titleRed", titleRed);
            Set(overlay, "titleCyan", titleCyan);
            Set(overlay, "chapterText", chapter);
            Set(overlay, "studioStart", studioStart);
            Set(overlay, "studioEnd", studioEnd);
            Set(overlay, "titleStart", titleStart);
            Set(overlay, "titleEnd", titleEnd);
            EditorUtility.SetDirty(overlay);
            return overlay;
        }

        private static RawImage FullRaw(Transform parent, string name)
        {
            var raw = UIStretch(parent, name).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = new Color(1f, 1f, 1f, 0f);
            return raw;
        }

        private static Text TitleText(RectTransform parent, string name, Font font)
        {
            var text = UIText(UIStretch(parent, name), "THE WAY OUT", 250, TextAnchor.MiddleCenter, Color.white, shadow: false);
            text.font = font;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.color = new Color(1f, 1f, 1f, 0f);
            return text;
        }

        // ------------------------------------------------------------------ Timeline

        private static void AddTracks(TimelineAsset timeline, PlayableDirector director, TitleSequenceOverlay overlay,
            float studioStart, float studioEnd, float titleStart, float titleEnd)
        {
            // Visuals: one clip from 0:00 (the overlay's times are Timeline seconds).
            var visual = timeline.CreateTrack<TitleSequenceTrack>(null, "Title Overlay");
            var clip = visual.CreateClip<TitleSequenceClip>();
            clip.start = 0;
            clip.duration = titleEnd + 1.0;
            clip.displayName = "Intro titles";
            director.SetGenericBinding(visual, overlay);

            // Sound. Levels are low on purpose: the anchor and reporter must stay clear, the titles sit underneath.
            var tracks = new Dictionary<string, AudioTrack>();
            var static_ = Load($"{SfxFolder}/SFX_TitleStatic_CC0.ogg");
            var blips = Load($"{SfxFolder}/SFX_TitleStaticBlips_CC0.ogg");
            var subDrop = Load($"{SfxFolder}/SFX_TitleSubDrop_CC0.ogg");
            var riser = Load($"{SfxFolder}/SFX_TitleRiserHit_CC0.ogg");
            var impact = Load($"{SfxFolder}/SFX_TitleLowImpact_CC0.ogg");
            var drone = Load($"{MusicFolder}/MUS_TitleDrone_glueIsobar_CC0.ogg");

            // Signal breaks up: channel-change blips, static bed under the studio card, a soft thud as the name resolves.
            Clip(timeline, tracks, "Title Blips", blips, studioStart - 0.1, 0.30f, 1.6, false, 0.02, 0.5);
            Clip(timeline, tracks, "Title Static", static_, studioStart - 0.15, 0.22f, studioEnd - studioStart + 0.9, true, 0.3, 1.2);
            Clip(timeline, tracks, "Title Thud", subDrop, studioStart + 0.8, 0.40f, 0, false, 0, 0);

            // Title: static burst, riser into the hit, low impact on the slam, burst again as it leaves.
            Clip(timeline, tracks, "Title Static", static_, titleStart - 0.1, 0.26f, 1.8, true, 0.05, 1.2);
            Clip(timeline, tracks, "Title Static", static_, titleEnd - 0.9, 0.26f, 2.2, true, 0.5, 1.0);
            Clip(timeline, tracks, "Title Riser", riser, System.Math.Max(0.1, titleStart - 4.65), 0.22f, 0, false, 0, 0);
            Clip(timeline, tracks, "Title Impact", impact, titleStart, 0.45f, 0, false, 0, 0);

            // Low drone under both cards.
            double droneStart = studioStart - 0.6;
            double droneEnd = titleEnd + 0.6;
            Clip(timeline, tracks, "Title Drone", drone, droneStart, 0.10f, droneEnd - droneStart, true, 3.0, 3.0);

            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();
        }

        private static AudioClip Load(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[Blake] Title sequence: sound missing at {path}; the scene builds without it.");
            return clip;
        }

        private static void Clip(TimelineAsset timeline, Dictionary<string, AudioTrack> tracks, string trackName,
            AudioClip audio, double start, float volume, double duration, bool loop, double easeIn, double easeOut)
        {
            if (audio == null) return;
            if (!tracks.TryGetValue(trackName, out var track))
            {
                track = timeline.CreateTrack<AudioTrack>(null, trackName);
                tracks[trackName] = track;
            }
            var clip = track.CreateClip(audio);
            clip.start = start;
            if (duration > 0) clip.duration = duration;
            if (easeIn > 0) clip.easeInDuration = System.Math.Min(easeIn, clip.duration * 0.45);
            if (easeOut > 0) clip.easeOutDuration = System.Math.Min(easeOut, clip.duration * 0.45);
            clip.displayName = audio.name;

            // AudioPlayableAsset keeps volume and loop in private serialized fields.
            var so = new SerializedObject(clip.asset);
            var volumeProp = so.FindProperty("m_ClipProperties.volume");
            if (volumeProp != null) volumeProp.floatValue = volume;
            var loopProp = so.FindProperty("m_Loop");
            if (loopProp != null) loopProp.boolValue = loop;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
