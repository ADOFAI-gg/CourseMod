using System;
using System.Linq;
using CourseMod.DataModel;
using CourseMod.Utils;
using R3;
using UnityEngine;

namespace CourseMod.Player {
	public class LevelPlayerStats : IDisposable {
		public LevelPlayerStats(int totalTiles) {
			LatestHitMargin = ScoreUpdated.Select(score => score.CurrentHitMargin);

			// The game updates its counts array in place, and a reactive property only emits a changed value, so a copy
			// per hit is what makes everything derived from it update.
			HitMarginsCount = ScoreUpdated.Select(score => (int[]) score.HitMarginsCount?.Clone())
				.ToReadOnlyReactiveProperty(HitMarginTools.DefaultHitMarginsCount);

			Progress = ScoreUpdated.Select(score => (score.CurrentFloor + 1f) / totalTiles)
				.ToReadOnlyReactiveProperty(0);

			// The X-accuracies are the game's own (scrMarginTracker), passed along with every hit.
			XAccuracy = ScoreUpdated.Select(score => score.XAccuracy)
				.ToReadOnlyReactiveProperty(1);

			ProgressiveXAccuracy = ScoreUpdated.Select(score => score.ProgressiveXAccuracy)
				.ToReadOnlyReactiveProperty(0);

			MaxPossibleXAccuracy = ScoreUpdated.Select(score => score.MaxPossibleXAccuracy)
				.ToReadOnlyReactiveProperty(1);
		}

		public readonly Subject<LevelProgressFromPatch> ScoreUpdated = new();

		public readonly Observable<HitMargin?> LatestHitMargin;
		public readonly ReadOnlyReactiveProperty<int[]> HitMarginsCount;
		public readonly ReadOnlyReactiveProperty<float> Progress;
		/// <summary>The game's <c>percentXAcc</c>: over the judgements so far.</summary>
		public readonly ReadOnlyReactiveProperty<float> XAccuracy;

		/// <summary>The game's <c>progressiveXAcc</c>: over the whole level, floors not reached yet counting as 0.</summary>
		public readonly ReadOnlyReactiveProperty<float> ProgressiveXAccuracy;

		/// <summary>The game's <c>maxPossibleXAcc</c>: if every floor not reached yet were perfect.</summary>
		public readonly ReadOnlyReactiveProperty<float> MaxPossibleXAccuracy;

		public void Reset() {
			ScoreUpdated.OnNext(LevelProgressFromPatch.Default);
		}

		public void Dispose() {
			HitMarginsCount?.Dispose();
			Progress?.Dispose();
			XAccuracy?.Dispose();
			ProgressiveXAccuracy?.Dispose();
			MaxPossibleXAccuracy?.Dispose();
		}
	}
}
