using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using ADOFAI;
using CourseMod.DataModel;
using GDMiniJSON;
using JetBrains.Annotations;
using Newtonsoft.Json.Linq;

namespace CourseMod.Utils {
	public static class ExportTools {
		private static readonly LevelEventType[] LevelEventTypesWithFileRefs = {
			LevelEventType.CustomBackground,
			LevelEventType.ColorTrack,
			// LevelEventType.RecolorTrack,
			LevelEventType.MoveDecorations,
			LevelEventType.AddDecoration,
			LevelEventType.AddParticle
		};

		private static readonly Dictionary<string, LevelEventType> LevelEventTypeNameToTypeWithFileRefs =
			LevelEventTypesWithFileRefs.ToDictionary(type => type.ToString(), type => type);

		private static string[] GetLevelFiles(string path) {
			var fileContent = File.ReadAllText(path);
			var lenientlyDeserializedObject = Json.Deserialize(fileContent);

			if (lenientlyDeserializedObject == null)
				goto return_empty;

			var rootObject = JObject.FromObject(lenientlyDeserializedObject);
			var settingsObject = rootObject[EditorConstants.key_settings];
			if (settingsObject == null)
				goto return_empty;

			if (!rootObject.TryGetValueAs(EditorConstants.key_actions, out JArray actionsArray))
				goto return_empty;

			if (!rootObject.TryGetValueAs(EditorConstants.key_decorations, out JArray decorationsArray))
				decorationsArray = new();

			var fileRefsFromLevelEvents = actionsArray.Concat(decorationsArray)
				.Select(GetFileRefOrNull);

			HashSet<string> fileRefs = new(fileRefsFromLevelEvents) {
				settingsObject[EditorConstants.key_previewIcon]?.Value<string>(),
				settingsObject[EditorConstants.key_previewImage]?.Value<string>(),
				settingsObject[EditorConstants.key_artistPermission]?.Value<string>(),
				settingsObject[EditorConstants.key_bgImage]?.Value<string>(),
				settingsObject[EditorConstants.key_songFilename]?.Value<string>(),
				settingsObject[EditorConstants.key_bgVideo]?.Value<string>(),
			};

			fileRefs.Remove(null);
			fileRefs.Remove("");

			var parentDirectory = Path.GetDirectoryName(path);

			// The game tolerates missing decoration/audio files, so a course with one must still import and export.
			var existing = new List<string>();
			foreach (var file in fileRefs.Select(f => StringTools.CombinePathNullable(parentDirectory, f))) {
				if (File.Exists(file)) existing.Add(file);
				else LogTools.Warning($"Skipping missing file referenced by {path}: {file}");
			}

			existing.Add(path);
			return existing.ToArray();

			return_empty:
			return Array.Empty<string>();

			bool IsTypeAndNonNull([CanBeNull] JToken token, JTokenType tokenType) =>
				token is { HasValues: true } && token.Type == tokenType;

			// JValue is always HasValues == false
			bool IsStringAndNonNull([CanBeNull] JToken token) =>
				token is { Type: JTokenType.String };

			bool TryGetEventType([CanBeNull] JToken levelEventToken, [CanBeNull] out string eventType) {
				eventType = null;

				if (!IsTypeAndNonNull(levelEventToken, JTokenType.Object))
					return false;

				var eventTypeToken = levelEventToken![EditorConstants.key_eventType];
				if (!IsStringAndNonNull(eventTypeToken))
					return false;

				eventType = eventTypeToken.Value<string>();
				return true;
			}

			string GetEventPropertyOrNull(JToken levelEventToken, string key) {
				var propertyToken = levelEventToken[key];

				if (!IsStringAndNonNull(propertyToken))
					return null;

				return propertyToken.Value<string>();
			}

			string GetFileRefOrNull([CanBeNull] JToken levelEventToken) {
				const string decorationImageKey = "decorationImage";
				if (!TryGetEventType(levelEventToken, out var eventTypeString) || eventTypeString == null)
					return null;

				if (!LevelEventTypeNameToTypeWithFileRefs.TryGetValue(eventTypeString, out var eventType))
					return null;

				return eventType switch {
					LevelEventType.CustomBackground => GetEventPropertyOrNull(levelEventToken, EditorConstants.key_bgImage),
					LevelEventType.ColorTrack => GetEventPropertyOrNull(levelEventToken, EditorConstants.key_trackTexture),
					// LevelEventType.RecolorTrack => GetEventPropertyOrNull(levelEventToken, EditorConstants.key_trackTexture),
					LevelEventType.MoveDecorations => GetEventPropertyOrNull(levelEventToken, decorationImageKey),
					LevelEventType.AddDecoration => GetEventPropertyOrNull(levelEventToken, decorationImageKey),
					LevelEventType.AddParticle => GetEventPropertyOrNull(levelEventToken, decorationImageKey),
					_ => null
				};
			}
		}

		public static void Zip([NotNull] string filename, Course course, [NotNull] string courseDirectory, [CanBeNull] string thumbnailPath) {
			var files = new HashSet<string> {
				course.FilePath
			};

			if (!string.IsNullOrEmpty(thumbnailPath) && File.Exists(thumbnailPath))
				files.Add(thumbnailPath);

			foreach (var level in course.Levels)
				foreach (var file in GetLevelFiles(level.AbsoluteFilePath))
					files.Add(file);

			using var stream = new FileStream(Path.Combine(courseDirectory, filename), FileMode.Create);
			using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

			foreach (var file in files)
				archive.CreateEntryFromFile(file, GetTargetFileName(courseDirectory, null, file).Replace('\\', '/'));
		}

		public static void CopyFiles([CanBeNull] string targetDirectory, [NotNull] string coursePath) {
			var course = CourseCollection.ReadSingleCourse(coursePath);
			var files = new HashSet<string> {
				course.FilePath
			};

			var courseDirectory = Path.GetDirectoryName(coursePath);
			var relativeThumbnailPath = course.Settings.BackgroundSpritePath;

			if (!string.IsNullOrEmpty(relativeThumbnailPath)) {
				var thumbnailPath = StringTools.CombinePathNullable(courseDirectory, course.Settings.BackgroundSpritePath);

				if (File.Exists(thumbnailPath))
					files.Add(thumbnailPath);
			}

			foreach (var level in course.Levels)
				foreach (var file in GetLevelFiles(level.AbsoluteFilePath))
					files.Add(file);

			foreach (var file in files) {
				var dist = GetTargetFileName(courseDirectory, targetDirectory, file);
				var distDirectory = Path.GetDirectoryName(dist);

				if (!Directory.Exists(distDirectory))
					Directory.CreateDirectory(distDirectory!);

				File.Copy(file, dist, true);
			}
		}

		/// <summary>
		/// Copies what a course uses (its thumbnail, its levels and the files they reference) from the course's folder
		/// into the folder of <paramref name="targetCoursePath"/>, keeping their layout, and returns the course pointed
		/// at the copies. A file already in the target is overwritten when its contents differ. A level outside the course's folder isn't
		/// copied: its path is rewritten to keep pointing at the original.
		/// </summary>
		public static Course CopyCourseAssets(Course course, [NotNull] string targetCoursePath) {
			var sourceDirectory = Path.GetDirectoryName(course.FilePath);
			var targetDirectory = Path.GetDirectoryName(targetCoursePath)!;
			course.FilePath = targetCoursePath;

			if (string.IsNullOrEmpty(sourceDirectory) ||
				string.Equals(Path.GetFullPath(sourceDirectory), Path.GetFullPath(targetDirectory), StringComparison.Ordinal))
				return course;

			ref var settings = ref course.Settings;
			if (!string.IsNullOrEmpty(settings.BackgroundSpritePath)) {
				var source = Path.Combine(sourceDirectory, settings.BackgroundSpritePath);

				// A thumbnail outside the course folder is copied next to the course file.
				if (!IsInsideDirectory(settings.BackgroundSpritePath))
					settings.BackgroundSpritePath = Path.GetFileName(source);

				CopyIfDifferent(source, Path.Combine(targetDirectory, settings.BackgroundSpritePath));
			}

			var levels = new List<CourseLevel>(course.Levels.Count);
			foreach (var original in course.Levels) {
				var level = original;

				if (!IsInsideDirectory(level.Path) || !File.Exists(level.AbsoluteFilePath)) {
					if (!IsInsideDirectory(level.Path))
						level.Path = Path.GetRelativePath(targetDirectory, level.AbsoluteFilePath);
					else
						LogTools.Warning($"Not copying missing level {level.AbsoluteFilePath}");

					levels.Add(level);
					continue;
				}

				var files = GetLevelFiles(level.AbsoluteFilePath).ToList();
				if (level.GetCutsceneFileUrl() is { } cutscene)
					files.Add(cutscene);

				foreach (var file in files) {
					var relative = Path.GetRelativePath(sourceDirectory, file);

					if (IsInsideDirectory(relative))
						CopyIfDifferent(file, Path.Combine(targetDirectory, relative));
					else
						LogTools.Warning($"Not copying {file}: it is outside the course folder {sourceDirectory}");
				}

				level.AbsoluteFilePath = Path.Combine(targetDirectory, level.Path);
				levels.Add(level);
			}

			course.Levels = levels;
			return course;

			static bool IsInsideDirectory([NotNull] string relativePath) =>
				!Path.IsPathRooted(relativePath) &&
				relativePath != ".." &&
				!relativePath.StartsWith("../", StringComparison.Ordinal) &&
				!relativePath.StartsWith("..\\", StringComparison.Ordinal);

			static void CopyIfDifferent(string source, string destination) {
				if (!File.Exists(source)) {
					LogTools.Warning($"Not copying missing file {source}");
					return;
				}

				if (File.Exists(destination)) {
					if (FilesAreEqual(source, destination))
						return;

					LogTools.Warning($"Overwriting {destination} with {source}");
				}

				Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
				File.Copy(source, destination, true);
			}

			static bool FilesAreEqual(string a, string b) {
				if (new FileInfo(a).Length != new FileInfo(b).Length)
					return false;

				using var streamA = File.OpenRead(a);
				using var streamB = File.OpenRead(b);
				var bufferA = new byte[81920];
				var bufferB = new byte[81920];

				int read;
				while ((read = streamA.Read(bufferA, 0, bufferA.Length)) > 0) {
					var offset = 0;
					while (offset < read) {
						var readB = streamB.Read(bufferB, offset, read - offset);
						if (readB == 0) return false;
						offset += readB;
					}

					if (!bufferA.AsSpan(0, read).SequenceEqual(bufferB.AsSpan(0, read)))
						return false;
				}

				return true;
			}
		}

		[NotNull]
		private static string GetTargetFileName([CanBeNull] string relativeRoot, [CanBeNull] string parentDirectory, [NotNull] string file) {
			var targetFileName = Path.GetFileName(file);

			if (targetFileName.EndsWith(".course", StringComparison.OrdinalIgnoreCase))
				file = StringTools.CombinePathNullable(Path.GetDirectoryName(file), "main.course");

			return StringTools.CombinePathNullable(parentDirectory, Path.GetRelativePath(relativeRoot, file));
		}
	}
}
