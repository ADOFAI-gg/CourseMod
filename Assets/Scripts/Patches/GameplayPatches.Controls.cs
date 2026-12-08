using System.Collections;
using System.Collections.Generic;
using CourseMod.Components.Scenes;
using CourseMod.Player;
using HarmonyLib;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace CourseMod.Patches {
	// Pause, restart and quit during a course: the game's pause menu is replaced by the course end screen.
	public static partial class GameplayPatches {
		private static void SetPaused(scrController controller, bool pauseState) {
			controller.paused = pauseState;
			controller.audioPaused = pauseState;
			controller.enabled = !pauseState;
			if (Session != null) Session.Paused = pauseState;

			if (!pauseState) return;

			var vfxPlus = scrVfxPlus.instance;
			if (vfxPlus) {
				var videoBg = vfxPlus.videoBG;
				if (videoBg) videoBg.Stop();
			}
		}

		[HarmonyPatch(typeof(PauseMenu), "GenerateButtons")]
		private static class HidePauseMenuLevelButtons {
			// the game's pause menu shows its level buttons only in scnGame; courses don't want them
			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
				TranspilerTools.ReplaceCalls(instructions,
					AccessTools.PropertyGetter(typeof(ADOBase), nameof(ADOBase.isScnGame)),
					AccessTools.Method(typeof(HidePauseMenuLevelButtons), nameof(IsScnGameAndNotCourse)));

			private static bool IsScnGameAndNotCourse() => Session == null && ADOBase.isScnGame;
		}

		[HarmonyPatch(typeof(scrController), nameof(scrController.QuitToMainMenu))]
		private static class QuitToCourseSelect {
			private static bool Prefix() {
				if (Session == null) return true;

				ADOBase.loader.LoadSceneWithTransition(WipeDirection.StartsFromRight, CourseSelectScene.SCENE_NAME);
				CourseSession.End();
				return false;
			}
		}

		[HarmonyPatch(typeof(scnGame), "Update")]
		private static class OpenEndScreenOnEscape {
			private static void Postfix() {
				var session = Session;
				if (session == null || session.PreventEscape) return;

				if (Input.GetKeyDown(KeyCode.Escape)) {
					SetPaused(scrController.instance, true);
					ShowCourseEndScreen(session, true);
				}
			}
		}

		[HarmonyPatch(typeof(scrController), nameof(scrController.TogglePauseGame))]
		private static class BlockPauseToggle {
			private static bool Prefix() => Session == null;
		}

		[HarmonyPatch(typeof(scrController), nameof(scrController.ResetCustomLevel))]
		private static class RedirectRestartToCourse {
			private static bool Prefix(ref IEnumerator __result) {
				var session = Session;
				if (session == null) return true;

				if (session.Player.Index.Value != 0) {
					session.Transition.RestartLevel();

					__result = new EmptyEnumerator();
					return false;
				}

				return true;
			}

			private class EmptyEnumerator : IEnumerator {
				public bool MoveNext() => false;
				public void Reset() { }
				public object Current => null;
			}
		}
	}
}
