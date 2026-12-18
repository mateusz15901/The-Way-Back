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
    /// Adds the intro title sequence to scene 06 (second news report): after the report finishes the picture dips to
    /// black and quiet credit cards fade in one at a time (studio, developers, THE WAY OUT, chapter line). It does not change the
    /// scene's own builder or timing: it registers an addition (Chapter01SceneBuilder.SceneAdditions) that runs after
    /// the scene is built, adds a full-screen black UI canvas (hides the studio and anchors, the news audio stays) with the title cards, and adds tracks to the scene's existing Timeline (TL_06_NewsMissing).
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
        private const float IntroStart = 1f; // seconds into scene 06 when the first card begins
        private const int SpeckCount = 36;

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

            // The anchor, studio and broadcast graphics are removed entirely: only the news audio stays, under the titles.
            // (Nothing else references them; the news view that raised the subtitles goes with the canvas.)
            foreach (string name in new[] { "--- Studio ---", "Broadcast Graphics" })
            {
                var old = GameObject.Find(name);
                if (old != null) Object.DestroyImmediate(old);
            }

            // The news audio plays as before, but the picture is black: the titles start 1 s in, over the voices.
            float introStart = IntroStart;

            var overlay = BuildOverlay(introStart);
            double newsEnd = TimelineBuilder.LineStart(dialogue, VoiceStart, dialogue.lines.Count);
            AddTracks(timeline, director, overlay, introStart, newsEnd);
            Debug.Log($"[Blake] Title sequence added to 06_NewsMissing: black screen over the news audio, titles from {introStart:0.0}s, run {TitleSequenceOverlay.Length:0}s.");
        }

        // ------------------------------------------------------------------ UI

        private static TitleSequenceOverlay BuildOverlay(float introStart)
        {
            var title = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/BebasNeue-Regular.ttf") ?? UIFont;
            var body = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/CourierPrime-Regular.ttf") ?? UIFont;

            // Above the broadcast graphics (10), below the Systems UI (100: subtitles, fader).
            var canvas = UICanvas(null, "Title Sequence", 20);
            var overlay = canvas.gameObject.AddComponent<TitleSequenceOverlay>();
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var root = canvas.transform;

            var black = UIImage(UIStretch(root, "Black"), new Color(0f, 0f, 0f, 0f));
            var glow = UIImage(UIRect(root, "Glow", new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f)), new Color(1f, 1f, 1f, 0f));
            glow.rectTransform.sizeDelta = new Vector2(1500f, 700f);

            var specks = new Image[SpeckCount];
            for (int i = 0; i < SpeckCount; i++)
                specks[i] = UIImage(UIRect(root, $"Speck {i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)), new Color(1f, 1f, 1f, 0f));

            var studio = Label(root, "Studio Name", 0.44f, 0.56f, 54, body);
            var header = Label(root, "Credit Header", 0.54f, 0.62f, 30, body);
            var names = Label(root, "Credit Names", 0.34f, 0.54f, 64, title);
            names.verticalOverflow = VerticalWrapMode.Overflow;
            names.lineSpacing = 1.15f;
            var gameTitle = Label(root, "Game Title", 0.5f, 0.72f, 230, title);

            var rule = UIRect(root, "Title Rule", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rule.sizeDelta = new Vector2(620f, 2f);
            rule.anchoredPosition = new Vector2(0f, -10f);
            UIImage(rule, new Color(1f, 1f, 1f, 0f));
            var chapter = Label(root, "Chapter Line", 0.34f, 0.46f, 32, body);

            Set(overlay, "root", group);
            Set(overlay, "black", black);
            Set(overlay, "glow", glow);
            Set(overlay, "specks", specks);
            Set(overlay, "studioText", studio);
            Set(overlay, "creditHeaderText", header);
            Set(overlay, "creditNamesText", names);
            Set(overlay, "titleText", gameTitle);
            Set(overlay, "titleRule", rule);
            Set(overlay, "chapterText", chapter);
            Set(overlay, "introStart", introStart);
            EditorUtility.SetDirty(overlay);
            return overlay;
        }

        private static Text Label(Transform parent, string name, float yMin, float yMax, int size, Font font)
        {
            var text = UIText(UIRect(parent, name, new Vector2(0.05f, yMin), new Vector2(0.95f, yMax)),
                "", size, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0f), shadow: false);
            text.font = font;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        // ------------------------------------------------------------------ Timeline

        private static void AddTracks(TimelineAsset timeline, PlayableDirector director, TitleSequenceOverlay overlay, float introStart, double newsEnd)
        {
            // Visuals: one clip from 0:00 (the overlay's times are Timeline seconds). It also keeps the Timeline
            // running until the titles are done, so scene 06 ends after them.
            var visual = timeline.CreateTrack<TitleSequenceTrack>(null, "Title Overlay");
            var clip = visual.CreateClip<TitleSequenceClip>();
            clip.start = 0;
            clip.duration = System.Math.Max(introStart + TitleSequenceOverlay.Length, newsEnd + 2.0) + 0.5; // stays black until both the news and the titles are done
            clip.displayName = "Intro titles";
            director.SetGenericBinding(visual, overlay);

            // Sound: a quiet drone under everything, one soft low thud as the game title appears.
            var tracks = new Dictionary<string, AudioTrack>();
            var subDrop = Load($"{SfxFolder}/SFX_TitleSubDrop_CC0.ogg");
            var drone = Load($"{MusicFolder}/MUS_TitleDrone_glueIsobar_CC0.ogg");
            double droneStart = 0.2;
            double droneLength = TitleSequenceOverlay.Length + 1.0;
            Clip(timeline, tracks, "Title Drone", drone, droneStart, 0.12f, droneLength, true, 4.0, 4.0);
            Clip(timeline, tracks, "Title Thud", subDrop, introStart + 14.5, 0.30f, 0, false, 0, 0);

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
