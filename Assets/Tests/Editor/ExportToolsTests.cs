using System.IO;
using CourseMod.Utils;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace CourseMod.Tests {
	public class ExportToolsTests {
		private const string FixtureDirectory = "Assets/Tests/Editor/Fixtures/GoldenCourse";

		private string _root;

		[SetUp]
		public void SetUp() {
			_root = Path.Combine(Path.GetTempPath(), "CourseModTests-" + Path.GetRandomFileName());
			var source = Path.Combine(_root, "source");

			foreach (var file in Directory.GetFiles(FixtureDirectory, "*", SearchOption.AllDirectories)) {
				if (file.EndsWith(".meta")) continue;

				var destination = Path.Combine(source, Path.GetRelativePath(FixtureDirectory, file));
				Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
				File.Copy(file, destination);
			}

			File.WriteAllBytes(Path.Combine(source, "bg.png"), new byte[] { 1, 2, 3 });
		}

		[TearDown]
		public void TearDown() => Directory.Delete(_root, true);

		[Test]
		public void SaveAsCopiesThumbnailAndLevelsIntoTheNewFolder() {
			CourseCollection.Reset();
			var course = CourseCollection.ReadSingleCourse(Path.Combine(_root, "source", "main.course"));
			var target = Path.Combine(_root, "target", "renamed.course");

			var copied = ExportTools.CopyCourseAssets(course, target);

			Assert.AreEqual(target, copied.FilePath);
			Assert.AreEqual("bg.png", copied.Settings.BackgroundSpritePath);
			FileAssert.Exists(Path.Combine(_root, "target", "bg.png"));

			for (var i = 0; i < copied.Levels.Count; i++) {
				Assert.AreEqual(course.Levels[i].Path, copied.Levels[i].Path);
				Assert.AreEqual(Path.Combine(_root, "target", copied.Levels[i].Path), copied.Levels[i].AbsoluteFilePath);
				FileAssert.Exists(copied.Levels[i].AbsoluteFilePath);
			}
		}

		[Test]
		public void SaveAsOverwritesDifferingFilesInTheTargetFolder() {
			CourseCollection.Reset();
			var course = CourseCollection.ReadSingleCourse(Path.Combine(_root, "source", "main.course"));
			var stale = Path.Combine(_root, "target", course.Levels[0].Path);
			Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
			File.WriteAllText(stale, "stale");
			File.WriteAllBytes(Path.Combine(_root, "target", "bg.png"), new byte[] { 1, 2, 3 });

			ExportTools.CopyCourseAssets(course, Path.Combine(_root, "target", "main.course"));

			FileAssert.AreEqual(course.Levels[0].AbsoluteFilePath, stale);
			FileAssert.AreEqual(Path.Combine(_root, "source", "bg.png"), Path.Combine(_root, "target", "bg.png"));
		}

		[Test]
		public void SaveAsRepointsLevelsOutsideTheCourseFolder() {
			CourseCollection.Reset();
			var course = CourseCollection.ReadSingleCourse(Path.Combine(_root, "source", "main.course"));
			var outside = Path.Combine(_root, "elsewhere", "main.adofai");
			Directory.CreateDirectory(Path.GetDirectoryName(outside)!);
			File.Copy(course.Levels[0].AbsoluteFilePath, outside);

			var level = course.Levels[0];
			level.Path = Path.GetRelativePath(Path.Combine(_root, "source"), outside);
			level.AbsoluteFilePath = outside;
			course.Levels[0] = level;

			var copied = ExportTools.CopyCourseAssets(course, Path.Combine(_root, "target", "sub", "main.course"));

			Assert.AreEqual(outside, copied.Levels[0].AbsoluteFilePath);
			Assert.AreEqual(Path.GetFullPath(outside),
				Path.GetFullPath(Path.Combine(_root, "target", "sub", copied.Levels[0].Path)));
			FileAssert.DoesNotExist(Path.Combine(_root, "target", "elsewhere", "main.adofai"));
		}
	}
}
