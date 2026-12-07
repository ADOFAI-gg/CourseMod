using JetBrains.Annotations;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace CourseMod.DataModel {
	[JsonObject(NamingStrategyType = typeof(CamelCaseNamingStrategy))]
	public struct CourseSettings {
		[CanBeNull] public string BackgroundSpritePath;

		// Courses saved before the rename to BackgroundSpritePath store it as "thumbnailFile".
		// Write-only, so it is read but never serialized; the course checksum and Id don't change.
		[JsonProperty("thumbnailFile"), UsedImplicitly]
		private string LegacyThumbnailFile {
			set => BackgroundSpritePath ??= value;
		}

		public int? CountdownSeconds;

		public float? AccuracyConstraint;
		public int? DeathConstraint;
		public int? LifeConstraint;
	}
}
