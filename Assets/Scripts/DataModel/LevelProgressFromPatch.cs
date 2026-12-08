using CourseMod.Utils;

namespace CourseMod.DataModel {
	public struct LevelProgressFromPatch {
		public int CurrentFloor;
		public HitMargin? CurrentHitMargin;
		public int[] HitMarginsCount;

		// The game's X-accuracies after this hit (scrMarginTracker), as fractions.

		/// <summary>Over the judgements so far (<c>percentXAcc</c>).</summary>
		public float XAccuracy;

		/// <summary>Over the whole level; floors not reached yet count as 0 (<c>progressiveXAcc</c>).</summary>
		public float ProgressiveXAccuracy;

		/// <summary>If every floor not reached yet were perfect (<c>maxPossibleXAcc</c>).</summary>
		public float MaxPossibleXAccuracy;

		public static readonly LevelProgressFromPatch Default = new() {
			CurrentFloor = 0,
			CurrentHitMargin = null,
			HitMarginsCount = HitMarginTools.DefaultHitMarginsCount,
			XAccuracy = 1,
			ProgressiveXAccuracy = 0,
			MaxPossibleXAccuracy = 1,
		};
	}
}
