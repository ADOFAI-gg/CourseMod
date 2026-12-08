using System;
using CourseMod.Patches;
using CourseMod.Utils;
using JetBrains.Annotations;

namespace CourseMod.Player {
	/// <summary>
	/// One course run, from <see cref="Begin"/> until the player leaves the course. It owns the
	/// <see cref="CoursePlayer"/> and the state the gameplay patches share, so a session starts with fresh state and
	/// ending it clears all of it in one place.
	/// </summary>
	internal sealed class CourseSession {
		/// <summary>
		/// The running session, or null when no course is being played.
		/// </summary>
		[CanBeNull]
		public static CourseSession Current { get; private set; }

		public readonly CoursePlayer Player;

		/// <summary>
		/// The flow between the levels, which the transition scene presents.
		/// </summary>
		public readonly CourseTransition Transition;

		/// <summary>
		/// The scene to go back to when the player leaves; level select if null.
		/// </summary>
		[CanBeNull]
		public readonly string ReturnSceneName;

		// State shared by the gameplay patches. It belongs to this session only.

		/// <summary>
		/// The game controller is paused by the course (countdown, end screen).
		/// </summary>
		public bool Paused;

		/// <summary>
		/// The course transition holds the level back until it proceeds.
		/// </summary>
		public bool PauseRequested;

		/// <summary>
		/// Escape doesn't open the end screen (the level was just won, or is still loading).
		/// </summary>
		public bool PreventEscape;

		public bool DisplayedEndScreen;

		/// <summary>
		/// Shown on the fail screen instead of the game's text, then cleared.
		/// </summary>
		[CanBeNull]
		public string DesiredFailText;

		/// <summary>
		/// When the current level was won (unscaled time); infinity once it has been handled.
		/// </summary>
		public float? WonTime;

		/// <summary>
		/// Frames since the level was told to start, or null while no start is pending.
		/// </summary>
		public int? FramesSinceLevelStart;

		/// <summary>
		/// Runs once on the first controller update after the level loads.
		/// </summary>
		[CanBeNull]
		public Action OnLevelLoaded;

		private CourseSession(CoursePlayer player, [CanBeNull] string returnSceneName) {
			Player = player;
			ReturnSceneName = returnSceneName;
			Transition = new CourseTransition(player, returnSceneName);
		}

		/// <summary>
		/// Starts a session for <paramref name="player"/>, ending the running one first.
		/// </summary>
		public static CourseSession Begin(CoursePlayer player, [CanBeNull] string returnSceneName) {
			if (Current != null) {
				LogTools.Warning("A course began while another was running; ending the old one");
				End();
			}

			Current = new CourseSession(player, returnSceneName);
			CourseModApi.RaiseSessionStarted(player);
			return Current;
		}

		/// <summary>
		/// Ends the running session, if any.
		/// </summary>
		/// <remarks>Goes through <see cref="GameplayPatches.ResetEverything"/>, which dependent mods patch.</remarks>
		public static void End() => GameplayPatches.ResetEverything();

		/// <summary>
		/// The body of <see cref="GameplayPatches.ResetEverything"/>; call <see cref="End"/> instead.
		/// </summary>
		internal static void EndCurrent() {
			var ended = Current;
			if (ended == null)
				return;

			Current = null;
			CourseModApi.RaiseSessionEnded(ended.Player);
			ended.Transition.Dispose();
			ended.Player.Dispose();
			LogTools.Log("Course session ended");
		}
	}
}
