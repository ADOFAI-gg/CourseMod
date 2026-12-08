using CourseMod.DataModel;
using CourseMod.Player;
using NUnit.Framework;

namespace CourseMod.Tests {
	public class CourseEndSummaryTests {
		private static CourseLevelPlayRecord Level(int index, float xAccuracy, bool failed = false) =>
			new() { LevelNumber = index, XAccuracy = xAccuracy, TotalFloors = 100, Failed = failed };

		private static CourseResult Result(params CourseLevelPlayRecord[] records) => new() { Records = records };

		private static CoursePlayRecord Stored(params CourseLevelPlayRecord[] records) => Result(records).ToStoredValue();

		[Test]
		public void FirstAttemptIsAPersonalBest() {
			var summary = new CourseEndSummary(Result(Level(0, .9f)), null);

			Assert.IsTrue(summary.IsPersonalBest);
			Assert.IsNull(summary.PreviousBest);
		}

		[Test]
		public void BetterTotalReplacesThePersonalBest() {
			var summary = new CourseEndSummary(Result(Level(0, .9f), Level(1, .9f)), Stored(Level(0, .95f), Level(1, .8f)));

			Assert.IsTrue(summary.IsPersonalBest);
		}

		[Test]
		public void EqualOrWorseTotalKeepsThePersonalBest() {
			Assert.IsFalse(new CourseEndSummary(Result(Level(0, .9f)), Stored(Level(0, .9f))).IsPersonalBest);
			Assert.IsFalse(new CourseEndSummary(Result(Level(0, .5f)), Stored(Level(0, .9f))).IsPersonalBest);
		}

		[Test]
		public void FailReasonsMeanNotCleared() {
			var cleared = new CourseEndSummary(Result(Level(0, .9f)), null);
			var failed = new CourseEndSummary(
				new CourseResult { Records = new[] { Level(0, .5f, true) }, FailReasons = new[] { CourseFailReason.DeathConstraint } },
				null);

			Assert.IsTrue(cleared.Cleared);
			Assert.IsEmpty(cleared.FailReasons);
			Assert.IsFalse(failed.Cleared);
			Assert.AreEqual(CourseFailReason.DeathConstraint, failed.FailReasons[0]);
		}

		[Test]
		public void LevelRecordsAreFoundByLevelIndex() {
			var summary = new CourseEndSummary(Result(Level(0, .9f), Level(1, .8f)), null);

			Assert.AreEqual(.8f, summary.GetLevelRecord(1)?.XAccuracy);
			Assert.IsNull(summary.GetLevelRecord(2));
		}
	}
}
