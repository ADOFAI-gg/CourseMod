using System;
using System.Collections.Generic;
using CourseMod.DataModel;
using CourseMod.Player;
using CourseMod.Utils;
using DG.Tweening;
using HarmonyLib;
using MonsterLove.StateMachine;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace CourseMod.Patches {
	// How a level ends: hits feed the constraint checker, a death fails the course, and a win advances to the next
	// level or the end screen.
	public static partial class GameplayPatches {
		[HarmonyPatch(typeof(scrMarginTracker), "AddHit")]
		private static class ConstraintCheckerHook {
			private static void Postfix(scrMarginTracker __instance, HitMargin hit) {
				var session = Session;
				if (session == null) return;

				var payload = new LevelProgressFromPatch {
					CurrentFloor = __instance.controller.currFloor.seqID,
					CurrentHitMargin = hit,
					HitMarginsCount = scrMistakesManager.marginTrackers[0].hitMarginsCount,
				};

				session.Player.CurrentLevelPlayer.CurrentValue?.Stats.ScoreUpdated.OnNext(payload);
			}
		}

		[HarmonyPatch(typeof(StateBehaviour), "ChangeState", typeof(Enum))]
		private static class ControllerStateTracker {
			public static States FutureState;

			private static void Postfix(StateBehaviour __instance, Enum newState) {
				if (__instance is not scrController) return;
				if (newState is not States state) return;

				FutureState = state;
			}
		}


		[HarmonyPatch(typeof(scrController), "FailAction")]
		private static class CourseFailDetector {
			private static void Postfix() {
				var player = Session?.Player;
				if (player is not { Failed: false }) return;
				if (ControllerStateTracker.FutureState is not (States.Fail or States.Fail2))
					return;

				player.FailFromGameMechanics();
			}
		}

		// TODO this patch is advised to be reworked after r135
		[HarmonyPatch(typeof(PlanetarySystem), "Die")]
		private static class ControllerFail2StateChangeActionOverrider {
			public static Tween ExplodeTween;

			private static Tween DoThisInstead(float delay, TweenCallback callback, bool ignoreTimeScale = true) {
				if (Session != null)
					return null;

				return ExplodeTween = DOVirtual.DelayedCall(delay, callback, ignoreTimeScale);
			}

			// Die() schedules the vanilla fail screen; courses show their own end screen instead
			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
				TranspilerTools.ReplaceCalls(instructions,
					AccessTools.Method(typeof(DOVirtual), nameof(DOVirtual.DelayedCall)),
					AccessTools.Method(typeof(ControllerFail2StateChangeActionOverrider), nameof(DoThisInstead)));
		}

		[HarmonyPatch(typeof(scrController), "Fail2_Update")]
		private static class CourseFailUpdate {
			private static bool Prefix(scrController __instance) {
				var session = Session;
				if (session == null)
					return true;

				Update(session, __instance);
				return false;
			}

			public static void Update(CourseSession session, scrController controller) {
				if (!session.DesiredFailText.IsNullOrEmpty()) {
					var targetText = controller.txtTryCalibrating;

					targetText.gameObject.SetActive(true);
					targetText.text = session.DesiredFailText;
					session.DesiredFailText = null;
				}

				if (!ADOBase.playerManager.AnyValidInputWasTriggered() || scrUIController.instance.isWipingToBlack)
					return;

				ShowEndScreen(session);
			}

			public static void ShowEndScreen(CourseSession session, bool failWithIntent = false) {
				if (session.DisplayedEndScreen)
					return;

				if (failWithIntent)
					session.Player.FailFromPlayerIntent();

				Instance?.ShowEndScreen();

				session.DisplayedEndScreen = true;
			}
		}

		[HarmonyPatch(typeof(scrController), "Update")]
		private static class CourseFailBackupUpdate {
			private static void Prefix(scrController __instance) {
				var session = Session;
				if (session == null)
					return;

				if (__instance.currentState != States.Fail)
					return;

				CourseFailUpdate.Update(session, __instance);
			}
		}

		[HarmonyPatch(typeof(scrController), "Won_Update")]
		private static class CourseLevelCompleteUpdate {
			private static bool Prefix() {
				var session = Session;
				if (session == null)
					return true;

				Update(session);

				return false;
			}

			private static void Update(CourseSession session) {
				const float NextLevelAwaitTime = 3;

				session.WonTime ??= Time.unscaledTime;
				var secondsSinceWon = Time.unscaledTime - session.WonTime.Value;
				if (secondsSinceWon < 1)
					return;

				var coursePlayer = session.Player;
				var levelIndex = coursePlayer.Index.Value;
				var maxLevelIndex = coursePlayer.LevelPlayers.Length - 1;

				if (!RDInput.mainPress &&
					(secondsSinceWon < NextLevelAwaitTime || levelIndex == maxLevelIndex))
					return;

				session.WonTime = float.PositiveInfinity;

				var currentPlayer = coursePlayer.CurrentLevelPlayer.CurrentValue;
				currentPlayer.Complete();

				LogTools.Log($"Completed level player {currentPlayer.Index}");

				if (currentPlayer.Index == maxLevelIndex)
					Instance?.ShowEndScreen();
				else
					Instance?.ShowCountdown();
			}
		}

		[HarmonyPatch(typeof(scrController), "OnLandOnPortal")]
		private static class MarkSuccess {
			private static void Postfix(scrController __instance) {
				if (!__instance.gameworld)
					return;

				var session = Session;
				if (session == null)
					return;

				session.WonTime = null;
				session.PreventEscape = true;
			}
		}
	}
}
