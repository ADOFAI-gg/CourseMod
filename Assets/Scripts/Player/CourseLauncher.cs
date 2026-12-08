using System;
using System.IO;
using System.Linq;
using CourseMod.Components.Scenes;
using CourseMod.Utils;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CourseMod.Player {
	/// <summary>
	/// Starts a course: begins its session, then loads the transition scene with the game scene under it.
	/// </summary>
	internal static class CourseLauncher {
		/// <param name="returnSceneName">The scene to go back to when the player leaves; level select if null.</param>
		/// <param name="transitionSceneName">
		/// A scene with a <see cref="CourseTransitionSceneBase"/> to present the course; CourseMod's own if null.
		/// </param>
		/// <exception cref="ArgumentException">The transition scene can't be loaded.</exception>
		public static void Begin(CoursePlayer coursePlayer, [CanBeNull] string returnSceneName,
			[CanBeNull] string transitionSceneName = null) {
			var course = coursePlayer.Course;

			Assert.True(course.Levels.Select(l => l.AbsoluteFilePath).All(File.Exists),
				"One or more levels have missing files");
			Assert.False(course.Levels.Count == 0, "A course must have at least one level");

			// check a dependent mod's scene before the session begins, so a wrong name leaves nothing running
			if (transitionSceneName != null && !Application.CanStreamedLevelBeLoaded(transitionSceneName))
				throw new ArgumentException($"The transition scene '{transitionSceneName}' can't be loaded; is its " +
											"asset bundle loaded?", nameof(transitionSceneName));

			CourseSession.Begin(coursePlayer, returnSceneName);

			LogTools.Log($"course name: {course.Name}");
			LogTools.Log($"course desc: {course.Description}");
			LogTools.Log($"course creator: {course.Creator}");
			LogTools.Log($"course levels: {course.Levels.Count}");

			SceneManager.LoadScene(transitionSceneName ?? CourseTransitionScene.SCENE_NAME, LoadSceneMode.Single);
			SceneManager.LoadScene(GCNS.sceneGame, LoadSceneMode.Additive);

			LogTools.Log("Loaded all scenes");

#if DEBUG
			var courseChecksum = ChecksumTools.ComputeCourseChecksum(course).Hash;
			var levelsChecksum = string.Join(" ", course.Levels.Select(l => l.LevelMeta.Checksum));
			var gameplayChecksum = string.Join(" ", course.Levels.Select(l => l.LevelMeta.GameplayChecksum));

			LogTools.Log(
				$"CHECKSUM INFO\nCourse Checksum: {courseChecksum}\nLevels: {levelsChecksum}\nGameplay: {gameplayChecksum}");
#endif
		}
	}
}
