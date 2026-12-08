using System;
using System.Linq;
using CourseMod.DataModel;
using JetBrains.Annotations;

namespace CourseMod.Player {
	/// <summary>
	/// The outcome of one course attempt, for the end screen. A personal best has already been saved when this is
	/// published.
	/// </summary>
	public sealed class CourseEndSummary {
		internal CourseEndSummary(CourseResult result, [CanBeNull] CoursePlayRecord? previousBest) {
			Result = result;
			Record = result.ToStoredValue();
			PreviousBest = previousBest;
			FailReasons = result.FailReasons ?? Array.Empty<CourseFailReason>();
			IsPersonalBest = previousBest is not { } previous || previous.TotalAccuracy < Record.TotalAccuracy;
		}

		public CourseResult Result { get; }

		/// <summary>
		/// The attempt as a stored record, with its totals (<see cref="CoursePlayRecord.TotalAccuracy"/>,
		/// <see cref="CoursePlayRecord.TotalHitMargins"/>, <see cref="CoursePlayRecord.TotalFloors"/>).
		/// </summary>
		public CoursePlayRecord Record { get; }

		/// <summary>
		/// The personal best before this attempt, or null if the course had none.
		/// </summary>
		[CanBeNull]
		public CoursePlayRecord? PreviousBest { get; }

		/// <summary>
		/// This attempt replaced the personal best (it was saved).
		/// </summary>
		public bool IsPersonalBest { get; }

		/// <summary>
		/// Why the attempt failed; empty if it was cleared.
		/// </summary>
		public CourseFailReason[] FailReasons { get; }

		public bool Cleared => FailReasons.Length == 0;

		/// <summary>
		/// The record of level <paramref name="levelIndex"/>, or null if the attempt ended before it.
		/// </summary>
		public CourseLevelPlayRecord? GetLevelRecord(int levelIndex) =>
			Record.Records?.Where(r => r.LevelNumber == levelIndex).Cast<CourseLevelPlayRecord?>().FirstOrDefault();
	}
}
