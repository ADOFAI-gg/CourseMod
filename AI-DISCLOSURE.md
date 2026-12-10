# AI use disclosure

This disclosure follows the "AI-Generated Output" section of 7th Beat Games'
[User-Generated Content Rules](https://7thbeat.notion.site/User-Generated-Content-Rules-ec257677b4c8457597f23f1f6a90542e#c9dac6efb40043ae89d4566e0b756aae).
It lists, per kind of work, how much generative AI was involved and where.

| Tag | Meaning (from the 7BG rules) |
|:--|:--|
| **No AI** | Everything was created by humans. |
| **Minor AI use** | AI output was used only as a reference or was heavily modified, so human creativity contributed substantially, or AI output is less than 50% of the total. |
| **Major AI use** | AI output was used as-is or lightly modified, so human creativity had little to no impact, or AI output is 50% or more of the total. |

## Per field

| Field | Tag | Where / how much |
|:--|:--|:--|
| Source code (Actual mod code, `Assets/Scripts`) | **Minor AI use** | AI-assisted changes are fixes reviewed by the maintainer (e.g. the Harmony unpatch fixes in `Entry.cs`, course Ids and PB migration, course import, course editor issues), the in-game panel showing this disclosure (`AiDisclosure.cs`), the `CourseModApi` facade, the EditMode contract tests (`Assets/Tests`), the `CourseSession` and Harmony patch refactors (`Assets/Scripts/Player`, `Assets/Scripts/Patches`), the course transition flow split out of the transition scene (`CourseTransition`, `CourseTransitionSceneBase`, `CourseLauncher`), the play record v2 migration (`PlayRecordMigration`), X-accuracy read from the game with a game version check (`LevelPlayerStats`, `GameCompatibility`), the perfect counts on the results (`HitMarginDisplay`), a course that loaded forever on some saves (`CourseTransition`, `GameplayPatches.LevelStart`), and a one-time reformat with `dotnet format`. |
| Source code (Unity editor tooling such as game importer and mod builder, `Assets/Editor`) | **Minor AI use** | AI-assisted changes to the game importer, the build and the Linux launch (`GameImporter.cs`, `ModBuilder.cs`, `ProjectToolsConfig.cs`) and the package setup, plus the one-time reformat. |
| Commit message writing (Labeling the works) | **Minor AI use** | 59 of 170 commits carry a `Co-Authored-By: Claude` trailer, which marks AI involvement in the commit. Commits squashed into one pull request merge count one by one. In most of them AI drafted the message; some older ones only had their message generated, and some recent ones only had the change made with AI.|
| Documentation for players & modders (`README.md`, Wiki) | **Minor AI use** | Three README sections (bundled UMM/Harmony notes, "For mod developers", "Contributing") were drafted with AI. |
| Contributor documentation (`CONTRIBUTING.md`, This file) | **Major AI use** | Drafted by AI, then reviewed and edited by the maintainer. |
| Repository tooling (`tools/`, `.githooks/`, `.editorconfig`, `Assets/Plugins/Harmony/0Harmony.ExternalAnnotations.xml`) | **Major AI use** | The format script, the pre-commit hook, the style config and the Harmony annotations for Rider were written by AI and reviewed by the maintainer. |
| Code analysis & review | **Minor AI use** | AI-assisted analysis is used as a reference; the maintainer makes the decisions. |
| Art, UI & graphics | **No AI** | |
| Text & translations (`Assets/Resources/*.ftl`) | **No AI** | |
| Audio | **No AI** | The mod ships no audio. |

Counts are as of 2026-12-11. The figures above come from the git history (the `Co-Authored-By`
trailers). If you contribute work made with AI, add a trailer and update the row for that field.
