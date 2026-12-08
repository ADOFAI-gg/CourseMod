using CourseMod.DataModel;
using CourseMod.Player;
using CourseMod.Utils;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace CourseMod.Tests {
	public class LevelPlayerStatsTests {
		[Test]
		public void CountsFollowTheArrayTheGameUpdatesInPlace() {
			using var stats = new LevelPlayerStats(4);
			var counts = HitMarginTools.DefaultHitMarginsCount; // the game reuses one array for the whole level

			counts[(int) HitMargin.XPerfect]++;
			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch { CurrentFloor = 1, HitMarginsCount = counts });

			counts[(int) HitMargin.XPerfect] += 3;
			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch { CurrentFloor = 4, HitMarginsCount = counts });

			Assert.AreEqual(4, stats.HitMarginsCount.CurrentValue[(int) HitMargin.XPerfect]);
		}

		[Test]
		public void XAccuraciesAreTheGameValuesOfTheLastHit() {
			using var stats = new LevelPlayerStats(4);

			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch {
				HitMarginsCount = HitMarginTools.DefaultHitMarginsCount,
				XAccuracy = .9f, ProgressiveXAccuracy = .45f, MaxPossibleXAccuracy = .95f,
			});

			Assert.AreEqual(.9f, stats.XAccuracy.CurrentValue);
			Assert.AreEqual(.45f, stats.ProgressiveXAccuracy.CurrentValue);
			Assert.AreEqual(.95f, stats.MaxPossibleXAccuracy.CurrentValue);
		}

		[Test]
		public void ResetStartsAtNothingJudged() {
			using var stats = new LevelPlayerStats(4);
			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch {
				HitMarginsCount = HitMarginTools.DefaultHitMarginsCount,
				XAccuracy = .5f, ProgressiveXAccuracy = .25f, MaxPossibleXAccuracy = .75f,
			});

			stats.Reset();

			Assert.AreEqual(1f, stats.XAccuracy.CurrentValue);
			Assert.AreEqual(0f, stats.ProgressiveXAccuracy.CurrentValue);
			Assert.AreEqual(1f, stats.MaxPossibleXAccuracy.CurrentValue);
		}
	}
}
