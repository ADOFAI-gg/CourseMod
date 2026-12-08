using CourseMod.Utils;

namespace CourseMod.DataModel {
	public struct LevelProgressFromPatch {
		public int CurrentFloor;
		public HitMargin? CurrentHitMargin;
		public int[] HitMarginsCount;

		/// <summary>
		/// The game's current count of player floors (<c>scrLevelMaker.PlayerHitFloors</c>), or null if unknown. It's
		/// only final once the level has started, so it comes with every hit.
		/// </summary>
		public int? PlayerHitFloorCount;

		/// <summary>
		/// The player floors after <see cref="CurrentFloor"/>, which X-accuracy counts as unhit, or null if unknown. Taken
		/// from where the planet is rather than from the judgements: with No Fail a miss moves the planet on too.
		/// </summary>
		public int? PlayerFloorsLeft;

		public static readonly LevelProgressFromPatch Default = new() {
			CurrentFloor = 0,
			CurrentHitMargin = null,
			HitMarginsCount = HitMarginTools.DefaultHitMarginsCount,
		};
	}
}
