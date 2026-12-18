using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core.Flow;
using TheWayBack.Narrative;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Creates the ScriptableObject data for Chapter 1: characters, draft dialogue, footstep sets,
    /// the chapter definition and the game catalog. Existing assets are never overwritten, so edits
    /// you make in the Inspector are safe when re-running setup.
    /// </summary>
    public static class Chapter01DataBuilder
    {
        // Scene names, in play order. These must match the files the scene builder creates.
        public const string MainMenuScene = "00_MainMenu";
        public const string DriveScene = "01_TheDrive";
        public const string NewsCrashScene = "02_NewsCrash";
        public const string RescueScene = "03_EmergencyRescue";
        public const string HospitalScene = "04_Hospital";
        public const string PoliceScene = "05_PoliceInterview";
        public const string NewsMissingScene = "06_NewsMissing";
        public const string JackScene = "07_JackWakes";

        public static readonly string[] ChapterScenes =
            { DriveScene, NewsCrashScene, RescueScene, HospitalScene, PoliceScene, NewsMissingScene, JackScene };

        public static GameCatalog Catalog { get; private set; }

        private static readonly Dictionary<string, CharacterProfile> Characters = new Dictionary<string, CharacterProfile>();

        public static CharacterProfile Character(string id) => Characters.TryGetValue(id, out var c) ? c : null;

        public static void BuildAll()
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Characters);
            ProjectPaths.EnsureFolder(ProjectPaths.Dialogue);
            ProjectPaths.EnsureFolder(ProjectPaths.Chapters);
            ProjectPaths.EnsureFolder(ProjectPaths.AudioData);

            BuildCharacters();
            BuildDialogue();
            BuildFootsteps();
            BuildChapter();
            AssetDatabase.SaveAssets();
        }

        private static T CreateOrLoad<T>(string path, out bool created) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            created = existing == null;
            if (existing != null) return existing;
            // Not written to disk yet: the caller fills it in, then calls Persist. Fields set after
            // AssetDatabase.CreateAsset were not reliably saved (assets ended up with default values).
            var asset = ScriptableObject.CreateInstance<T>();
            PendingPaths[asset] = path;
            return asset;
        }

        private static readonly Dictionary<ScriptableObject, string> PendingPaths = new Dictionary<ScriptableObject, string>();

        /// <summary>Writes a newly created asset to disk once its fields are set. Does nothing for existing assets.</summary>
        private static void Persist(ScriptableObject asset)
        {
            if (asset == null || !PendingPaths.TryGetValue(asset, out string path)) return;
            PendingPaths.Remove(asset);
            AssetDatabase.CreateAsset(asset, path);
        }

        // ------------------------------------------------------------------ characters

        private static void BuildCharacters()
        {
            Characters.Clear();
            AddCharacter("blake", "Blake", new Color(0.75f, 0.88f, 1f));
            AddCharacter("jack", "Jack", new Color(1f, 0.86f, 0.6f));
            AddCharacter("paramedic", "Paramedic", new Color(0.7f, 1f, 0.75f));
            AddCharacter("paramedic2", "Paramedic", new Color(0.6f, 0.9f, 0.65f));
            AddCharacter("radio", "Radio", new Color(0.8f, 0.8f, 0.8f));
            AddCharacter("nurse", "Nurse", new Color(1f, 0.8f, 0.85f));
            AddCharacter("doctor", "Doctor", new Color(0.85f, 0.8f, 1f));
            AddCharacter("ds_hale", "DS Hale", new Color(1f, 0.95f, 0.75f));
            AddCharacter("dc_moreno", "DC Moreno", new Color(0.9f, 0.95f, 1f));
            AddCharacter("anchor", "News Anchor", new Color(0.9f, 0.9f, 0.9f));
            AddCharacter("reporter", "Reporter", new Color(0.85f, 0.9f, 0.9f));
        }

        private static void AddCharacter(string id, string displayName, Color color)
        {
            var profile = CreateOrLoad<CharacterProfile>($"{ProjectPaths.Characters}/Character_{id}.asset", out bool created);
            if (created)
            {
                profile.characterId = id;
                profile.displayName = displayName;
                profile.subtitleColor = color;
                EditorUtility.SetDirty(profile);
            }
            Persist(profile);
            Characters[id] = profile;
        }

        // ------------------------------------------------------------------ dialogue (first-draft script)

        // Draft lines so timing, subtitles and pacing can be tested now. They are a starting point for the writer,
        // kept understated on purpose: the brothers' relationship comes through in what they don't say.
        private static void BuildDialogue()
        {
            Dialogue("DLG_01_TheDrive", "Night, light rain getting heavier. Jack drives, Blake in the passenger seat. Easy, familiar rhythm that slowly tightens.",
                ("jack", "You're quiet."),
                ("blake", "Just tired. Dad doesn't half go on."),
                ("jack", "He was glad you came. He won't say it, but he was."),
                ("blake", "Yeah. I know."),
                ("jack", "Are you going to tell him about the job?"),
                ("blake", "When it's real. Not before."),
                ("jack", "It's real, Blake. They offered it to you."),
                ("blake", "Offers fall through."),
                ("jack", "Not everything falls through."),
                ("blake", "...This is getting heavy. You can barely see the lines."),
                ("jack", "I've got it."),
                ("jack", "Someone's right up behind us. Full beams on."),
                ("blake", "Just let them pass."),
                ("jack", "I'm trying to. There's nowhere to pull in."),
                ("blake", "Jack, slow down a bit."),
                ("jack", "They're not overtaking. Why aren't they overtaking?"),
                ("blake", "Jack-"));

            Dialogue("DLG_02_NewsCrash", "Early morning bulletin. Measured, factual, no speculation.",
                ("anchor", "Good morning. Emergency services were called to a serious collision on Old Mill Road, near Ashby Vale, shortly before midnight."),
                ("anchor", "The car is understood to have left the road in heavy rain and hit a tree. The person who called 999 said they could see two people inside."),
                ("anchor", "One man, in his twenties, was freed from the vehicle by firefighters and taken to Ashby General Hospital."),
                ("anchor", "The driver's door was found open, with a jacket and a phone still inside. Police say a second occupant has not yet been found, and the road remains closed."));

            Dialogue("DLG_03_Rescue", "Blake drifting in and out. Muffled, overlapping, professional calm.",
                ("paramedic", "Can you hear me? Don't try to move. You've been in an accident."),
                ("paramedic", "What's your name? Can you tell me your name?"),
                ("blake", "...Jack..."),
                ("paramedic2", "GCS eleven. He's going in and out."),
                ("paramedic", "Stay with me, mate. Keep your eyes open for me."),
                ("radio", "Control, one casualty at the scene, conscious but confused. We're preparing to move him now."));

            Dialogue("DLG_04_Hospital", "Ward, early hours. Staff are kind, busy, and careful about what they say.",
                ("nurse", "Blake? There you are. You're in Ashby General. You were in a car accident."),
                ("blake", "Where's Jack?"),
                ("nurse", "Let's get you settled first. Can you squeeze my hand for me?"),
                ("blake", "My brother. He was driving. Where is he?"),
                ("nurse", "I don't have any information about anyone else, love. I'll find someone who does."),
                ("doctor", "Concussion, two cracked ribs, lacerations to the left arm. Considering the car, he's been very lucky."),
                ("nurse", "He keeps asking about his brother."),
                ("doctor", "Police are on their way up. Let them talk to him."));

            Dialogue("DLG_05_PoliceInterview", "Interview room. DS Hale leads, calm and thorough. They believe him; they just need facts.",
                ("ds_hale", "Blake, I'm Detective Sergeant Hale, this is DC Moreno. Thanks for talking to us. Take your time."),
                ("ds_hale", "Where were you travelling from last night?"),
                ("blake", "Our dad's. In Fernley. We had dinner, left about half ten."),
                ("dc_moreno", "And who was in the vehicle with you?"),
                ("blake", "Jack. My brother. He was driving."),
                ("ds_hale", "Can you tell us what happened before the crash?"),
                ("blake", "There was a car behind us. Really close, full beams. It wouldn't overtake. Then... I don't know."),
                ("ds_hale", "When the crews arrived, you were the only person in or near the car."),
                ("blake", "That's not possible. He was right there."),
                ("ds_hale", "I'm not doubting you. We've got officers and a search team out on that road now."),
                ("dc_moreno", "When was the last time you saw Jack?"),
                ("blake", "Right before we went off the road. I shouted his name, and he didn't answer. That's the last thing I remember."),
                ("ds_hale", "Okay. We're treating this as a missing person enquiry, and we'll keep you updated. Anything else you remember, you call me."));

            Dialogue("DLG_06_NewsMissing", "Later bulletin. The story has changed; tone shifts to appeal.",
                ("anchor", "Police investigating last night's crash on Old Mill Road have confirmed that a second man was in the car."),
                ("anchor", "The driver, named locally as twenty-seven-year-old Jack, has still not been found."),
                ("reporter", "The passenger, his brother, remains in hospital. Search teams have been working along the road and nearby woodland since first light."),
                ("anchor", "Officers are appealing for anyone who was on Old Mill Road between ten and midnight, particularly drivers with dashcam footage, to come forward."));

            Dialogue("DLG_07_JackWakes", "Jack alone, barely awake. Quiet, hoarse.",
                ("jack", "...Blake?"));
        }

        private static void Dialogue(string assetName, string notes, params (string speaker, string text)[] lines)
        {
            var asset = CreateOrLoad<DialogueAsset>($"{ProjectPaths.Dialogue}/{assetName}.asset", out bool created);
            if (!created) return;
            asset.dialogueId = assetName.Replace("DLG_", "").ToLowerInvariant();
            asset.directorNotes = notes;
            foreach (var (speaker, text) in lines)
                asset.lines.Add(new DialogueLine { speaker = Character(speaker), text = text, pauseAfter = 0.45f });
            EditorUtility.SetDirty(asset);
            Persist(asset);
        }

        public static DialogueAsset LoadDialogue(string assetName) =>
            AssetDatabase.LoadAssetAtPath<DialogueAsset>($"{ProjectPaths.Dialogue}/{assetName}.asset");

        // ------------------------------------------------------------------ audio data

        private static void BuildFootsteps()
        {
            Footsteps("Footsteps_Concrete", "fs_concrete", 0.45f);
            Footsteps("Footsteps_Wood", "fs_wood", 0.5f);
            Footsteps("Footsteps_Lino", "fs_lino", 0.4f);
        }

        private static void Footsteps(string assetName, string clipPrefix, float volume)
        {
            var set = CreateOrLoad<FootstepSet>($"{ProjectPaths.AudioData}/{assetName}.asset", out bool created);
            if (!created) return;
            var clips = new List<AudioClip>();
            for (int i = 1; i <= 4; i++)
            {
                var clip = PlaceholderAudioGenerator.Load($"{clipPrefix}_{i:00}");
                if (clip != null) clips.Add(clip);
            }
            set.clips = clips.ToArray();
            set.volume = volume;
            EditorUtility.SetDirty(set);
            Persist(set);
        }

        public static FootstepSet LoadFootsteps(string assetName) =>
            AssetDatabase.LoadAssetAtPath<FootstepSet>($"{ProjectPaths.AudioData}/{assetName}.asset");

        // ------------------------------------------------------------------ chapter + catalog

        private static void BuildChapter()
        {
            var chapter = CreateOrLoad<ChapterDefinition>($"{ProjectPaths.Chapters}/Chapter01_TheDisappearance.asset", out bool created);
            if (created)
            {
                chapter.chapterId = "ch01";
                chapter.displayName = "Chapter 1: The Disappearance";
                chapter.segments = new List<ChapterSegment>
                {
                    Segment("drive", DriveScene, "The Drive", playable: false, fadeOut: 0f, fadeIn: 2.5f),
                    Segment("news_crash", NewsCrashScene, "Breaking News", playable: false, fadeOut: 0.5f, fadeIn: 0.8f),
                    Segment("rescue", RescueScene, "The Rescue", playable: false, fadeOut: 1.5f, fadeIn: 0f),
                    Segment("hospital", HospitalScene, "Ashby General", playable: false, fadeOut: 2f, fadeIn: 0f),
                    Segment("police", PoliceScene, "The Interview", playable: false, fadeOut: 1.5f, fadeIn: 2f),
                    Segment("news_missing", NewsMissingScene, "Appeal", playable: false, fadeOut: 1.5f, fadeIn: 0.8f),
                    Segment("jack_wakes", JackScene, "Jack", playable: true, fadeOut: 3f, fadeIn: 0f),
                };
                EditorUtility.SetDirty(chapter);
            }
            Persist(chapter);

            Catalog = CreateOrLoad<GameCatalog>($"{ProjectPaths.Chapters}/GameCatalog.asset", out bool catalogCreated);
            if (catalogCreated)
            {
                Catalog.mainMenuScene = MainMenuScene;
                Catalog.chapters = new List<ChapterDefinition> { chapter };
                EditorUtility.SetDirty(Catalog);
            }
            Persist(Catalog);
        }

        private static ChapterSegment Segment(string id, string scene, string title, bool playable, float fadeOut, float fadeIn) =>
            new ChapterSegment
            {
                segmentId = id,
                sceneName = scene,
                displayTitle = title,
                isPlayable = playable,
                autosaveOnEnter = true,
                fadeOutSeconds = fadeOut,
                fadeInSeconds = fadeIn
            };
    }
}
