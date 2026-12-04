using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CourseMod.Utils {
	public static class FileTools {
		/// <summary>
		/// Copies the folder of <paramref name="srcLevelPath"/> into the course's folder and returns the copied level's
		/// path. A level that already lives in the course folder is used as is. Existing folders are never overwritten:
		/// on a name clash the copy gets a unique name.
		/// </summary>
		public static string CopyLevelToCourseDir(string coursePath, string srcLevelPath) {
			var courseDir = Path.GetDirectoryName(Path.GetFullPath(coursePath))!;
			var levelPath = Path.GetFullPath(srcLevelPath);
			var srcDir = Path.GetDirectoryName(levelPath)!;

			if (IsSameOrInside(srcDir, courseDir))
				return levelPath;

			var dstDir = GetUniquePath(Path.Combine(courseDir, Path.GetFileName(srcDir)));
			// the course folder may itself live inside the level's folder; don't copy it into itself
			CopyDirectory(srcDir, dstDir, courseDir);

			LogTools.Log($"Copied level folder '{srcDir}' to '{dstDir}'");
			return Path.Combine(dstDir, Path.GetFileName(levelPath));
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

		private static void CopyDirectory(string src, string dst, string excludedDir) {
			Directory.CreateDirectory(dst);

			foreach (var file in Directory.GetFiles(src))
				File.Copy(file, Path.Combine(dst, Path.GetFileName(file)));

			foreach (var dir in Directory.GetDirectories(src)) {
				if (IsSameOrInside(dir, excludedDir))
					continue;

				CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)), excludedDir);
			}
		}

		private static string GetUniquePath(string path) {
			var candidate = path;
			for (var i = 1; Directory.Exists(candidate) || File.Exists(candidate); i++)
				candidate = $"{path} ({i})";

			return candidate;
		}

		private static StringComparison PathComparison =>
			Application.platform is RuntimePlatform.LinuxPlayer or RuntimePlatform.LinuxEditor
				? StringComparison.Ordinal
				: StringComparison.OrdinalIgnoreCase;

		private static string WithTrailingSeparator(string path) =>
			Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
			Path.DirectorySeparatorChar;

		internal static bool PathEquals(string a, string b) =>
			string.Equals(WithTrailingSeparator(a), WithTrailingSeparator(b), PathComparison);

		/// <summary>
		/// True when <paramref name="path"/> is <paramref name="parent"/> or somewhere below it.
		/// </summary>
		private static bool IsSameOrInside(string path, string parent) =>
			WithTrailingSeparator(path).StartsWith(WithTrailingSeparator(parent), PathComparison);
	}
}
