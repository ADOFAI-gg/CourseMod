using System;
using System.Collections.Generic;
using System.Linq;

namespace CourseMod.Utils {
	public static class HitMarginTools {
		public static int[] DefaultHitMarginsCount => new int[Enum.GetValues(typeof(HitMargin)).Length];
		public static bool TryGetHitMarginCount(int[] hitMargins, HitMargin hitMargin, out int count) {
			count = 0;

			var index = (int) hitMargin;
			if (hitMargins.Length <= index)
				return false;

			count = hitMargins[index];
			return true;
		}

		/// <summary>
		/// Judgments of floors the player has to hit, the ones that move the planet on. Misses and deaths stay on the
		/// floor, Auto and Midspin floors aren't player floors, and FailedFloor covers floors skipped by dying.
		/// </summary>
		private static readonly HitMargin[] JudgedPlayerFloorHitMargins = {
			HitMargin.VeryEarly, HitMargin.EarlyPerfect, HitMargin.PerfectMinus, HitMargin.XPerfect,
			HitMargin.PerfectPlus, HitMargin.LatePerfect, HitMargin.VeryLate, HitMargin.FailedFloor,
		};

		/// <summary>
		/// The judgement moves the planet on to the floor it judged: a hit, or a miss with No Fail.
		/// </summary>
		public static bool MovesThePlanetOn(this HitMargin hitMargin, bool noFail) =>
			hitMargin == HitMargin.FailMiss
				? noFail
				: hitMargin != HitMargin.FailedFloor && Array.IndexOf(JudgedPlayerFloorHitMargins, hitMargin) >= 0;

		public static int CountJudgedPlayerFloors(this int[] hitMarginsCount) =>
			JudgedPlayerFloorHitMargins.Sum(hitMargin => TryGetHitMarginCount(hitMarginsCount, hitMargin, out var count) ? count : 0);

		// Like the game's own XAcc, only player hit margins (those with a weight) count: Auto and Midspin are left out.
		public static float EvaluateXAccuracy(this int[] hitMarginsCount) =>
			EvaluateXAccuracyInternal(hitMarginsCount);
		public static float EvaluateAbsoluteXAccuracy(this int[] hitMarginsCount, int unhitPlayerFloors) =>
			EvaluateXAccuracyInternal(hitMarginsCount, 0, unhitPlayerFloors);
		public static float EvaluateMaxPossibleXAccuracy(this int[] hitMarginsCount, int unhitPlayerFloors) =>
			EvaluateXAccuracyInternal(hitMarginsCount, unhitPlayerFloors, unhitPlayerFloors);

		private static float EvaluateXAccuracyInternal(int[] hitMarginsCount, int padFloorSum = 0, int padFloorDivisor = 0) {
			var weightSum = (double) padFloorSum;
			var divisor = padFloorDivisor;

			for (var i = 0; i < hitMarginsCount.Length; i++) {
				if (((HitMargin) i).ToXAccWeight() is not { } weight) continue;
				weightSum += hitMarginsCount[i] * weight;
				divisor += hitMarginsCount[i];
			}

			return DivideXAccuracy(weightSum, divisor);
		}

		/// <summary>With nothing judged yet, X-accuracy is 100%.</summary>
		public static float DivideXAccuracy(double weightSum, int divisor) =>
			divisor <= 0
				? weightSum == 0 ? 1 : 0
				: (float) (weightSum / divisor);

		/// <summary>
		/// Changes the preset value to a simple value with no variance.
		/// </summary>
		/// <param name="preset">Preset to change.</param>
		/// <returns>
		/// <see cref="HitMarginPerfectTextPreset.Default"/>, <see cref="HitMarginPerfectTextPreset.ShowXPerfect"/>,
		/// <see cref="HitMarginPerfectTextPreset.ShowXPerfectAndSignedPerfects"/>, <see cref="HitMarginPerfectTextPreset.ShowSignedPerfects"/>
		/// </returns>
		public static HitMarginPerfectTextPreset RemoveVariance(this HitMarginPerfectTextPreset preset) =>
			preset switch {
				HitMarginPerfectTextPreset.ShowXPerfectWithParticle => HitMarginPerfectTextPreset.ShowXPerfect,
				HitMarginPerfectTextPreset.ShowXPerfectWithParticleAndSignedPerfects => HitMarginPerfectTextPreset.ShowXPerfectAndSignedPerfects,
				// HitMarginPerfectTextPreset.ShowXPerfect => HitMarginPerfectTextPreset.ShowXPerfect,
				// HitMarginPerfectTextPreset.ShowXPerfectAndSignedPerfects => HitMarginPerfectTextPreset.ShowXPerfectAndSignedPerfects,
				// HitMarginPerfectTextPreset.ShowSignedPerfects => HitMarginPerfectTextPreset.ShowSignedPerfects,
				_ => preset
			};

		/// <summary>
		/// Determines whether the given preset includes the display of signed perfect margins.
		/// </summary>
		/// <param name="preset">The preset to evaluate.</param>
		/// <returns>
		/// True if the preset includes <see cref="HitMarginPerfectTextPreset.ShowSignedPerfects"/>
		/// or <see cref="HitMarginPerfectTextPreset.ShowXPerfectAndSignedPerfects"/>; otherwise, false.
		/// </returns>
		public static bool IsShowSignedPerfects(this HitMarginPerfectTextPreset preset) =>
			preset.RemoveVariance() switch {
				HitMarginPerfectTextPreset.ShowSignedPerfects => true,
				HitMarginPerfectTextPreset.ShowXPerfectAndSignedPerfects => true,
				_ => false
			};
	}
}
