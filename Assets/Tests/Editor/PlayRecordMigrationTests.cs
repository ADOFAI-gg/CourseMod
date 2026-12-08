using System.Linq;
using CourseMod.DataModel;
using CourseMod.Utils;
using Newtonsoft.Json;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace CourseMod.Tests {
	// A level of 440 floors: 400 player floors, 20 Auto and 20 Midspin.
	public class PlayRecordMigrationTests {
		private const float Tolerance = 1e-6f;

		private static CoursePlayRecord ReadV1(string levelJson) =>
			JsonConvert.DeserializeObject<CoursePlayRecord>(
				"{\"version\":1,\"records\":[" + levelJson + "]}");

		[Test]
		public void PreSplitRecordKeepsItsPerfectsAndRecoversMidspin() {
			// Before ADOFAI 3.4.1: one "perfect" count and no Midspin field; totalCount was the whole sum.
			var v1 = ReadV1("{\"levelNumber\":0,\"xAccuracy\":0.95,\"totalFloors\":440,\"failed\":false," +
							"\"hitMargins\":{\"perfect\":400,\"auto\":20,\"totalCount\":440}}");

			var level = PlayRecordMigration.FromV1(v1, null).Records.Single();

			Assert.AreEqual(400, level.HitMargins.LegacyPerfect);
			Assert.AreEqual(400, level.HitMargins.TotalPerfects);
			Assert.AreEqual(20, level.HitMargins.Midspin);
			Assert.AreEqual(1f, level.XAccuracy, Tolerance);
			Assert.IsTrue(level.HitMargins.IsPurePerfect(440));
		}

		[Test]
		public void ClearedLevelLeavesAutoAndMidspinOutOfXAccuracy() {
			var v1 = ReadV1("{\"levelNumber\":0,\"xAccuracy\":0.5,\"totalFloors\":440,\"failed\":false," +
							"\"hitMargins\":{\"perfect\":300,\"earlyPerfect\":100,\"auto\":20,\"totalCount\":440}}");

			var level = PlayRecordMigration.FromV1(v1, null).Records.Single();

			Assert.AreEqual((300 + 100 * .75f) / 400, level.XAccuracy, Tolerance);
		}

		[Test]
		public void PostSplitRecordKeepsItsMidspin() {
			var v1 = ReadV1("{\"levelNumber\":0,\"xAccuracy\":0.5,\"totalFloors\":440,\"failed\":false," +
							"\"hitMargins\":{\"perfectMinus\":100,\"xPerfect\":200,\"perfectPlus\":100," +
							"\"totalPerfects\":400,\"auto\":20,\"midspin\":20,\"totalCount\":440}}");

			var level = PlayRecordMigration.FromV1(v1, null).Records.Single();

			Assert.AreEqual(0, level.HitMargins.LegacyPerfect);
			Assert.AreEqual(20, level.HitMargins.Midspin);
			Assert.AreEqual(1f, level.XAccuracy, Tolerance);
		}

		[Test]
		public void FailedLevelPadsTheUnreachedPlayerFloors() {
			// Died after 100 player floors, 5 Auto and 5 Midspin; the death itself is a FailMiss.
			const string json = "{\"levelNumber\":2,\"xAccuracy\":0.2,\"totalFloors\":440,\"failed\":true," +
								"\"hitMargins\":{\"perfect\":100,\"auto\":5,\"miss\":1,\"totalCount\":111}}";

			var exact = PlayRecordMigration.FromV1(ReadV1(json), 400).Records.Single();
			var approximate = PlayRecordMigration.FromV1(ReadV1(json), null).Records.Single();

			Assert.AreEqual(5, exact.HitMargins.Midspin);
			Assert.AreEqual(100f / (100 + 1 + 300), exact.XAccuracy, Tolerance); // 300 player floors left
			Assert.AreEqual(100f / (100 + 1 + 330), approximate.XAccuracy, Tolerance); // every unreached tile counted
		}

		[Test]
		public void MigratedRecordIsTheCurrentVersionAndSavesNoPerfectKey() {
			var v1 = ReadV1("{\"levelNumber\":0,\"totalFloors\":3,\"failed\":false," +
							"\"hitMargins\":{\"perfect\":3,\"totalCount\":3}}");

			var migrated = PlayRecordMigration.FromV1(v1, null);
			var json = JsonConvert.SerializeObject(migrated);

			Assert.AreEqual(PlayRecordMigration.CurrentVersion, migrated.Version);
			StringAssert.Contains("\"legacyPerfect\":3", json);
			StringAssert.DoesNotContain("\"perfect\":", json);
			Assert.AreEqual(3, JsonConvert.DeserializeObject<CoursePlayRecord>(json).Records.Single().HitMargins.LegacyPerfect);
		}

		[Test]
		public void LiveXAccuracyIgnoresAutoAndMidspin() {
			var counts = HitMarginTools.DefaultHitMarginsCount;
			counts[(int) HitMargin.XPerfect] = 10;
			counts[(int) HitMargin.Auto] = 5;
			counts[(int) HitMargin.Midspin] = 5;

			Assert.AreEqual(1f, counts.EvaluateXAccuracy(), Tolerance);
			Assert.AreEqual(10, counts.CountJudgedPlayerFloors());
			Assert.AreEqual(10f / 20, counts.EvaluateAbsoluteXAccuracy(10), Tolerance);
		}
	}
}
