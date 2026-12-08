using System;
using System.Linq;

namespace CourseMod.DataModel {
	/// <summary>
	/// Upgrades play records saved by older versions to <see cref="CurrentVersion"/>.
	/// </summary>
	internal static class PlayRecordMigration {
		/// <summary>
		/// The <see cref="CoursePlayRecord.Version"/> new records are saved with.
		/// <list type="bullet">
		///   <item>1: X-accuracy counted Auto and Midspin floors. Before ADOFAI 3.4.1 the perfects weren't split
		///   (stored as <c>perfect</c>) and Midspin wasn't stored.</item>
		///   <item>2: X-accuracy as the game computes it, over player floors only.</item>
		/// </list>
		/// </summary>
		public const int CurrentVersion = 2;

		public static bool HasFailedLevel(CoursePlayRecord record) => record.Records?.Any(r => r.Failed) == true;

		/// <summary>
		/// Converts a version 1 record. Cleared levels convert exactly. A failed level's X-accuracy pads the player
		/// floors it didn't reach, and that needs <paramref name="failedLevelPlayerHitFloors"/> (the game's
		/// <c>PlayerHitFloors.Count</c> for that level). Without it every unreached floor counts as a player floor,
		/// which comes out slightly low when Auto or Midspin floors were left.
		/// </summary>
		public static CoursePlayRecord FromV1(CoursePlayRecord record, int? failedLevelPlayerHitFloors) =>
			new() {
				Version = CurrentVersion,
				Records = record.Records?.Select(r => FromV1(r, failedLevelPlayerHitFloors)).ToArray()
						  ?? Array.Empty<CourseLevelPlayRecord>(),
			};

		private static CourseLevelPlayRecord FromV1(CourseLevelPlayRecord record, int? failedLevelPlayerHitFloors) {
			var margins = record.HitMargins ?? SerializableHitMargins.Default;

			// TotalCount is the game's whole hitMarginsCount sum, so whatever the stored fields miss is Midspin
			// (records from before 3.4.1 never stored it). For later records this gives back the stored Midspin.
			var storedWithoutMidspin = margins.TooLate + margins.VeryLate + margins.LatePerfect
									   + margins.PerfectPlus + margins.XPerfect + margins.PerfectMinus + margins.LegacyPerfect
									   + margins.EarlyPerfect + margins.VeryEarly + margins.TooEarly
									   + margins.Miss + margins.Overload
									   + margins.Auto + margins.Overpress + margins.FailedFloor;

			margins = margins with {
				Midspin = Math.Max(margins.Midspin, margins.TotalCount - storedWithoutMidspin),
				TotalPerfects = margins.PerfectPlus + margins.XPerfect + margins.PerfectMinus + margins.LegacyPerfect,
			};

			var unhitPlayerFloors = 0;
			if (record.Failed) {
				var judgedPlayerFloors = margins.CountJudgedPlayerFloors();
				unhitPlayerFloors = failedLevelPlayerHitFloors is { } playerHitFloors
					? playerHitFloors - judgedPlayerFloors
					: record.TotalFloors - (judgedPlayerFloors + margins.Auto + margins.Midspin);
			}

			record.HitMargins = margins;
			record.XAccuracy = margins.EvaluateXAccuracy(unhitPlayerFloors);
			return record;
		}
	}
}
