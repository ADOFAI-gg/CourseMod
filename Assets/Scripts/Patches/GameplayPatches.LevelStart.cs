using System;
using System.Collections;
using System.Collections.Generic;
using CourseMod.Player;
using CourseMod.Utils;
using DG.Tweening;
using HarmonyLib;
using JetBrains.Annotations;

// ReSharper disable InconsistentNaming

namespace CourseMod.Patches {
	// Loading and starting course levels: the course loads each level itself, skips the "press any key" prompt
	// and holds the level back while the transition scene counts down.
	public static partial class GameplayPatches {
		[HarmonyPatch(typeof(scnGame), "Awake")]
		public static class SetupGameSceneParameters {
			private static void Postfix() {
				var session = Session;
				if (session == null) return;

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

			public static void LoadLevel(LevelPlayer player, [CanBeNull] Action callback) {
				var absPath = player.Level.AbsoluteFilePath;

				LogTools.Log($"Loading level at '{absPath}'");
				var session = Session;
				if (session != null) {
					session.OnLevelLoaded = callback;
					session.DisplayedEndScreen = false;
				}

				_vanillaFailTween?.Kill();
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
		}

		[HarmonyPatch(typeof(scnGame), "Awake")]
		private static class PreventDefaultLevel {
			// With no level to load, Awake's failsafe picks one from the save: it looks up Persistence.savedCurrentLevel
			// in WorldData.dict, which throws for a save whose world isn't there (e.g. "0"). Awake then stops before it
			// sets levelData, and loading the course's level throws on it. Giving the game a level skips the failsafe;
			// LoadLevel sets the level to play, and SkipVanillaLevelLoad stops the game from loading this one.
			private static void Prefix() {
				var session = Session;
				if (session == null) return;

				var levels = session.Player.Course.Levels;
				if (levels.Count == 0) return;

				GCS.customLevelPaths = new[] { levels[0].AbsoluteFilePath };
				GCS.customLevelIndex = 0;
			}

			// scnGame.Awake sets GCS.internalLevelName to a default level, which the game then loads instead of ours
			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
				TranspilerTools.RemoveStaticStores(instructions,
					AccessTools.Field(typeof(GCS), nameof(GCS.internalLevelName)));
		}

		[HarmonyPatch(typeof(scnGame), "Update")]
		private static class SkipVanillaLevelLoad {
			private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
				TranspilerTools.ReplaceCalls(instructions,
					AccessTools.Method(typeof(scnGame), nameof(scnGame.LoadAndPlayLevel)),
					AccessTools.Method(typeof(SkipVanillaLevelLoad), nameof(LoadAndPlayLevelOutsideCourse)));

			private static bool LoadAndPlayLevelOutsideCourse(scnGame instance, string name) {
				// courses load their levels themselves (SetupGameSceneParameters.LoadLevel)
				if (Session != null) return false;

				return instance.LoadAndPlayLevel(name);
			}
		}

		[HarmonyPatch(typeof(scrUIController), nameof(scrUIController.Awake))]
		private static class ForceStrictDifficulty {
			private static void Postfix() {
				if (Session == null) return;

				GCS.difficulty = Difficulty.Strict;
			}
		}

		[HarmonyPatch(typeof(scrPressToStart), nameof(scrPressToStart.ShowText))]
		private static class SuppressPressAnyKeyText {
			private static bool Prefix() {
				var session = Session;
				if (session == null) return true;

				session.FramesSinceLevelStart = 0;

				RevivePlanets();

				SetPaused(scrController.instance, false); // maybe there's a case where controller is disabled?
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
				if (session?.FramesSinceLevelStart is null) return;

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

				SetPaused(__instance, false);
				__instance.levelWasSkipped = true;
				session.WonTime = null;
			}
		}

		[HarmonyPatch(typeof(scrPlayerManager), nameof(scrPlayerManager.AnyValidInputWasTriggered))]
		private static class HoldLevelStartDuringCountdown {
			private static bool Prefix(ref bool __result) =>
				__result = Session is not { PauseRequested: true };
		}

		[HarmonyPatch(typeof(scrPressToStart), nameof(scrPressToStart.HideText))]
		private static class RollbackControllerChanges {
			private static void Postfix() {
				var session = Session;
				if (session?.FramesSinceLevelStart == null) return;

				var controller = scrController.instance;
				if (!controller) return;

				session.FramesSinceLevelStart = null;
				controller.levelWasSkipped = false;

				LogTools.Log("level begin flag reset");
			}
		}
	}
}
