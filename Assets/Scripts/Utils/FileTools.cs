using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CourseMod.Utils {
	public static class FileTools {
		public static string CopyLevelToCourseDir(string coursePath, string srcLevelPath) {
			string courseDir = Path.GetDirectoryName(Path.GetFullPath(coursePath))!;
			string srcDir = Path.GetDirectoryName(srcLevelPath);
			string dstDir = Path.Combine(courseDir, Path.GetFileName(srcDir)!)!;

			Debug.Log(courseDir + " " + srcDir + " " + dstDir);
			if (srcDir == dstDir) return srcLevelPath; // has no effect

			if (Directory.Exists(dstDir)) Directory.Delete(dstDir, true);
			RDDirectory.Copy(srcDir, dstDir, true);
			return Path.Combine(dstDir, Path.GetFileName(srcLevelPath)!);
		}

		/// <summary>
		/// Deletes a course installed under <paramref name="coursesRoot"/>. Its top-level folder is removed only when no
		/// other course lives in it; otherwise only the course file is. Nothing outside the root, or the root itself,
		/// is ever deleted.
		/// </summary>
		public static void DeleteCourse(string coursePath, string coursesRoot) {
			var file = Path.GetFullPath(coursePath);
			var root = Path.GetFullPath(coursesRoot);

			if (!IsSameOrInside(file, root) || PathEquals(file, root)) {
				LogTools.Warning($"Refusing to delete '{file}': it isn't inside '{root}'");
				return;
			}

			var relativeParts = Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar);
			if (relativeParts.Length == 1) {
				File.Delete(file);
				return;
			}

			var topLevelDir = Path.Combine(root, relativeParts[0]);
			var hasOtherCourses = Directory.GetFiles(topLevelDir, "*.course", SearchOption.AllDirectories)
				.Any(f => !PathEquals(Path.GetFullPath(f), file));

			if (hasOtherCourses)
				File.Delete(file);
			else
				Directory.Delete(topLevelDir, true);
		}

		private static StringComparison PathComparison =>
			Application.platform is RuntimePlatform.LinuxPlayer or RuntimePlatform.LinuxEditor
				? StringComparison.Ordinal
				: StringComparison.OrdinalIgnoreCase;

		private static string WithTrailingSeparator(string path) =>
			Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
			Path.DirectorySeparatorChar;

		private static bool PathEquals(string a, string b) =>
			string.Equals(WithTrailingSeparator(a), WithTrailingSeparator(b), PathComparison);

		/// <summary>True when <paramref name="path"/> is <paramref name="parent"/> or somewhere below it.</summary>
		private static bool IsSameOrInside(string path, string parent) =>
			WithTrailingSeparator(path).StartsWith(WithTrailingSeparator(parent), PathComparison);
	}
}
