using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using CourseMod.Components.Scenes;
using CourseMod.DataModel;
using CourseMod.Player;
using CourseMod.Utils;
using DG.Tweening;
using HarmonyLib;
using JetBrains.Annotations;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityModManagerNet;

namespace CourseMod {
	[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
	public static class Entry {
		public static UnityModManager.ModEntry ModEntry;

		private static readonly Harmony Harmony = new("COURSE-HARMONY");
		private static string _initialDisplayName;

#if DEBUG
		private static DebugSettings _debugSettings;
#endif

		public static bool Load(UnityModManager.ModEntry modEntry) {
			ModEntry = modEntry;

			if (GameCompatibility.MissingMembers is { Count: > 0 } missing) {
				modEntry.Logger.Error("This game version is too old for CourseMod; update the game. Missing: " +
									  string.Join(", ", missing));
				return false;
			}

			modEntry.OnToggle = OnToggle;
			modEntry.OnGUI = OnSettingsGUI;
#if DEBUG
			modEntry.OnSaveGUI = OnSaveSettings;
			_debugSettings = ModDataStorage.PlayerSettings.DebugSettings;
#endif

			AiDisclosure.Load(modEntry.Path, modEntry.Info.Repository);

			_initialDisplayName = modEntry.Info.DisplayName;

			var ns = Application.platform switch {
				RuntimePlatform.WindowsPlayer => "win",
				RuntimePlatform.OSXPlayer => "mac",
				RuntimePlatform.LinuxPlayer => "linux",
				_ => throw new ArgumentOutOfRangeException(nameof(Application.platform))
			};

			Assets.SetAssetBundle(AssetBundle.LoadFromFile(Path.Combine(modEntry.Path, ns) + "/course_assets.bundle"));
			AssetBundle.LoadFromFile(Path.Combine(modEntry.Path, ns) + "/course_scenes.bundle");

			foreach (var file in Directory.GetFiles(modEntry.Path, "*.dll")) {
				if (file.EndsWith("CourseMod.dll"))
					continue;

				Assembly.LoadFrom(file);
			}

			// Set main thread name for easier logging identification
			Thread.CurrentThread.Name ??= "Main Thread";

			I18N.Setup();
			return true;
		}

		private static bool OnToggle(UnityModManager.ModEntry _, bool value) {
			if (value) {
				ApplyPatches();
				ModEntry.Info.DisplayName += " <b>(Ctrl + Shift + , (Comma))</b>";
			} else {
				Harmony.UnpatchAll(Harmony.Id);
				ModEntry.Info.DisplayName = _initialDisplayName;
			}

			return true;
		}

		// Patches class by class, unlike PatchAll, so one patch that no longer applies (e.g. after a game update) is
		// logged and skipped instead of stopping every patch after it.
		private static void ApplyPatches() {
			var failed = 0;

			foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Entry).Assembly)) {
				try {
					Harmony.CreateClassProcessor(type).Patch();
				} catch (Exception e) {
					failed++;
					LogTools.Error($"Patch {type.FullName} failed to apply; the feature it covers won't work");
					LogTools.Exception(e);
				}
			}

			if (failed > 0)
				LogTools.Error($"{failed} patch class(es) failed to apply");
			else
				LogTools.Log("All patches applied");
		}

		private static void OnSettingsGUI(UnityModManager.ModEntry _) {
			AiDisclosure.DrawGUI();
#if DEBUG
			GUILayout.Space(12);
			DrawDebugGUI();
#endif
		}

#if DEBUG

		private static void DrawDebugGUI() {
			using (new GUILayout.HorizontalScope()) {
				GUILayout.Label("Course Path");

				if (GUILayout.Button("Find in dialog...")) {
					var coursePath = FileDialogTools.OpenCourseFileDialog(Persistence.GetLastUsedFolder());

					if (!string.IsNullOrEmpty(coursePath) && File.Exists(coursePath)) {
						if (coursePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) {
							string destinationDirectory = CourseCollection.ParseDestinationDirectory(
								Path.GetFileNameWithoutExtension(coursePath), Path.GetDirectoryName(coursePath));
							Directory.CreateDirectory(destinationDirectory);
							Encoding enc = Encoding.GetEncoding(949);
							ZipFile.ExtractToDirectory(coursePath, destinationDirectory, enc);
							string[] courseFiles = CourseCollection.GetCoursePaths(destinationDirectory);
							if (courseFiles.Length == 0)
								throw new FileNotFoundException("No course file found in the extracted zip archive.");
							_debugSettings.CoursePath = courseFiles[0];
						} else _debugSettings.CoursePath = coursePath;
					}
				}

				_debugSettings.CoursePath = GUILayout.TextField(_debugSettings.CoursePath, GUILayout.Width(400));

				if (GUILayout.Button("Play Course")) {
					var coursePath = _debugSettings.CoursePath;
					if (!string.IsNullOrEmpty(coursePath) && File.Exists(coursePath)) {
						LogTools.Log($"Attempting to read {coursePath}");

						CourseLauncher.Begin(new(CourseCollection.ReadSingleCourse(coursePath)), null);

						// TODO close UI altogether
					}
				}
			}

			GUILayout.Space(12);

			_debugSettings.DisableNoFail = GUILayout.Toggle(_debugSettings.DisableNoFail, "Always disable No Fail");
			_debugSettings.ForceEnableTransitionSidebarMenu =
				GUILayout.Toggle(_debugSettings.ForceEnableTransitionSidebarMenu, "Enable sidebar menu on play screen");

			GUILayout.Space(12);
			using (new GUILayout.HorizontalScope()) {
				GUILayout.Label("<b>Fast Travel</b>");
				GUILayout.FlexibleSpace();

				if (GUILayout.Button("EMERGENCY ESCAPE TO scnLevelSelect")) {
					DOTween.KillAll();
					SceneManager.LoadScene(GCNS.sceneLevelSelect);
				}

				if (GUILayout.Button(CourseSelectScene.SCENE_NAME)) {
					DOTween.KillAll();
					SceneManager.LoadScene(CourseSelectScene.SCENE_NAME);
				}

				if (GUILayout.Button(CourseEditorScene.SCENE_NAME)) {
					DOTween.KillAll();
					SceneManager.LoadScene(CourseEditorScene.SCENE_NAME);
				}
			}
		}

		private static void OnSaveSettings(UnityModManager.ModEntry _) {
			ModDataStorage.PlayerSettings.Save();
		}

#endif
	}
}
