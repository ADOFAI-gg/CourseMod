using System.IO;
using System.Linq;
using CourseMod.DataModel;
using CourseMod.Utils;
using Newtonsoft.Json;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace CourseMod.Tests {
	/// <summary>
	/// Freezes the values other mods and the Records/ folder depend on: <see cref="Course.Id"/> names the PB file,
	/// and <see cref="ChecksumTools.ComputeCourseChecksum"/> is stored in every record and used as a cache key.
	/// If one of these fails, the change renames PB files or invalidates stored keys. Only update an expected value
	/// together with a version bump and a migration.
	/// The level hashes were computed independently of this code (SHA-256 over the UTF-16LE gameplay string).
	/// </summary>
	public class CourseContractTests {
		private const string FixtureDirectory = "Assets/Tests/Editor/Fixtures/GoldenCourse";

		private const string Level1GameplayChecksum = "dd8822800b330828488302b09af8877ae75eb37d176ca3fdecec603884b1c6ff";
		private const string Level2GameplayChecksum = "1d1a82ed473493129b7a3aaad5409aa96c9f64ce778373c7ef098bf2ed314919";
		private const string CourseId = "e7259bbaad67b88e26946bb4bdf3cf18e58dfbe3c8a401d5f5a71c3ab6790cc2";
		private const string DefaultCourseId = "914e0e4a321bea77b9fa2ec932a286e1b7129ba56399d4d29cb55eb2536e24fc";
		private const string CourseChecksum = "4f804014e18dcb6840cc660bcf29ee693d35616d05bfc5bd60b0f1ce49d4656a";

		private static Course ReadFixture() {
			CourseCollection.Reset();
			return CourseCollection.ReadSingleCourse(Path.GetFullPath(Path.Combine(FixtureDirectory, "main.course")));
		}

		[Test]
		public void LevelGameplayChecksums() {
			var course = ReadFixture();
			Assert.AreEqual(Level1GameplayChecksum, course.Levels[0].LevelMeta?.GameplayChecksum);
			Assert.AreEqual(Level2GameplayChecksum, course.Levels[1].LevelMeta?.GameplayChecksum);
		}

		[Test]
		public void CourseIdComesFromLevelFiles() => Assert.AreEqual(CourseId, ReadFixture().Id);

		[Test]
		public void DefaultCourseIdIsUnchanged() => Assert.AreEqual(DefaultCourseId, Course.Default.Id);

		[Test]
		public void CourseChecksumIsUnchanged() =>
			Assert.AreEqual(CourseChecksum, ChecksumTools.ComputeCourseChecksum(ReadFixture()).Hash);

		[Test]
		public void LegacyThumbnailFileKeyIsReadButNotWritten() {
			var json = File.ReadAllText(Path.Combine(FixtureDirectory, "main.course"));
			var legacyJson = json.Replace("\"backgroundSpritePath\"", "\"thumbnailFile\"");
			Assert.AreNotEqual(json, legacyJson);

			var current = JsonConvert.DeserializeObject<Course>(json);
			var legacy = JsonConvert.DeserializeObject<Course>(legacyJson);

			Assert.AreEqual("bg.png", legacy.Settings.BackgroundSpritePath);
			StringAssert.DoesNotContain("thumbnailFile", JsonConvert.SerializeObject(legacy));
			Assert.AreEqual(ChecksumTools.ComputeCourseChecksum(current).Hash,
				ChecksumTools.ComputeCourseChecksum(legacy).Hash);
		}

		[Test]
		public void UnversionedCoursesWithEqualLevelCountsGetDistinctIds() {
			var course = ReadFixture();
			var first = course;
			first.Levels = course.Levels.Take(1).ToList();
			var second = course;
			second.Levels = course.Levels.Skip(1).ToList();

			Assert.AreNotEqual(first.Id, second.Id);
		}
	}
}
