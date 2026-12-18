using NUnit.Framework;
using TheWayBack.Core;
using TheWayBack.Core.Save;

namespace TheWayBack.Tests
{
    public class SaveSystemTests
    {
        private static SaveData MakeSave(string segment)
        {
            var story = new StoryState();
            story.SetFlag("ch01.drive_complete");
            story.SetCounter("ch01.notes_read", 2);
            var data = new SaveData
            {
                chapterId = "ch01",
                segmentId = segment,
                sceneName = "07_JackWakes",
                playTimeSeconds = 123.5f,
                story = story.ToData()
            };
            data.world.Add(new SaveEntry { key = "07_JackWakes/abc", json = "{\"open\":true}" });
            return data;
        }

        [Test]
        public void SaveThenLoad_RoundTripsAllFields()
        {
            var system = new SaveSystem(new InMemorySaveStorage());
            system.Save(1, MakeSave("jack"));

            Assert.IsTrue(system.TryLoad(1, out var loaded));
            Assert.AreEqual("ch01", loaded.chapterId);
            Assert.AreEqual("jack", loaded.segmentId);
            Assert.AreEqual(123.5f, loaded.playTimeSeconds, 0.001f);
            Assert.AreEqual(SaveData.CurrentVersion, loaded.version);
            Assert.AreEqual(1, loaded.world.Count);
            Assert.AreEqual("{\"open\":true}", loaded.world[0].json);

            var story = new StoryState();
            story.LoadFrom(loaded.story);
            Assert.IsTrue(story.HasFlag("ch01.drive_complete"));
            Assert.AreEqual(2, story.GetCounter("ch01.notes_read"));
        }

        [Test]
        public void TryLoadMostRecent_PicksNewestSlot()
        {
            var system = new SaveSystem(new InMemorySaveStorage());
            system.Save(2, MakeSave("hospital"));
            System.Threading.Thread.Sleep(5);
            system.Save(SaveSystem.AutosaveSlot, MakeSave("jack"));

            Assert.IsTrue(system.TryLoadMostRecent(out int slot, out var data));
            Assert.AreEqual(SaveSystem.AutosaveSlot, slot);
            Assert.AreEqual("jack", data.segmentId);
        }

        [Test]
        public void CorruptSave_FailsGracefully()
        {
            var storage = new InMemorySaveStorage();
            storage.Write(SaveSystem.KeyForSlot(1), "{ this is not json");
            var system = new SaveSystem(storage);

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(system.TryLoad(1, out var data));
            Assert.IsNull(data);
        }

        [Test]
        public void FutureVersion_IsRejected()
        {
            var storage = new InMemorySaveStorage();
            var save = MakeSave("jack");
            save.version = SaveData.CurrentVersion + 1;
            storage.Write(SaveSystem.KeyForSlot(1), UnityEngine.JsonUtility.ToJson(save));

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(new SaveSystem(storage).TryLoad(1, out _));
        }

        [Test]
        public void HasAnySave_ReflectsStorage()
        {
            var system = new SaveSystem(new InMemorySaveStorage());
            Assert.IsFalse(system.HasAnySave());
            system.Save(3, MakeSave("police"));
            Assert.IsTrue(system.HasAnySave());
            system.Delete(3);
            Assert.IsFalse(system.HasAnySave());
        }
    }
}
