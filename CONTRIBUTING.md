# Contributing to Course Mod

Course Mod is a mod for *A Dance of Fire and Ice* (ADOFAI). UnityModManager (UMM) loads it, it patches the
game with Harmony, and it adds course play: several levels in a row, with constraints and a course editor.
The editor tooling in `Assets/Editor` is shared with sibling mods, so a fix there may be worth porting.

## Setup

1. Open the project in the Unity version listed in the [README](README.md#overview).
2. Import the game with *Modding > Project Tools*. It copies the game's assemblies into `Packages/adofai`.
3. Turn on the git hooks once per clone: `git config core.hooksPath .githooks`. The pre-commit hook checks
   the formatting of staged C# files, and `.githooks` also carries the Git LFS hooks.

## Code style

[`.editorconfig`](.editorconfig) is the style, and [`tools/format.sh`](tools/format.sh) applies it with
`dotnet format` (needs the .NET SDK). Run `tools/format.sh` before committing C# changes, and
`tools/format.sh --all-defines` after editing code inside `#if DEBUG`, `#if UNITY_EDITOR` or a platform
branch, which the default run skips. Don't reformat third-party code under `Assets/Plugins/` or
`Assets/Scripts/Plugins/`. Rider's alignment and LINQ settings in `.editorconfig` match `dotnet format`;
keep them in step so the two formatters agree.

## Commit messages

Use `<type>(<scope>): <subject>`, e.g. `fix(import): importing a course twice duplicated it`. When one commit
bundles several changes, the subject is the main one, then a blank line, then one `<type>: <subject>` line
per other change. Keep the lines short and plain.

## Public API & versioning

Other mods compile against `CourseMod.dll` and bind at runtime to **whatever CourseMod the player has
installed**; they don't ship the DLL themselves. So:

- Changing, renaming or removing a `public` member gives players of dependent mods a
  `MissingMethodException` or `TypeLoadException`. Such changes need a version bump in
  `Assets/Editor/Info.asset`, and the dependent mod must then require that version.
- [`CourseModApi`](Assets/Scripts/CourseModApi.cs) is the supported surface and follows semantic versioning:
  its members change only in a major version. Raise its events wherever the matching state changes.
- Dependent mods may reflect on non-public members by name. They Harmony-patch
  `GameplayPatches.ResetEverything` (replaced by `CourseModApi.SessionEnded`), so keep its name and its
  `NoInlining` attribute until a major version. They may also read public serialized fields such as
  `CourseTransitionScene.Instance.endMenuTitle` (replaced by `CourseModApi.EndScreenTitle`).
- A version a caller can see must be a runtime property, never a `const`: constants are compiled into the caller.
- UMM can't check ADOFAI's version, so `Utils/GameCompatibility.cs` is the minimum game version: when CourseMod
  starts reading a member a game update added, list it there, and `Entry.Load` refuses older games.
  Prefer the game's own values (e.g. `scrMarginTracker.percentXAcc`) over re-deriving them.
- Dependent mods may present a course with their own transition scene (`CourseStartOptions.TransitionSceneName`),
  so the course flow belongs in `CourseTransition` (owned by the session), never in a scene. Patches call the
  flow, not a scene. `CourseTransitionSceneBase` is subclassed from other assemblies: its Unity messages stay
  `protected virtual`, and changing a hook's name or signature breaks those subclasses like any public member.

### The DataModel is a data contract

`Course`, `CourseLevel` and `CourseSettings` serialize to `.course` JSON with camelCase keys, and
`ChecksumTools.ComputeCourseChecksum` hashes that JSON. Adding, renaming or removing a field silently changes
every course's checksum. `Course.Id` is computed from the level files' gameplay checksums and names the
personal-best files in `Records/`, which other mods may derive keys from. Don't change these types without
an explicit decision and a version bump. `Assets/Tests/Editor/CourseContractTests` pins both values; if one
fails, update the expected value only together with a migration (see `Course.TryMigrateLegacyRecord`).

## Harmony patches

- Harmony and UMM are **bundled** in `Assets/Plugins/` instead of imported from the game, since a Linux
  install may load UMM through BepInEx (e.g. `BepInEx.UMMLoader`, whose UMM build references HarmonyX).
  Unpatch with `UnpatchAll(harmonyId)`; `UnpatchSelf()` only exists in HarmonyX.
- Patches are nested classes of `GameplayPatches`, split by concern over
  `Assets/Scripts/Patches/GameplayPatches.*.cs`. Every course-only patch bails out when no course is running.
  State that patches share belongs on `CourseSession`, not in static fields: each course starts with a fresh
  session, and `CourseSession.End()` is the one place a course ends. The exception is state that follows the
  game outside courses too (`_controllerFutureState`, `_vanillaFailTween`).
- Patch class layout:
  - A `private static class`, named after what the patch does (`BlockPauseToggle`), not after its target:
    several patches can target the same method for different reasons.
  - Target public game members with `nameof` (`nameof(scrController.TogglePauseGame)`, or
    `nameof(Persistence.language), MethodType.Setter` for accessors), so a game update that removes one
    breaks the build instead of silently not patching. Private members stay strings.
  - The no-course guard is the first line: `if (Session == null) return true;`, or `var session = Session;`
    then `if (session == null) return;` when the body uses it. A guard-only `Prefix` may be `=> Session == null`.
  - Harmony methods first (`Prefix`, `Postfix`, `Transpiler`, `Finalizer`), then helpers only that patch uses.
    Helpers or state that several patches use go on `GameplayPatches` itself, as private members.
  - `SetupGameSceneParameters` is public (with `LoadLevel`) since 0.1.0, so it keeps its name and signature
    until a major version.
- A transpiler that doesn't find its target IL changes nothing and reports no error. After changing a
  transpiler, or after a game update, check in a DEBUG build that the patch still applies.
- Rider learns from `Assets/Plugins/Harmony/0Harmony.ExternalAnnotations.xml` that `[HarmonyPatch]` classes
  are used. Harmony's injected parameter names (`__instance`, `__result`) need
  `// ReSharper disable InconsistentNaming` at the top of the file.

## Unity serialization

MonoBehaviours are referenced from scenes by script GUID. A class name must match its file name, so rename
both together and keep the `.meta`. Renaming a serialized field loses its scene data unless you add
`[FormerlySerializedAs("oldName")]`; Rider's rename doesn't add it.

## Building and testing

Editor Play mode is **not** a valid test: the game's native code and in-game state aren't available in the
Editor. A change is verified once the mod is built, deployed into the game's `Mods/` folder and loaded by
the real game.

The Editor compile and the mod build compile different code. The Editor compile has `UNITY_EDITOR` (and
`DEBUG`), so it doesn't cover `#if !UNITY_EDITOR` or non-`DEBUG` branches. The mod build's asset-bundle
pass compiles player scripts without `DEBUG`, i.e. the release branches. After renaming something, search
for the old name as plain text and check every `#if` region in the touched files.

All build features live in *Modding > Project Tools* (`ProjectToolsWindow`), backed by
`ProjectToolsConfig.Config` (`Assets/Editor/Config.asset`, gitignored and local to your machine).

### Driving the Editor from the command line

The same steps can run from a shell through the Unity CLI (`unity`) driving the open Editor,
which is handy for scripts and AI agents. It needs `com.unity.pipeline` in `Packages/manifest.json` (it is)
and the Editor open on this project, not in Safe Mode:

```bash
P=(--project-path "$PWD" --no-banner)
unity status --until-ready --timeout 180 "${P[@]}"
```

After package changes, the Editor may only resolve and compile once its window has focus. Never run anything
through `script eval` that opens a modal dialog, because it blocks the Editor's main thread. To re-import the
game without prompts, call `SetGamePath(path, interactive: false)` and then `Import(interactive: false)`.
`script eval` prints results as TSV (`Command<TAB>Success<TAB>Result<TAB>Parameters`), so
`| tail -1 | cut -f3` extracts the result.

**1. Compile check.** `unity recompile "${P[@]}" --format json`, then read `data.status`
(`completed`/`up_to_date`), `data.summary.errors` and `data.errors[]`. For the console:
`unity command console get "${P[@]}" --format json` (entries have `level` and `message`).

**EditMode tests** (`Assets/Tests/Editor`), with the Editor open:
`unity command test run --filter CourseMod.Tests --filter-type Assembly "${P[@]}"`.

**2. Build.** Start a build without deploying, then poll until it finishes (about 2 minutes):

```bash
unity command console clear "${P[@]}" >/dev/null
unity command script eval 'CourseMod.Editor.ProjectToolsConfig.Config.BuildMod(null); return "started";' "${P[@]}"
start=$(date +%s); sleep 3
while :; do
	b=$(unity command script eval 'return CourseMod.Editor.ProjectToolsConfig.Config.ModBuilder.IsBuilding;' "${P[@]}" | tail -1 | cut -f3)
	[ "$b" = "false" ] && break
	[ $(( $(date +%s) - start )) -gt 360 ] && { echo TIMEOUT; break; }
	sleep 3
done
unity command console get "${P[@]}" --format json   # look for level=error entries
```

During the asset-bundle pass, Unity shows a progress modal, so the polling calls fail with
`A modal dialog is open` for about 90 seconds; the loop keeps going. Output goes to the newest
`Builds/<unix-ms>/`. Errors from the two compile passes look like `error CS…` followed by an exception from
`ModBuilder.Build` (assemblies), or `Error building Player because scripts had compiler errors` (bundles).

**Quick release check** (about 10 seconds; compiles every non-`DEBUG` and `!UNITY_EDITOR` branch without
building bundles or touching `Config.asset`), polled the same way:

```bash
unity command script eval 'var b = CourseMod.Editor.ProjectToolsConfig.Config.ModBuilder; b.DevelopmentBuild = false; b.SkipAssetBundleBuild = true; b.GenerateDebugSymbols = false; _ = b.Build(null, false, null); return "started";' "${P[@]}"
```

**Deploy.** Pass the game's mod folder to `Build` to deploy, using your own `Config.asset` flags. This
**replaces** the installed copy of the mod:

```bash
unity command script eval 'var c = CourseMod.Editor.ProjectToolsConfig.Config; var b = c.ModBuilder; b.SkipAssetBundleBuild = c.skipAssetBundleBuild; b.DevelopmentBuild = c.developmentBuild; b.GenerateDebugSymbols = c.generateDebugSymbols; _ = b.Build(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(c.adofaiPath), "Mods", "CourseMod"), c.buildEveryPlatform, c.BuildPlatforms); return "started";' "${P[@]}"
```

After editing `Assets/Editor/Info.asset` on disk (e.g. a version bump), reimport it before building, or the
build uses the old values: `UnityEditor.AssetDatabase.ImportAsset("Assets/Editor/Info.asset",
UnityEditor.ImportAssetOptions.ForceUpdate); return CourseMod.Editor.ModInfo.Info.Version;`

**3. Launch the game.** With `runApplication` enabled in Project Tools, `ProjectToolsConfig.RunGameProcess()`
launches it after a build. On Linux, UMM's doorstop only loads mods when the game starts through
`run.sh` (running the binary directly loads no mods), wrapped in `steam-run` on NixOS.

**4. Verify in the logs.** Read the Unity player log (on Linux:
`~/.config/unity3d/7th Beat Games/A Dance of Fire and Ice/Player.log`; BepInEx setups also write
`<game dir>/BepInEx/LogOutput.log`) and check, in order:

1. UMM loaded the mod (lines mentioning `CourseMod`).
2. There's no `HarmonyException`, `Patching exception`, `MissingMethodException` or `TypeLoadException`
   near the mod's load lines. Patches are applied when the mod is enabled (`Entry.OnToggle`), not at load.
3. The mod's own log lines (`LogTools.Log`, formatted `[frame | thread | time] Type.Method() -> message`)
   show the feature under test. DEBUG builds also log each `CourseModApi` event.
4. If a mod that depends on CourseMod is installed, it still loads.

Known noise that isn't ours: a `NullReferenceException` in `scrEnableIfBeta.Awake` on every scene load, a
`DivideByZeroException` in `CameraFilterPack_Blur_Movie.OnRenderImage`, and Steamworks/Discord init failures.

**Using this with an AI agent.** To give Claude Code (or a similar agent) this workflow, save this section as
a skill, e.g. `.claude/skills/coursemod-build-test/SKILL.md` (gitignored), with front matter like:

```markdown
---
name: coursemod-build-test
description: Build Course Mod, deploy it into ADOFAI, launch the game and verify it loaded by reading the game logs. Use when asked to build, test or check a patch in-game. Editor Play mode is not a valid test.
---
```

Then add your machine's specifics: the path to the `unity` binary, your game folder, and how you launch the game.

## AI use disclosure

7th Beat Games' [User-Generated Content Rules](https://7thbeat.notion.site/User-Generated-Content-Rules-ec257677b4c8457597f23f1f6a90542e#c9dac6efb40043ae89d4566e0b756aae)
require mods to disclose how much generative AI was involved, per field. [`AI-DISCLOSURE.md`](AI-DISCLOSURE.md)
is the source of truth, and the "AI use" line at the top of the README summarizes it.

- Add a `Co-Authored-By` trailer for the AI whenever it produced any part of the commit: the change, the message,
  or both. The trailers are the only record of AI involvement, and the counts come from them.
- Update the "where" column of the row for each field the AI work touched. The maintainer decides the tags.
- The build ships `AI-DISCLOSURE.md` next to the DLL, and `Utils/AiDisclosure.cs` shows the first two columns of
  the table under `## Per field` in the UMM mod settings. Keep that heading and the table layout.

## Gotchas

- If the editor assembly fails to load during a reimport (e.g. after an editor upgrade),
  `Assets/Editor/Info.asset` and `Config.asset` get saved with `m_Script: {fileID: 0}` and empty fields.
  Restore `Info.asset` from git, and don't commit the blanked version.
- Unity's API Updater may rewrite `Assets/Plugins/UnityModManager/UnityModManager.dll` in place after an
  editor upgrade. That isn't a new UMM version; restore it.
