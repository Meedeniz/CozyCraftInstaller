# Windows verification · CozyCraft 0.3.0

Tested on Windows x64 with .NET SDK 10.0.405. Builds use the self-contained Windows x64 runtime. All installation tests used disposable launcher directories. No test signed in to a player account or changed a real game profile.

| Check | Result |
| --- | --- |
| Release build | Passed with zero compiler warnings and errors. The published executable passed the embedded file check. |
| Windows startup | Launched the actual EXE in normal application mode, checked that the CozyCraft Setup window responded and closed it normally. |
| Compatibility scan | Mojang reported 26.4.1. Setup selected 26.3 with stable Fabric Loader 0.20.1. The three included mods and other projects, including Visual Effects+ and Polytone, blocked 26.4. |
| Live reference installation | Reproduced the 36-file reference lock. Verified the downloads, built-in files, Fabric metadata and preset in a temporary directory. |
| Live default installation | The published EXE ran its own check and installed the recommended plan with 33 Modrinth downloads and three embedded files. All 36 installed hashes matched. The test confirmed the four enabled resource packs, VFX+ at highest priority, Polytone, fullscreen, skipped onboarding and capped footstep gain. |
| Simulated future catalogs | Synthetic provider responses and deliberately updated compatibility records selected 26.4 with one 26.4.1 blocker, then 26.4.1 after the last blocker was removed. No 26.3 file was installed on a new game release. |
| New dependencies | Validated Animated Items animation data and VFX+ Polytone definitions. Checked the Polytone and Sodium incompatibility ranges in both directions. |
| Existing instance | A 0.2.0 fixture required exactly three additions. Repeating the installation caused no extra downloads or profiles and kept the test world intact. The older ItemPhysic, Cinematic Interactions and launcher icon migrations also passed. |
| Failed downloads and rollback | Rejected corrupt and truncated files, unexpected origins, archive traversal, unauthorized substitutions, cancellation, connection loss, dependency conflicts and a launcher name collision. The test world and global files were unchanged. |
| Build hygiene | The two application assemblies contain no embedded debug symbol files. A separate local scan checked the release payloads, bundled archive contents and source tree for identifying paths, unexpected branding and credential patterns. All 380 runtime payloads matched the installed Microsoft runtime packs. |
| Actual Minecraft Launcher | **Pending.** Registration was tested with temporary profile JSON only. |
| Actual game and effects | **Pending.** No world was started. Visual compatibility, input and sound have not been tested in the running client. |

## Reproduce

From the repository root, use `.\build.ps1 -Live` with the [verified build inputs](Credits.md#bundled-files-and-notices). To separately exercise the reference lock, run `dotnet run -c Release --project tests/CozyCraft.Tests -- --live`. Omitting `-- --live` runs offline checks. The installer hash changes if the files, build environment or signing change.

## Final checks on a clean Windows PC

1. Start Minecraft Java once in the official launcher and close both programs. Install CozyCraft and confirm the lit furnace entry under Installations.
2. Open that entry's folder. Verify it points to the isolated CozyCraft directory. Start the profile and create a disposable world.
3. Check top-priority Visual Effects+, water and fog in daylight and rain, particles, the shader and the Animated Items diamond in the inventory. Test held 3D items separately. Listen for footsteps and confirm no onboarding prompt.
4. Close the game and launcher. Install again and confirm that the same world is available and the launcher shows one CozyCraft 26.3 entry.
5. Check the [permission review](Credits.md#checks-before-a-public-pack-release) separately. A successful local test does not grant distribution rights.
