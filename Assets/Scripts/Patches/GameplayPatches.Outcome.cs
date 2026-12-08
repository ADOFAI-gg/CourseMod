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
		private static States _controllerFutureState;

		private static Tween _vanillaFailTween;

		private static void UpdateFailedLevel(CourseSession session, scrController controller) {
			if (!session.DesiredFailText.IsNullOrEmpty()) {
				var targetText = controller.txtTryCalibrating;

				targetText.gameObject.SetActive(true);
				targetText.text = session.DesiredFailText;
				session.DesiredFailText = null;
			}

			if (!ADOBase.playerManager.AnyValidInputWasTriggered() || scrUIController.instance.isWipingToBlack)
				return;

			ShowCourseEndScreen(session);
		}

		private static void ShowCourseEndScreen(CourseSession session, bool failWithIntent = false) {
			if (session.DisplayedEndScreen)
				return;

			if (failWithIntent)
				session.Player.FailFromPlayerIntent();

			session.Transition.EnterEnd();

			session.DisplayedEndScreen = true;
		}

		[HarmonyPatch(typeof(scrMarginTracker), nameof(scrMarginTracker.AddHit))]
		private static class FeedHitsToConstraintChecker {
			private static void Postfix(scrMarginTracker __instance, HitMargin hit) {
				var session = Session;
				if (session == null) return;

				var currentFloor = __instance.controller.currFloor.seqID;
				var playerFloors = scrLevelMaker.instance ? scrLevelMaker.instance.PlayerHitFloors : null;

				var payload = new LevelProgressFromPatch {
					CurrentFloor = currentFloor,
					CurrentHitMargin = hit,
					HitMarginsCount = scrMistakesManager.marginTrackers[0].hitMarginsCount,
					PlayerHitFloorCount = playerFloors?.Count,
					// AddHit runs before the planet moves on: the floor a hit judges still lies ahead of currFloor
					PlayerFloorsLeft = playerFloors == null
						? null
						: Math.Max(0, CountFloorsAfter(playerFloors, currentFloor) - (hit.MovesThePlanetOn(GCS.useNoFail) ? 1 : 0)),
				};

				session.Player.CurrentLevelPlayer.CurrentValue?.Stats.ScoreUpdated.OnNext(payload);
			}

			private static int CountFloorsAfter(IReadOnlyList<scrFloor> floors, int seqID) {
				var count = 0;
				for (var i = 0; i < floors.Count; i++)
					if (floors[i].seqID > seqID)
						count++;
				return count;
			}
		}

		[HarmonyPatch(typeof(StateBehaviour), nameof(StateBehaviour.ChangeState), typeof(Enum))]
		private static class TrackControllerState {
			private static void Postfix(StateBehaviour __instance, Enum newState) {
				if (__instance is not scrController) return;
				if (newState is not States state) return;

				_controllerFutureState = state;
			}
		}

		[HarmonyPatch(typeof(scrController), nameof(scrController.FailAction))]
		private static class FailCourseOnDeath {
			private static void Postfix() {
				var player = Session?.Player;
				if (player is not { Failed: false }) return;
				if (_controllerFutureState is not (States.Fail or States.Fail2)) return;

				player.FailFromGameMechanics();
			}
		}

		// TODO this patch is advised to be reworked after r135
		[HarmonyPatch(typeof(PlanetarySystem), nameof(PlanetarySystem.Die))]
		private static class SkipVanillaFailScreen {
			// Die() schedules the vanilla fail screen; courses show their own end screen instead
			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
				TranspilerTools.ReplaceCalls(instructions,
					AccessTools.Method(typeof(DOVirtual), nameof(DOVirtual.DelayedCall)),
					AccessTools.Method(typeof(SkipVanillaFailScreen), nameof(DelayedCallOutsideCourse)));

			private static Tween DelayedCallOutsideCourse(float delay, TweenCallback callback, bool ignoreTimeScale = true) {
				if (Session != null) return null;

				return _vanillaFailTween = DOVirtual.DelayedCall(delay, callback, ignoreTimeScale);
			}
		}

		[HarmonyPatch(typeof(scrController), "Fail2_Update")]
		private static class ShowEndScreenAfterFail {
			private static bool Prefix(scrController __instance) {
				var session = Session;
				if (session == null) return true;

				UpdateFailedLevel(session, __instance);
				return false;
			}
		}

		[HarmonyPatch(typeof(scrController), "Update")]
		private static class ShowEndScreenInFailState {
			private static void Prefix(scrController __instance) {
				var session = Session;
				if (session == null) return;

				if (__instance.currentState != States.Fail)
					return;

				UpdateFailedLevel(session, __instance);
			}
		}

		[HarmonyPatch(typeof(scrController), "Won_Update")]
		private static class AdvanceAfterLevelWin {
			private static bool Prefix() {
				var session = Session;
				if (session == null) return true;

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
					session.Transition.EnterEnd();
				else
					session.Transition.EnterNextLevel();
			}
		}

		[HarmonyPatch(typeof(scrController), nameof(scrController.OnLandOnPortal))]
		private static class MarkLevelWon {
			private static void Postfix(scrController __instance) {
				if (!__instance.gameworld) return;

				var session = Session;
				if (session == null) return;

				session.WonTime = null;
				session.PreventEscape = true;
			}
		}
	}
}
