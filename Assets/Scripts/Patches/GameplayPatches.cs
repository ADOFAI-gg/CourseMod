using System.Runtime.CompilerServices;
using CourseMod.Components.Scenes;
using CourseMod.Player;
using CourseMod.Utils;
using HarmonyLib;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CourseMod.Patches {
	// The game patches, one nested class per patch, split by concern over the GameplayPatches.*.cs files:
	// LevelStart (loading and starting levels), Outcome (fail, win, scoring) and Controls (pause, restart, quit).
	// Course-only patches bail out when no course is running (Session == null). State they share lives on
	// CourseSession, never in static fields here.
	[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
	public static partial class GameplayPatches {
		[CanBeNull]
		private static CourseTransitionScene Instance => CourseTransitionScene.Instance ? CourseTransitionScene.Instance : null;

		[CanBeNull] private static CourseSession Session => CourseSession.Current;

		/// <summary>
		/// The running course's player, or null. Use <see cref="CourseModApi.CurrentSession"/> instead.
		/// </summary>
		[CanBeNull]
		public static CoursePlayer CurrentCoursePlayer => CourseSession.Current?.Player;

		public static void RequestLevelStart() {
			if (Session != null) Session.PauseRequested = false;
		}

		public static void RequestLevelPause() {
			if (Session != null) Session.PauseRequested = true;
		}

		public static void KillPlayer(string deathReason) {
			// ignore non-custom level environment
			if (!scnGame.instance)
				return;

			// ignore environments unrelated to course
			var session = Session;
			if (session == null)
				return;

			var controller = scrController.instance;
			if (!controller) return;

			controller.playerOne.Die(false, false, "", true);
			LogTools.Log("Killed planetary system");

			if (!string.IsNullOrEmpty(deathReason))
				session.DesiredFailText = deathReason;
		}

		// Ends the course session; call CourseSession.End(). Dependent mods Harmony-patch this by name (use
		// CourseModApi.SessionEnded instead), so keep the name, and keep it from being inlined, or their patches stop
		// firing.
		[MethodImpl(MethodImplOptions.NoInlining)]
		internal static void ResetEverything() => CourseSession.EndCurrent();

		[HarmonyPatch(typeof(scnLevelSelect), "Update")]
		private static class EnterCourseScene {
			private static void Postfix() {
				if (RDInput.holdingControl && RDInput.holdingShift && Input.GetKeyDown(KeyCode.Comma))
					SceneManager.LoadScene(CourseSelectScene.SCENE_NAME);
			}
		}

		[HarmonyPatch(typeof(Persistence), nameof(Persistence.language), MethodType.Setter)]
		private static class SetupI18NOnSetLanguage {
			private static void Postfix() => I18N.SetupLanguage();
		}
	}
}
