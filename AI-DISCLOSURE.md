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
| Editing source (mod code, `Assets/Scripts`) | **Minor AI use** | AI-assisted changes are fixes reviewed by the maintainer (e.g. the Harmony unpatch fixes in `Entry.cs`, course Ids and PB migration, course import, course editor issues), the in-game panel showing this disclosure (`AiDisclosure.cs`), the `CourseModApi` facade and the EditMode contract tests (`Assets/Tests`). |
| Editing source (editor tooling, `Assets/Editor`) | **Minor AI use** | AI-assisted changes to the game importer, the build and the Linux launch (`GameImporter.cs`, `ModBuilder.cs`, `ProjectToolsConfig.cs`) and the package setup. The tooling is shared with sibling mods. |
| Commit message writing | **Minor AI use** | 18 of 113 commits were drafted with AI; they carry a `Co-Authored-By: Claude` trailer. |
| Documentation for players & modders (`README.md`, wiki) | **Minor AI use** | Two README sections (bundled UMM/Harmony notes, "For mod developers") were drafted with AI. |
| Contributor & agent documentation (`CLAUDE.md`, `.claude/`, this file) | **Major AI use** | Drafted by AI, then reviewed and edited by the maintainer. |
| Code analysis & review | **Minor AI use** | AI-assisted analysis is used as a reference; the maintainer makes the decisions. |
| Art, UI & graphics | **No AI** | |
| Text & translations (`Assets/Resources/*.ftl`) | **No AI** | |
| Audio | **No AI** | The mod ships no audio. |

Counts are as of 2026-12-04. The figures above come from the git history (the `Co-Authored-By`
trailers). If you contribute work made with AI, add a trailer and update the row for that field.
