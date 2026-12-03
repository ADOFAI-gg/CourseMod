using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace CourseMod.Editor {
	public class ProjectToolsConfig : ScriptableObject {
		private static ProjectToolsConfig _config;

		public static ProjectToolsConfig Config {
			get {
				if (_config)
					return _config;
				_config = AssetDatabase.LoadAssetAtPath<ProjectToolsConfig>("Assets/Editor/Config.asset");
				if (_config) return _config;

				_config = CreateInstance<ProjectToolsConfig>();
				AssetDatabase.CreateAsset(_config, "Assets/Editor/Config.asset");

				return _config;
			}
		}

		public string adofaiPath;
		public bool openModInfoFoldout;
		public bool skipAssetBundleBuild;
		public bool createZip;
		public bool developmentBuild = true;
		public bool generateDebugSymbols;
		public bool buildEveryPlatform;
		public BuildTarget[] serializedBuildPlatforms;
		public bool copyToDirectory;
		public bool runApplication;
		public bool runApplicationThroughSteam;
		public int deleteBuildsExceptLastN;
		public bool automaticallyDeleteBuilds;

		private HashSet<BuildTarget> _buildTargets;
		public HashSet<BuildTarget> BuildPlatforms {
			get {
				if (_buildTargets == null)
					return _buildTargets ??= serializedBuildPlatforms?.ToHashSet() ?? new();

				return _buildTargets;
			}
			set {
				_buildTargets = value;
				serializedBuildPlatforms = value.ToArray();
			}
		}

		public readonly GameImporter Importer = new();
		public readonly ModBuilder ModBuilder = new();

		public void BuildMod(string copyDestination) {
			ModBuilder.SkipAssetBundleBuild = skipAssetBundleBuild;
			ModBuilder.DevelopmentBuild = developmentBuild;
			ModBuilder.GenerateDebugSymbols = generateDebugSymbols;

			ModBuilder.Build(copyDestination, buildEveryPlatform, BuildPlatforms)
				.ContinueWith(task => {
					if (createZip) {
						using var stream =
							new FileStream(Path.Combine(Path.GetDirectoryName(task.Result)!, ModInfo.Info.Id + ".zip"),
								FileMode.Create);
						using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

						foreach (var file in Directory.GetFiles(task.Result, "*", SearchOption.AllDirectories)) {
							var entryName = Path.Combine(ModInfo.Info.Id, Path.GetRelativePath(task.Result, file))
								.Replace('\\', '/');
							
							archive.CreateEntryFromFile(file, entryName);
						}
					}

					if (automaticallyDeleteBuilds)
						DeleteBuilds(1);

					if (runApplication) {
						RunGameProcess();
					}
				});
		}

		public void DeleteBuilds(int? saveLeast = null) {
			var buildDir = ProjectToolsWindow.BuildDirectory;

			if (Directory.Exists(buildDir)) {
				var except = deleteBuildsExceptLastN;

				if (except == 0) {
					Directory.Delete(buildDir, true);
					Directory.CreateDirectory(buildDir);

					var zipPath = Path.Combine(buildDir, ModInfo.Info.Id + ".zip");

					if (File.Exists(zipPath))
						File.Delete(zipPath);
				} else {
					var buildDirectories = new DirectoryInfo(buildDir).GetDirectories()
						.OrderByDescending(d => d.CreationTimeUtc)
						.ToList();

					for (var i = Math.Max(saveLeast ?? 0, Math.Max(0, except)); i < buildDirectories.Count; i++) {
						buildDirectories[i].Delete(true);
					}
				}
			}
		}

		public void RunGameProcess() {
			if (runApplicationThroughSteam) {
				Process.Start("steam://rungameid/977950");
				return;
			}

#if UNITY_EDITOR_LINUX
			// mods are loaded through BepInEx (doorstop), which only hooks in when launched by this script
			var gameDirectory = Path.GetDirectoryName(adofaiPath)!;
			var bepInExScript = Path.Combine(gameDirectory, "run_bepinex.sh");
			if (File.Exists(bepInExScript)) {
				// on NixOS the dynamically-linked game needs an FHS env; prefer steam-run when available
				var steamRun = FindOnPath("steam-run");
				var startInfo = steamRun != null
					? new ProcessStartInfo(steamRun, $"/bin/sh \"{bepInExScript}\" \"{adofaiPath}\"")
					: new ProcessStartInfo("/bin/sh", $"\"{bepInExScript}\" \"{adofaiPath}\"");
				startInfo.WorkingDirectory = gameDirectory;
				startInfo.UseShellExecute = false;
				Process.Start(startInfo);
				return;
			}
#endif

			Process.Start(adofaiPath);
		}

		private static string FindOnPath(string exe) {
			var path = Environment.GetEnvironmentVariable("PATH");
			if (string.IsNullOrEmpty(path)) return null;
			foreach (var dir in path.Split(Path.PathSeparator)) {
				if (string.IsNullOrEmpty(dir)) continue;
				var full = Path.Combine(dir, exe);
				if (File.Exists(full)) return full;
			}

			return null;
		}
	}
}