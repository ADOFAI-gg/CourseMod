using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace CourseMod.DataModel {
	[JsonObject(NamingStrategyType = typeof(CamelCaseNamingStrategy))]
	public struct CourseLevelPlayRecord : IEquatable<CourseLevelPlayRecord> {
		public string CourseChecksum;
		public string GameplayChecksum;
		public int LevelNumber;

		public float XAccuracy;
		public SerializableHitMargins HitMargins;
		public int TotalFloors;

		public bool Failed;

		public bool Equals(CourseLevelPlayRecord other) => CourseChecksum == other.CourseChecksum && GameplayChecksum == other.GameplayChecksum && LevelNumber == other.LevelNumber && XAccuracy.Equals(other.XAccuracy) && Equals(HitMargins, other.HitMargins) && TotalFloors == other.TotalFloors;
		public override bool Equals(object obj) => obj is CourseLevelPlayRecord other && Equals(other);
		public override int GetHashCode() => HashCode.Combine(CourseChecksum, GameplayChecksum, LevelNumber, XAccuracy, HitMargins, TotalFloors);
	}
}
