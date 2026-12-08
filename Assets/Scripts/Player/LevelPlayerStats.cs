using System;
using System.Linq;
using CourseMod.DataModel;
using CourseMod.Utils;
using R3;
using UnityEngine;

namespace CourseMod.Player {
	public class LevelPlayerStats : IDisposable {
		public LevelPlayerStats(int totalTiles) {
			// Until the level is loaded, every tile is assumed to be a player floor.
			PlayerHitFloorCount = new(totalTiles);

			LatestHitMargin = ScoreUpdated.Select(score => score.CurrentHitMargin);

			// The game updates its counts array in place, and a reactive property only emits a changed value, so a copy
			// per hit is what makes everything derived from it (X-accuracy, the constraints) update.
			HitMarginsCount = ScoreUpdated.Select(score => (int[]) score.HitMarginsCount?.Clone())
				.ToReadOnlyReactiveProperty(HitMarginTools.DefaultHitMarginsCount);

			Progress = ScoreUpdated.Select(score => (score.CurrentFloor + 1f) / totalTiles)
				.ToReadOnlyReactiveProperty(0);

			XAccuracy = HitMarginsCount.Select(HitMarginTools.EvaluateXAccuracy)
				.ToReadOnlyReactiveProperty(0);

			// The count read on load isn't final: the game updates its player floors again when the level starts. Every
			// hit brings the current count, which is taken before the accuracies below are computed.
			_floorCountUpdates = ScoreUpdated
				.Where(score => score.PlayerHitFloorCount != null)
				.Subscribe(score => PlayerHitFloorCount.Value = score.PlayerHitFloorCount.Value);

			// Computed from each hit alone, not by combining two sources: that would emit a half-updated value in
			// between, which the max-possible constraint could fail on.
			AbsoluteXAccuracy = ScoreUpdated
				.Select(score => score.HitMarginsCount.EvaluateAbsoluteXAccuracy(PlayerFloorsLeft(score)))
				.ToReadOnlyReactiveProperty(0);

			MaxPossibleXAccuracy = ScoreUpdated
				.Select(score => score.HitMarginsCount.EvaluateMaxPossibleXAccuracy(PlayerFloorsLeft(score)))
				.ToReadOnlyReactiveProperty(1);
		}

		private readonly IDisposable _floorCountUpdates;

		private int PlayerFloorsLeft(LevelProgressFromPatch score) =>
			score.PlayerFloorsLeft ??
			PlayerFloorsLeft(score.HitMarginsCount, score.PlayerHitFloorCount ?? PlayerHitFloorCount.Value);

		private static int PlayerFloorsLeft(int[] hitMarginsCount, int playerHitFloorCount) =>
			Math.Max(0, playerHitFloorCount - hitMarginsCount.CountJudgedPlayerFloors());

		/// <summary>
		/// The level's floors the player has to hit (the game's <c>scrLevelMaker.PlayerHitFloors</c>): no Auto or
		/// Midspin floors and not the first tile. X-accuracy counts only these.
		/// </summary>
		public readonly ReactiveProperty<int> PlayerHitFloorCount;

		public readonly Subject<LevelProgressFromPatch> ScoreUpdated = new();

		public readonly Observable<HitMargin?> LatestHitMargin;
		public readonly ReadOnlyReactiveProperty<int[]> HitMarginsCount;
		public readonly ReadOnlyReactiveProperty<float> Progress;
		public readonly ReadOnlyReactiveProperty<float> XAccuracy;
		public readonly ReadOnlyReactiveProperty<float> AbsoluteXAccuracy;
		public readonly ReadOnlyReactiveProperty<float> MaxPossibleXAccuracy;

		public void Reset() {
			ScoreUpdated.OnNext(LevelProgressFromPatch.Default);
		}

		public void Dispose() {
			_floorCountUpdates?.Dispose();
			PlayerHitFloorCount?.Dispose();
			HitMarginsCount?.Dispose();
			Progress?.Dispose();
			XAccuracy?.Dispose();
			AbsoluteXAccuracy?.Dispose();
			MaxPossibleXAccuracy?.Dispose();
		}
	}
}
