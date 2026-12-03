using System;
using System.Runtime.CompilerServices;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CourseMod.Components.Scenes;
using CourseMod.DataModel;
using CourseMod.Player;
using CourseMod.Utils;
using DG.Tweening;
using HarmonyLib;
using JetBrains.Annotations;
using MonsterLove.StateMachine;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CourseMod.Patches {
	[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
	public static class GameplayPatches {
		private static CourseTransitionScene Instance => CourseTransitionScene.Instance ? CourseTransitionScene.Instance : null;

		[HarmonyPatch(typeof(scnLevelSelect), "Update")]
		private static class EnterCourseScene {
			private static void Postfix() {
				if (RDInput.holdingControl && RDInput.holdingShift && Input.GetKeyDown(KeyCode.Comma))
					SceneManager.LoadScene(CourseSelectScene.SCENE_NAME);
			}
		}

		[CanBeNull] private static CourseSession Session => CourseSession.Current;

		/// <summary>The running course's player, or null. Use <see cref="CourseModApi.CurrentSession"/> instead.</summary>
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

		[HarmonyPatch(typeof(scnGame), "Awake")]
		public static class SetupGameSceneParameters {
			public static void LoadLevel(LevelPlayer player, [CanBeNull] Action callback) {
				var absPath = player.Level.AbsoluteFilePath;
				
				LogTools.Log($"Loading level at '{absPath}'");
				var session = Session;
				if (session != null) {
					session.OnLevelLoaded = callback;
					session.DisplayedEndScreen = false;
				}

				ControllerFail2StateChangeActionOverrider.ExplodeTween?.Kill();
				scrUIController.instance.HideEndscreenLanterns();

				var game = scnGame.instance;
				game.ResetScene(true);

				scrController.instance.paused = false;
				GCS.customLevelPaths = new[] { absPath };

				game.StartCoroutine(LoadAndPlayAfterTwoFramesDelay());
			}

			private static IEnumerator LoadAndPlayAfterTwoFramesDelay() {
				yield return null;
				yield return null;
				scnGame.instance.LoadAndPlayLevel(GCS.customLevelPaths[0]); // the rest are done with patches
				ADOBase.playerManager.SetAllPlayerResponsive(responsive: true);

				if (Session != null) Session.PreventEscape = false;
			}

			private static void Postfix() {
				var session = Session;
				if (session == null)
					return;

				session.Paused = false;
				session.DisplayedEndScreen = false;

				var settings = ModDataStorage.PlayerSettings;
				GCS.useNoFail = settings.UseNoFail;

#if DEBUG
				GCS.useNoFail &= !ModDataStorage.PlayerSettings.DebugSettings.DisableNoFail;
#endif

				GCS.difficulty = Difficulty.Strict;
				GCS.speedTrialMode = false;
				GCS.nextSpeedRun = 1f;
				GCS.checkpointNum = 0;
				
				LogTools.Log("GCS parameters ready");

				var uiController = scrUIController.instance;
				if (!uiController) return;

				uiController.noFailImage.enabled = false;
			}
		}

		[HarmonyPatch(typeof(scnGame), "Awake")]
		private static class PreventDefaultLevel {
			private static readonly FieldInfo Wtf = AccessTools.Field(typeof(GCS), nameof(GCS.internalLevelName));

			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
				var result = new List<CodeInstruction>();

				foreach (var instruction in instructions) {
					if (instruction.StoresField(Wtf)) {
						result.RemoveAt(result.Count - 1);
						continue;
					}

					result.Add(instruction);
				}

				return result;
			}
		}

		[HarmonyPatch(typeof(scnGame), "Update")]
		private static class OverrideLoadAndPlayLevel {
			private static readonly MethodInfo SkipTarget = AccessTools.Method(typeof(scnGame), "LoadAndPlayLevel");

			private static bool DoThisInstead(scnGame instance, string name) {
				// courses load their levels themselves (SetupGameSceneParameters.LoadLevel)
				if (Session != null)
					return false;

				return instance.LoadAndPlayLevel(name);
			}

			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
				foreach (var instruction in instructions) {
					if (instruction.Calls(SkipTarget)) {
						yield return new CodeInstruction(OpCodes.Call,
							AccessTools.Method(typeof(OverrideLoadAndPlayLevel), nameof(DoThisInstead)));
						continue;
					}

					yield return instruction;
				}
			}
		}

		[HarmonyPatch(typeof(PauseMenu), "GenerateButtons")]
		private static class FixPauseMenuSetup {
			private static readonly MethodInfo ChangeTarget = AccessTools.Method(typeof(ADOBase), "get_isScnGame");
			private static bool IsScnGameAndNotCourse() => Session == null && ADOBase.isScnGame;

			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
				foreach (var instruction in instructions) {
					if (instruction.Calls(ChangeTarget)) {
						yield return new CodeInstruction(OpCodes.Call,
							AccessTools.Method(typeof(FixPauseMenuSetup), nameof(IsScnGameAndNotCourse)));
						continue;
					}

					yield return instruction;
				}
			}
		}

		// TODO this is probably redundant
		[HarmonyPatch(typeof(scrController), "QuitToMainMenu")]
		private static class QuitToMainMenu {
			private static bool Prefix() {
				if (Session == null)
					return true;

				ADOBase.loader.LoadSceneWithTransition(WipeDirection.StartsFromRight, CourseSelectScene.SCENE_NAME);

				CourseSession.End();

				return false;
			}
		}

		[HarmonyPatch(typeof(scrUIController), "Awake")]
		private static class OverrideDifficulty {
			private static void Postfix() {
				if (Session == null) return;

				GCS.difficulty = Difficulty.Strict;
			}
		}

		// TODO this patch is advised to be reworked after r135
		[HarmonyPatch(typeof(PlanetarySystem), "Die")]
		private static class ControllerFail2StateChangeActionOverrider {
			public static Tween ExplodeTween;

			private static readonly MethodInfo SkipTarget = AccessTools.Method(typeof(DOVirtual), "DelayedCall");

			private static Tween DoThisInstead(float delay, TweenCallback callback, bool ignoreTimeScale = true) {
				if (Session != null)
					return null;

				return ExplodeTween = DOVirtual.DelayedCall(delay, callback, ignoreTimeScale);
			}

			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
				foreach (var instruction in instructions) {
					if (instruction.Calls(SkipTarget)) {
						yield return new CodeInstruction(OpCodes.Call,
							AccessTools.Method(typeof(ControllerFail2StateChangeActionOverrider),
								nameof(DoThisInstead)));
						continue;
					}

					yield return instruction;
				}
			}
		}

		[HarmonyPatch(typeof(scrPressToStart), "ShowText")]
		private static class SuppressPressAnyKeyText {
			private static bool Prefix() {
				var session = Session;
				if (session == null)
					return true;

				session.FramesSinceLevelStart = 0;

				RevivePlanets();

				PauseControl.SetPaused(scrController.instance,
					false); // maybe there's a case where controller is disabled?
				LogTools.Log("Level start pending");
				return false;
			}

			private static void RevivePlanets() {
				var controller = scrController.instance;
				var system = controller.planetarySystem;

				for (var i = 0; i < system.maxPlanetColors && i < system.allPlanets.Count; i++) {
					LogTools.Log($"check planet {i}");

					var planet = system.allPlanets[i];
					if (planet.dead) {
						LogTools.Log($"planet {i} rewind");
						planet.Rewind();
					}
				}
			}
		}

		[HarmonyPatch(typeof(scrController), "Update")]
		private static class StartLevelAfterTwoFrames {
			private static void Postfix(scrController __instance) {
				var session = Session;
				if (session?.FramesSinceLevelStart is null)
					return;

				if (session.OnLevelLoaded is { } onLevelLoaded) {
					session.OnLevelLoaded = null;
					onLevelLoaded();

					LogTools.Log("Consumed callback");
				}

				session.FramesSinceLevelStart++;

				if (session.FramesSinceLevelStart <= 2)
					return;

				if (session.Paused || session.PauseRequested)
					return;

				LogTools.Log("Begin the level immediately!");

				PauseControl.SetPaused(__instance, false);
				__instance.levelWasSkipped = true;
				session.WonTime = null;
			}
		}

		[HarmonyPatch(typeof(scrPlayerManager), "AnyValidInputWasTriggered")]
		private static class PreventLevelStartUntilCompletingCountdownTransition {
			private static bool Prefix(ref bool __result) =>
				__result = Session is not { PauseRequested: true };
		}

		[HarmonyPatch(typeof(CourseTransitionScene), "Update")]
		private static class HoldEscapeToEscape {
			private static float _escapeHeldTime;

			private static void Postfix() {
				if (Input.GetKey(KeyCode.Escape))
					_escapeHeldTime += Time.unscaledDeltaTime;

				else _escapeHeldTime = 0;


				if (_escapeHeldTime >= 3) {
					CourseSession.End();
					SceneManager.LoadScene(GCNS.sceneLevelSelect);
					_escapeHeldTime = 0;
				}
			}
		}

		[HarmonyPatch(typeof(scrPressToStart), "HideText")]
		private static class RollbackControllerChanges {
			private static void Postfix() {
				var session = Session;
				if (session?.FramesSinceLevelStart == null)
					return;

				var controller = scrController.instance;
				if (!controller)
					return;

				session.FramesSinceLevelStart = null;
				controller.levelWasSkipped = false;

				LogTools.Log("level begin flag reset");
			}
		}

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
			
			private static void Postfix(StateBehaviour __instance, Enum newState) 
			{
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

		[HarmonyPatch(typeof(scnGame), "Update")]
		private static class EscapeCourse {
			private static void Postfix() {
				var session = Session;
				if (session == null || session.PreventEscape)
					return;

				if (Input.GetKeyDown(KeyCode.Escape)) {
					PauseControl.SetPaused(scrController.instance, true);
					CourseFailUpdate.ShowEndScreen(session, true);
				}
			}
		}

		[HarmonyPatch(typeof(scrController), "TogglePauseGame")]
		private static class PauseControl {
			private static bool Prefix() => Session == null;

			public static void SetPaused(scrController controller, bool pauseState) {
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
		}

		// TODO this is probably redundant
		[HarmonyPatch(typeof(scrController), "ResetCustomLevel")]
		private static class CheckRestart {
			private static bool Prefix(ref IEnumerator __result) {
				var session = Session;
				if (session == null)
					return true;

				if (session.Player.Index.Value != 0) {
					Instance?.ProceedToLevel();

					__result = new EmptyEnumerator();
					return false;
				}

				return true;
			}

			private class EmptyEnumerator : IEnumerator {
				public bool MoveNext() => false;

				public void Reset() {
				}

				public object Current => null;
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

		[HarmonyPatch(typeof(Persistence), "set_language")]
		private static class SetupI18NOnSetLanguage {
			private static void Postfix() => I18N.SetupLanguage();
		}
	}
}