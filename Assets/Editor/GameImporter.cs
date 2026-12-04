using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using JetBrains.Annotations;
using UnityEditor;
using UnityEngine;

namespace CourseMod.Editor {
	public class GameImporter {
		private readonly string _packagePath = Path.Combine(Directory.GetCurrentDirectory(), "Packages", "adofai");

		public string GamePath;
		public string GameExecutable;
		public string ModdingRoot;
		public string DataPath;

		private const string GameImportScheduledKey = "ADOFAI_ModdingToolkit:ImportScheduled";

		private static readonly string[] BlacklistedAssemblyNames = {
			"BepInEx.Harmony.dll", "RuntimeUnityEditor.Core.dll", "RuntimeUnityEditor.Bepin5.dll",
			// UMM and Harmony are committed in Assets/Plugins; skip the game's copies,
			// incl. BepInEx.UMMLoader's UMM (references BepInEx) and BepInEx's HarmonyX and its interop shims
			"UnityModManager.dll", "dnlib.dll", "0Harmony.dll", "0Harmony20.dll", "HarmonyXInterop.dll",
			// provided by com.unity.nuget.newtonsoft-json (same 13.0.0.0 assembly version); the game's copy is
			// explicitly referenced only, which hides the package's auto-referenced one from packages like com.unity.pipeline
			"Newtonsoft.Json.dll"
		};

		static GameImporter() {
			EditorApplication.delayCall += () => {
				var gameSettings = ProjectToolsConfig.Config;
				if (EditorPrefs.GetBool(GameImportScheduledKey)) {
					gameSettings.Importer.SetGamePath(gameSettings.adofaiPath);
					gameSettings.Importer.Import();
				}
			};
		}

		public static bool ValidateGamePath(string gamePath, bool interactive = true) {
			var filename = Path.GetFileName(gamePath);
#if UNITY_EDITOR_OSX
            if (filename == "ADanceOfFireAndIce.app" && Directory.Exists(gamePath))
            {
                return true;
            }
#elif UNITY_EDITOR_LINUX
			if (filename == "ADanceOfFireAndIce" && File.Exists(gamePath)) {
				return true;
			}
#else
            if (filename == "A Dance of Fire and Ice.exe" && File.Exists(gamePath))
            {
                return true;
            }
#endif
			if (interactive)
				EditorUtility.DisplayDialog("Invalid file", "Please select valid adofai executable file", "OK");

			return false;
		}

		[UsedImplicitly]
		public void SetGamePath(string gamePath, bool interactive = true) {
			if (!ValidateGamePath(gamePath, interactive)) {
				throw new ArgumentException("Invalid game path");
			}

#if UNITY_EDITOR_OSX
            GamePath = gamePath;
            GameExecutable = gamePath;
            ModdingRoot = Path.GetDirectoryName(gamePath);
            DataPath = Path.Combine(gamePath, "Contents", "Resources", "Data");
#elif UNITY_EDITOR_LINUX
			GamePath = Path.GetDirectoryName(gamePath)!;
			GameExecutable = gamePath;
			ModdingRoot = GamePath;
			DataPath = Path.Combine(GamePath, "ADanceOfFireAndIce_Data");
#else
            GamePath = Path.GetDirectoryName(gamePath)!;
            GameExecutable = gamePath;
            ModdingRoot = GamePath;
            DataPath = Path.Combine(GamePath, "A Dance of Fire and Ice_Data");
#endif
		}

		/// <param name="interactive">
		/// when false, never shows a dialog or restarts the editor; an existing package is overwritten in place,
		/// same as answering "Cancel" to the restart prompt
		/// </param>
		public void Import(bool interactive = true) {
			var scheduled = EditorPrefs.GetBool(GameImportScheduledKey);
			EditorPrefs.SetBool(GameImportScheduledKey, false);
			if (Directory.Exists(_packagePath) && !scheduled && !interactive) {
				Debug.LogWarning("Package already exists, overwriting in place. Restart the editor if assemblies fail to reload.");
			} else if (Directory.Exists(_packagePath) && !scheduled) {
				if (EditorUtility.DisplayDialog("Package already exists",
					    "The package is already created. You should restart the editor after deleting the package to properly load it. Do you want to restart unity editor?",
					    "OK",
					    "Cancel")) {
					Directory.Delete(_packagePath, true);
					EditorPrefs.SetBool(GameImportScheduledKey, true);
					AssetDatabase.SaveAssets();

					// restart editor
					EditorApplication.OpenProject(Directory.GetCurrentDirectory());
					return;
				}
			}

			CreatePackage();
			CopyAssemblies();
			UnityEditor.PackageManager.Client.Resolve();
			AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

			Debug.Log("Import complete");
		}

		private void CreatePackage() {
			Directory.CreateDirectory(_packagePath);
			File.WriteAllText(Path.Combine(_packagePath, "package.json"),
				EditorJsonUtility.ToJson(
					new PackageManifest { name = "adofai", version = "0.0.1", displayName = "A Dance of Fire and Ice" },
					true));
		}

		private static readonly string[] PluginDirectoryNames = { "AnyCPU", "x86_64" };
		private static readonly string[] UfbLibraryFilenames = { "libufb.so", "ufb.dll" };
		private void CopyAssemblies() {
			// skip what the editor itself already loaded; assemblies loaded from our own package are refreshed
			var packageDir = Path.GetFullPath(_packagePath) + Path.DirectorySeparatorChar;
			var assemblyPaths = new List<string>();
			foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) {
				try {
					var location = asm.Location;
					if (string.IsNullOrEmpty(location) || Path.GetFullPath(location).StartsWith(packageDir))
						continue;

					assemblyPaths.Add(location);
				} catch (Exception) {
					// ignored
				}
			}

			var assemblyNames = (from path in assemblyPaths select Path.GetFileName(path)).ToList();
			var managedDir = Path.Combine(DataPath, "Managed");
			if (Directory.Exists(managedDir)) {
				foreach (var file in Directory.GetFiles(managedDir, "*.dll", SearchOption.AllDirectories))
					CopyFile(file, assemblyNames);
			}

			var pluginsDir = Path.Combine(DataPath, "Plugins");
			foreach (var pluginsNestedDir in PluginDirectoryNames) {
				var dir = Path.Combine(pluginsDir, pluginsNestedDir);
				if (!Directory.Exists(dir)) continue;

				var files = Directory.GetFiles(dir, "*.dll");
				foreach (var file in files) {
					if (UfbLibraryFilenames.Contains(Path.GetFileName(file)))
						CopyFile(file, assemblyNames);
				}
			}
		}

		private void CopyFile(string file, List<string> assemblyNames)
		{
			var name = Path.GetFileName(file);
			if (assemblyNames.Contains(name)) return;
			if (BlacklistedAssemblyNames.Contains(name)) return;

			var dest = Path.Combine(_packagePath, name);
			try {
				File.Copy(file, dest, true);
			} catch (IOException e) {
				// a loaded assembly can be locked (e.g. on Windows); keep the old copy, still refresh its import settings
				Debug.LogWarning($"Could not overwrite {name}, keeping the existing copy: {e.Message}");
			}

			File.WriteAllText(dest + ".meta", GetMetaFileContent(file));
		}

		private static string GetMetaFileContent(string filename) {
			var meta = new StringBuilder($@"fileFormatVersion: 2
guid: {GUID.Generate()}
PluginImporter:
  serializedVersion: 2
  isExplicitlyReferenced: 1
  validateReferences: 1
");

			// UniTask's runtime hooks misbehave inside the editor (e.g. "Script error: OnParticleUpdateJobScheduled");
			// keep it for player builds only. YAML must be indented with spaces, or Unity ignores the block.
			if (filename.Contains("UniTask")) {
				meta.Append(@"  platformData:
  - first:
      : Any
    second:
      enabled: 0
      settings:
        Exclude Editor: 1
  - first:
      Any: 
    second:
      enabled: 1
      settings:
        Exclude Editor: 1
  - first:
      Editor: Editor
    second:
      enabled: 0
");
			}

			return meta.ToString();
		}
	}
}