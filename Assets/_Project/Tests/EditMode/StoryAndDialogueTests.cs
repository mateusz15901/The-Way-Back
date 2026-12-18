using NUnit.Framework;
using TheWayBack.Core;
using TheWayBack.Narrative;

namespace TheWayBack.Tests
{
    public class StoryAndDialogueTests
    {
        [Test]
        public void StoryFlags_RaiseEventsOnlyOnChange()
        {
            var story = new StoryState();
            int changes = 0;
            story.FlagChanged += (_, __) => changes++;

            story.SetFlag("ch01.a");
            story.SetFlag("ch01.a");
            story.SetFlag("ch01.a", false);

            Assert.AreEqual(2, changes);
            Assert.IsFalse(story.HasFlag("ch01.a"));
        }

        [Test]
        public void ReadingTime_GrowsWithLength_AndHasMinimum()
        {
            float shortLine = DialogueLine.EstimateReadingSeconds("Jack?");
            float longLine = DialogueLine.EstimateReadingSeconds(
                "The car was found on its side about forty metres from the road, and paramedics only found you.");

            Assert.GreaterOrEqual(shortLine, 1.4f);
            Assert.Greater(longLine, shortLine);
        }
    }
}
