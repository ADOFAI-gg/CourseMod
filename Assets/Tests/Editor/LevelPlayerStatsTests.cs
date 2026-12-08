using CourseMod.DataModel;
using CourseMod.Player;
using CourseMod.Utils;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace CourseMod.Tests {
	public class LevelPlayerStatsTests {
		[Test]
		public void XAccuracyFollowsCountsTheGameUpdatesInPlace() {
			using var stats = new LevelPlayerStats(4);
			var counts = HitMarginTools.DefaultHitMarginsCount; // the game reuses one array for the whole level

			counts[(int) HitMargin.XPerfect]++;
			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch { CurrentFloor = 1, HitMarginsCount = counts });
			var afterOneHit = stats.AbsoluteXAccuracy.CurrentValue;

			counts[(int) HitMargin.XPerfect] += 3;
			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch { CurrentFloor = 4, HitMarginsCount = counts });

			Assert.AreEqual(.25f, afterOneHit, 1e-6f);
			Assert.AreEqual(1f, stats.AbsoluteXAccuracy.CurrentValue, 1e-6f);
			Assert.AreEqual(4, stats.HitMarginsCount.CurrentValue[(int) HitMargin.XPerfect]);
		}

		[Test]
		public void FloorCountFromTheHitReplacesTheOneReadOnLoad() {
			// 4 tiles, so 4 floors are assumed on load, but the game counts 3 player floors once the level starts
			using var stats = new LevelPlayerStats(4);
			var counts = HitMarginTools.DefaultHitMarginsCount;

			counts[(int) HitMargin.XPerfect] = 3;
			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch {
				CurrentFloor = 3, HitMarginsCount = counts, PlayerHitFloorCount = 3,
			});

			Assert.AreEqual(1f, stats.AbsoluteXAccuracy.CurrentValue, 1e-6f);
			Assert.AreEqual(3, stats.PlayerHitFloorCount.Value);
		}

		[Test]
		public void FloorsLeftFromThePlanetBeatJudgementCounting() {
			// With No Fail two misses moved the planet on: 9 judged floors, 11 player floors, none left
			using var stats = new LevelPlayerStats(16);
			var counts = HitMarginTools.DefaultHitMarginsCount;
			counts[(int) HitMargin.XPerfect] = 9;
			counts[(int) HitMargin.FailMiss] = 2;

			stats.ScoreUpdated.OnNext(new LevelProgressFromPatch {
				CurrentFloor = 15, HitMarginsCount = counts, PlayerHitFloorCount = 11, PlayerFloorsLeft = 0,
			});

			Assert.AreEqual(counts.EvaluateXAccuracy(), stats.AbsoluteXAccuracy.CurrentValue, 1e-6f);
		}

		[Test]
		public void OnlyHitsAndNoFailMissesMoveThePlanetOn() {
			Assert.IsTrue(HitMargin.XPerfect.MovesThePlanetOn(false));
			Assert.IsTrue(HitMargin.VeryLate.MovesThePlanetOn(false));
			Assert.IsFalse(HitMargin.TooEarly.MovesThePlanetOn(true));
			Assert.IsFalse(HitMargin.FailOverload.MovesThePlanetOn(true));
			Assert.IsTrue(HitMargin.FailMiss.MovesThePlanetOn(true));
			Assert.IsFalse(HitMargin.FailMiss.MovesThePlanetOn(false));
		}
	}
}
