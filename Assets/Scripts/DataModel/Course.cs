using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CourseMod.Utils;
using JetBrains.Annotations;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace CourseMod.DataModel {
	[JsonObject(NamingStrategyType = typeof(CamelCaseNamingStrategy), ItemNullValueHandling = NullValueHandling.Ignore)]
	public struct Course {
		public int Version;
		public string Name;
		public string Description;
		public string Creator;

		public CourseSettings Settings;

		public List<CourseLevel> Levels;
		[CanBeNull] public List<GeneratedCourseLevelInfo> ReadonlyLevelsInfo;

		[JsonIgnore] public string FilePath;
		[JsonIgnore] public static Course Default => _default;
		[JsonIgnore] private static Course _default;

		[JsonIgnore] public string Id => ComputeId();

		/// <summary>
		/// Identifies the course by its levels' gameplay, read from the level files (falling back to the file hash,
		/// then to the checksum stored in the .course file, when a level can't be read). Courses without levels use their metadata.
		/// Changing this changes the PB file names in Records/; see <see cref="TryMigrateLegacyRecord"/>.
		/// </summary>
		private string ComputeId() {
			if (Levels is not { Count: > 0 })
				return ComputeMetaId();

			// The file hash keeps Ids distinct if the gameplay checksum can't be computed for a level.
			var levelSum = string.Join("\x1B", Levels.Select(l => {
				var meta = l.LevelMeta;
				return meta?.GameplayChecksum ?? meta?.Checksum ?? l.GameplayChecksum;
			}));
			return ChecksumTools.ComputeChecksum(levelSum).Hash;
		}

		/// <summary>
		/// The Id used before 0.2.0: built from the checksums stored in the .course file, which are nulled for files
		/// without a version, so every unversioned course with N levels shared one Id.
		/// </summary>
		private string ComputeLegacyId() {
			if (Levels is not { Count: > 0 })
				return ComputeMetaId();

			return ChecksumTools.ComputeChecksum(string.Join("\x1B", Levels.Select(l => l.GameplayChecksum))).Hash;
		}

		private string ComputeMetaId() =>
			ChecksumTools.ComputeChecksum(string.Join("\x1B", Name, Description, Creator)).Hash;

		[CanBeNull]
		public CoursePlayRecord? GetPlayRecord() {
			if (CourseCollection.CourseRecords.TryGetValue(Id, out var record))
				return record;
			var recordPath = GetPlayRecordPath();

			if (!File.Exists(recordPath) && !TryMigrateLegacyRecord(recordPath))
				return null;

			var result = ReadRecord(recordPath);
			if (result is not { Version: 1 } v1)
				return result;

			// A failed level needs its loaded level to convert exactly, so such a record stays version 1 on disk until
			// then (see CompleteRecordMigration) and is converted approximately here.
			var migrated = PlayRecordMigration.FromV1(v1, null);
			if (!PlayRecordMigration.HasFailedLevel(v1)) {
				SaveRecord(migrated);
				LogTools.Log($"Migrated the record of course [{Name}] to version {migrated.Version}");
			}

			return migrated;
		}

		/// <summary>
		/// Finishes migrating a version 1 record whose failed level is <paramref name="levelIndex"/>, now that the
		/// level is loaded and its player floors are known.
		/// </summary>
		internal void CompleteRecordMigration(int levelIndex, int playerHitFloorCount) {
			var recordPath = GetPlayRecordPath();
			if (!File.Exists(recordPath))
				return;

			try {
				if (ReadRecord(recordPath) is not { Version: 1 } v1 ||
					!v1.Records.Any(r => r.Failed && r.LevelNumber == levelIndex))
					return;

				var migrated = PlayRecordMigration.FromV1(v1, playerHitFloorCount);
				SaveRecord(migrated);

				if (CourseCollection.CourseRecords.ContainsKey(Id))
					CourseCollection.CourseRecords[Id] = migrated;

				LogTools.Log($"Migrated the record of course [{Name}] to version {migrated.Version} on loading level {levelIndex}");
			} catch (Exception e) {
				LogTools.Error($"Error migrating the record of course [{Name}]");
				LogTools.Exception(e);
			}
		}

		[CanBeNull]
		private static CoursePlayRecord? ReadRecord(string recordPath) {
			var result = JsonConvert.DeserializeObject<CoursePlayRecord?>(File.ReadAllText(recordPath));

			if (result is { Version: < 1 }) result = null;

			return result;
		}

		/// <summary>
		/// Copies the PB stored under the legacy Id to <paramref name="recordPath"/>, if that record was made on this
		/// exact course (its levels' course checksum matches). The legacy file is left in place.
		/// </summary>
		private bool TryMigrateLegacyRecord(string recordPath) {
			var legacyPath = Path.Combine(ModDataStorage.CourseRecordDirectory, ComputeLegacyId());
			if (legacyPath == recordPath || !File.Exists(legacyPath))
				return false;

			try {
				if (ReadRecord(legacyPath) is not { Records: { Length: > 0 } levelRecords })
					return false;

				var courseChecksum = ChecksumTools.ComputeCourseChecksum(this).Hash;
				if (levelRecords.Any(r => r.CourseChecksum != courseChecksum))
					return false;

				File.Copy(legacyPath, recordPath);
				LogTools.Log($"Migrated the record of course [{Name}] from {Path.GetFileName(legacyPath)} to {Id}");
				return true;
			} catch (Exception e) {
				LogTools.Error($"Error migrating the legacy record of course [{Name}]");
				LogTools.Exception(e);
				return false;
			}
		}

		public string GetPlayRecordPath() {
			var recordsPath = ModDataStorage.CourseRecordDirectory;

			if (!Directory.Exists(recordsPath))
				Directory.CreateDirectory(recordsPath);

			return Path.Combine(recordsPath, Id);
		}

		public void SaveRecord(CoursePlayRecord? record) {
			var json = JsonConvert.SerializeObject(record);
			File.WriteAllText(GetPlayRecordPath(), json);
		}

		public string GetDefaultExportFilename() =>
			$"{string.Join("_", Name.Split(Path.GetInvalidFileNameChars()))}";

		public void GenerateReadonlyLevelsInfo() {
			ReadonlyLevelsInfo = (from level in Levels
								  let meta = level.LevelMeta
								  select new GeneratedCourseLevelInfo {
									  Artist = meta.Artist, Song = meta.Song, Creator = meta.Creator, Tiles = meta.Tiles
								  }).ToList();
		}

		static Course() {
			_default = new Course {
				Version = 1,
				Levels = new List<CourseLevel>(),
				Name = "",
				Description = "",
				Creator = "",
				Settings = new CourseSettings()
			};
		}
	}
}
