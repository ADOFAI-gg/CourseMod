# Course Mod

![image](./docs/banner.png)
<sup><sub>Carefully drawn by [CrackThrough](https://github.com/CrackThrough).</sub></sup>

> **AI use:** Minor AI use in code, commit messages and player docs; Major AI use in contributor docs and repo tooling; No AI in art, text and audio.
> See [AI-DISCLOSURE.md](AI-DISCLOSURE.md) for details per field.

## Description
A mod for the game [“A Dance of Fire and Ice”](https://store.steampowered.com/app/977950/A_Dance_of_Fire_and_Ice/).

This project supports playing & editing player-made “course”.
There are various features to help players build a course, release them,
and even allow other mod developers to arbitrarily open any courses.

More of that on the [wiki](https://github.com/ADOFAI-gg/CourseMod/wiki).

## For mod developers
Use [`CourseModApi`](Assets/Scripts/CourseModApi.cs): it reads and starts courses, exposes the running session,
raises `SessionStarted` / `LevelFinished` / `CourseEnded` / `SessionEnded`, and follows semantic versioning.
CourseMod's other public types may change between minor versions.

To present a course with your own scene (start screen, countdown, results), derive a component from
[`CourseTransitionSceneBase`](Assets/Scripts/Components/Scenes/CourseTransitionSceneBase.cs), put it in a scene your
mod loads, and start the course with `CourseModApi.BeginCourse(course, new CourseStartOptions { TransitionSceneName =
"YourScene" })`. CourseMod keeps running the course (levels, countdown, personal bests) through
`CourseModApi.CurrentTransition`; your scene only shows it. Since 0.3.0.

Your mod binds to whatever CourseMod the player has installed, so require a minimum version in your `Info.json`
(`"Requirements": ["CourseMod-0.3.0"]` for custom transition scenes, `0.2.0` otherwise) and check `CourseModApi.Version` at runtime before using newer members.

## Overview
- Uses Unity 6000.3.25f1 (must be in sync with the game)
- Uses [Harmony 2](https://harmony.pardeike.net/)
- UnityModManager and Harmony are bundled in [/Assets/Plugins](Assets/Plugins) instead of being imported from the game,
  since a Linux install may load UMM through BepInEx (e.g. `BepInEx.UMMLoader`, whose UMM build references BepInEx and HarmonyX).
  To update them, replace the files with `UnityModManager.dll`, `UnityModManager.xml`, `dnlib.dll` and the top-level `0Harmony.dll`
  from the [UMM installer](https://adof.ai/umm).
- Build options available at `Project Tools` under Unity Editor’s `Modding` ribbon menu.

## Contributing
See [CONTRIBUTING.md](CONTRIBUTING.md) for the setup, code style, git hooks, API rules and how to build and test
from the command line.

## License
LGPL 3.0; Refer to [LICENSE](LICENSE).

For files under [/Assets/Editor](Assets/Editor), refer to [/Assets/Editor/LICENSE](<Assets/Editor/LICENSE>).

| Dependency              | License                                                                                                                                                                                                                                                                                         |
|:------------------------|:------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| A Dance of Fire and Ice | [End User License Agreement](https://store.steampowered.com//eula/977950_eula_0)                                                                                                                                                                                                                |
| Unity & TextMeshPro     | [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license)                                                                                                                                                                                                             |
| LiberationSans          | [OFL](<Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt>)                                                                                                                                                                                                                                     |
| UiRoundedCorners        | [MIT](Assets/Scripts/Plugins/UiRoundedCorners/LICENSE)                                                                                                                                                                                                                                          |
| openupm                 | -                                                                                                                                                                                                                                                                                               |
| NuGetForUnity           | [MIT](Library/PackageCache/com.github-glitchenzo.nugetforunity@4.5.0/LICENSE.md)<br/>_(The path may vary per each clone. If you cannot find the file after cloning, refer to the [Original License](https://github.com/GlitchEnzo/NuGetForUnity/blob/master/LICENSE) for more details.)_        |
| DOTween & DOTweenPro    | _Because this repository references the DOTween assemblies from the base game, it is rather difficult to include the "original" "readme.txt" file; but here's the [Original License](https://dotween.demigiant.com/license.php#header) for your reference. (Please support them too!)_          |
| UnityModManager         | [MIT](Assets/Plugins/UnityModManager/LICENSE)<br/>_(0.32.5, taken from the installer at [adof.ai/umm](https://adof.ai/umm).)_ |
| Harmony                 | [MIT](Assets/Plugins/Harmony/LICENSE)<br/>_(2.3.6, the version UnityModManager installs for this game; taken from the same installer.)_ |
| dnlib                   | [MIT](Assets/Plugins/UnityModManager/LICENSE.dnlib)<br/>_(UnityModManager's dependency, taken from the same installer.)_ |
| IndexRange              | _Because this is installed via NuGet (which locally downloads the package in user directory,) it is rather difficult to include the "original" license file; but here's the [Original License](https://github.com/bgrainger/IndexRange/blob/master/LICENSE) for your reference._                |
| Json.NET                | _Because this is installed via NuGet (which locally downloads the package in user directory,) it is rather difficult to include the "original" license file; but here's the [Original License](https://github.com/JamesNK/Newtonsoft.Json/blob/master/LICENSE.md) for your reference._          |
| Fluent.Net              | _Because this is installed via NuGet (which locally downloads the package in user directory,) it is rather difficult to include the "original" license file; but here's the [Original License](https://github.com/blushingpenguin/Fluent.Net/blob/master/LICENSE) for your reference._          |
