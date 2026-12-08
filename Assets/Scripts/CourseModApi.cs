using System;
using CourseMod.Components.Scenes;
using CourseMod.DataModel;
using CourseMod.Patches;
using CourseMod.Player;
using CourseMod.Utils;
using JetBrains.Annotations;

namespace CourseMod {
	/// <summary>
	/// The supported entry point for other mods. Members of this class follow semantic versioning: they are only
	/// removed or changed in a major version. Prefer it over CourseMod's other public types, which may change.
	/// </summary>
	/// <remarks>
	/// Dependent mods bind to whatever CourseMod the player has installed, so require a minimum version in their
	/// Info.json, e.g. <c>"Requirements": ["CourseMod-0.2.0"]</c>, and check <see cref="Version"/> at runtime for
	/// features newer than that. Don't copy the version into a <c>const</c>: constants are compiled into the caller.
	/// Event handlers run on the main thread; an exception in one is logged and doesn't stop the others.
	/// </remarks>
	[PublicAPI]
	public static class CourseModApi {
		/// <summary>
		/// The installed CourseMod's version (pre-release labels dropped), or null before it's loaded.
		/// </summary>
		[CanBeNull]
		public static Version Version => Entry.ModEntry?.Version;

		/// <summary>
		/// The course being played, or null when no course is running.
		/// </summary>
		[CanBeNull]
		public static CoursePlayer CurrentSession => CourseSession.Current?.Player;

		public static bool IsCourseRunning => CurrentSession != null;

		/// <summary>
		/// The running course's flow between its levels (phase, countdown, result, retry/quit), or null when no course
		/// is running. A custom transition scene presents it; see <see cref="CourseTransitionSceneBase"/>. Since 0.3.0.
		/// </summary>
		[CanBeNull]
		public static CourseTransition CurrentTransition => CourseSession.Current?.Transition;

		/// <summary>
		/// Raised when a course starts, before its first level loads.
		/// </summary>
		public static event Action<CoursePlayer> SessionStarted;

		/// <summary>
		/// Raised when a level of the running course finishes, cleared or failed.
		/// </summary>
		public static event Action<CourseLevelPlayRecord> LevelFinished;

		/// <summary>
		/// Raised when a course attempt ends (cleared or failed). A session can hold several attempts.
		/// </summary>
		public static event Action<CourseResult> CourseEnded;

		/// <summary>
		/// Raised once when the player leaves the course, after which <see cref="CurrentSession"/> is null. Replaces
		/// patching <c>GameplayPatches.ResetEverything</c>.
		/// </summary>
		public static event Action<CoursePlayer> SessionEnded;

		/// <summary>
		/// Reads a .course file. Level paths are resolved relative to it.
		/// </summary>
		public static Course ReadCourse(string courseFilePath) => CourseCollection.ReadSingleCourse(courseFilePath);

		/// <summary>
		/// Starts playing <paramref name="course"/>.
		/// </summary>
		/// <param name="returnSceneName">The scene to go back to when the player leaves; level select if null.</param>
		public static void BeginCourse(Course course, [CanBeNull] string returnSceneName = null) {
			CourseLauncher.Begin(new CoursePlayer(course), returnSceneName);
		}

		/// <summary>
		/// Starts playing <paramref name="course"/> with <paramref name="options"/>, e.g. through the dependent mod's own
		/// transition scene (<see cref="CourseStartOptions.TransitionSceneName"/>). Since 0.3.0.
		/// </summary>
		/// <exception cref="ArgumentException">The transition scene can't be loaded; no course was started.</exception>
		public static void BeginCourse(Course course, [CanBeNull] CourseStartOptions options) {
			CourseLauncher.Begin(new CoursePlayer(course), options?.ReturnSceneName, options?.TransitionSceneName);
		}

		/// <summary>
		/// The checksum of the course's levels and settings, stored in every play record.
		/// </summary>
		public static string ComputeCourseChecksum(Course course) => ChecksumTools.ComputeCourseChecksum(course).Hash;

		/// <summary>
		/// The title of CourseMod's course end screen. Null when that scene isn't loaded (also while a course runs
		/// through a custom transition scene); setting it then does nothing.
		/// </summary>
		[CanBeNull]
		public static string EndScreenTitle {
			get {
				var scene = CourseTransitionScene.Instance;
				return scene ? scene.endMenuTitle.text : null;
			}
			set {
				var scene = CourseTransitionScene.Instance;
				if (scene) scene.endMenuTitle.text = value;
			}
		}

		internal static void RaiseSessionStarted(CoursePlayer player) => Raise(SessionStarted, nameof(SessionStarted), player);
		internal static void RaiseLevelFinished(CourseLevelPlayRecord record) => Raise(LevelFinished, nameof(LevelFinished), record);
		internal static void RaiseCourseEnded(CourseResult result) => Raise(CourseEnded, nameof(CourseEnded), result);
		internal static void RaiseSessionEnded(CoursePlayer player) => Raise(SessionEnded, nameof(SessionEnded), player);

		private static void Raise<T>([CanBeNull] Action<T> handlers, string eventName, T arg) {
#if DEBUG
			LogTools.Log($"CourseModApi.{eventName} ({handlers?.GetInvocationList().Length ?? 0} handlers)");
#endif
			if (handlers == null) return;

			foreach (var handler in handlers.GetInvocationList()) {
				try {
					((Action<T>) handler)(arg);
				} catch (Exception e) {
					LogTools.Error($"A CourseModApi event handler threw ({handler.Method.DeclaringType}.{handler.Method.Name})");
					LogTools.Exception(e);
				}
			}
		}
	}
}
