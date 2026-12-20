# Release notes

## 0.3.0 · Windows x64 release candidate · 2026-12-20

- Added Animated Items 1.7.1, Visual Effects+ 1.4.0 beta and Polytone 26.3-6.9.1 beta. The reference plan covers 31 Fabric JARs, four resource packs and one shader.
- Enable both resource packs in the CozyCraft profile automatically. Visual Effects+ has highest priority. Check the Polytone and Sodium version restrictions before registration.
- Ship one installer with three verified built-in files. This version supports Minecraft Java 26.3. Changes to the built-in set require a new installer.
- Exclude development credentials, local source paths and debugging symbols from the release build.
- [Complementary Reimagined](https://www.complementary.dev/reimagined/) by EminGT / Complementary Development is enabled by default. Report integration issues to the CozyCraft maintainer.
- Windows tests and live provider checks are documented in [Verification](docs/Verification.md). In-game checks and [distribution review](docs/Credits.md#checks-before-a-public-pack-release) are pending.

## 0.2.0 · Windows x64 private preview · 2026-12-20

- Compare Mojang releases from 26.3 onward, newest first. Show the missing projects and conflicts for skipped releases.
- Evaluated a developer-only integration for the three CurseForge projects. The published source candidate uses the fixed-file approach.
- Verify provider checksums, distribution permission, JAR identities, declared requirements of the three CurseForge mods and the Minecraft settings version before registration.
- Keep each release in a separate game directory with its own lit furnace profile. A new installation requires approval and leaves earlier worlds in place.
- Test the 26.3 → 26.4 → 26.4.1 transition with synthetic responses. Live CurseForge access and game launch remain untested. See [verification](docs/Verification.md).

## 0.1.6 · Windows x64 private preview · 2026-12-20

- Replaced the custom theme with standard Windows buttons, tables, system colors and the Windows message font.
- Both screens use the new forest banner. Escape cancels a running operation or closes an idle window.
- Removed the settings export and import feature. The standard pack defaults and per-profile update backups are unchanged.
- The Minecraft target, Fabric Loader and 33 file pins are unchanged.

## 0.1.5 · Windows x64 private preview · 2026-12-20

- Limited the local player's Presence Footsteps gain to 25% of its default. Quieter choices are retained.
- Replaced the header artwork and Windows icon. Removed the launcher status panel and package version from the two main screens.
- The review screen compares compatible, latest published and selected files. Setup checks the newest Minecraft release and continues to target only 26.3.
- The reference mod list, Fabric version and 33 file pins are unchanged.

## 0.1.4 · Windows x64 private preview · 2026-12-19

- New and updated CozyCraft 26.3 profiles start in borderless fullscreen and skip the Narrator welcome prompt. Existing Narrator settings and shortcuts stay unchanged.
- Setup shows these preferences in the installation plan. The 0.1.3 mod list and file versions are unchanged.

## 0.1.3 · Windows x64 private preview · 2026-12-19

- Added [ItemPhysic Full 1.8.18](https://modrinth.com/mod/itemphysic/version/dPCINVjI) for Fabric 26.3. Upgrading from the 0.1.2 reference plan downloads only this new file when existing files match.
- Setup checks the CreativeCore 2.14.22 minimum. The pack already includes CreativeCore 2.14.25 and Fabric API 0.170.0+26.3.
- Included content now uses the catalog for both categories and totals. The installation plan explains the multiplayer server requirement.

## 0.1.2 · Windows x64 private preview · 2026-12-19

- New and updated CozyCraft profiles use the launcher's lit furnace icon (`Furnace_On`).
- The completion dialog points directly to the **Installations** tab. **OK** closes Setup.
- The 26.3 mod list is unchanged. Macaw's Furniture remains installed.

## 0.1.1 · Windows x64 private preview · 2026-12-19

- Setup targets **Minecraft Java 26.3 only**. Review the five listed beta mods and click **Download & install** to accept the plan. This removes the version selector, separate beta checkbox and **Choose JAR** prompts.
- [Cinematic Interactions 0.18.2](https://www.curseforge.com/minecraft/mc-mods/cinematic-interactions/files/9220070) by Southware replaces Hands-On Vanilla. Hands-On Delight and Diegesis remain included.
- On a clean install, setup downloads 29 files from Modrinth and verifies three unmodified JARs embedded in the EXE. These are Weather Glass 0.6.2, Hold My Items Iris Crash Fix 1.0.0 and Cinematic Interactions 0.18.2. Setup makes no runtime requests to CurseForge or Curse Maven. Updating the embedded versions requires a new build.
- The [build inputs](docs/Credits.md#bundled-files-and-notices) for Weather Glass and the crash fix matched the earlier local SHA-512 references. The Cinematic Interactions hash comes from its Maven build input alone. The source repository excludes the JARs. The private preview includes [ThirdPartyNotices.txt](docs/ThirdPartyNotices.txt) and uses no CozyCraft download mirror.
- [Complementary Reimagined r5.10.1](https://www.complementary.dev/reimagined/) by EminGT / Complementary Development is enabled by default. CozyCraft takes responsibility for its integration and related issues.

### Before public release

Keep the EXE private until the [bundled file and public pack checks](docs/Credits.md#checks-before-a-public-pack-release) are complete. Verify the crash fix's provisional copyright attribution and the Weather Glass license conditions. Resolve the Cinematic Interactions listing’s All Rights Reserved label against the JAR’s MIT declaration and retain the CC BY 4.0 hammer attribution. Confirm the four flagged Modrinth projects' terms for this distribution channel. Choose a source license, consider code signing, test installation and game launch on a clean Windows machine and recalculate the checksum after signing or rebuilding.

## 0.1.0 · Windows x64 private preview · 2026-12-19

- English WPF setup with direct project links, launcher detection, live Minecraft and Fabric checks, Modrinth version matching and a review screen.
- First reference plan for Minecraft Java 26.3 and Fabric Loader 0.20.1. Five beta mods require consent. Two CurseForge JARs must be supplied locally.
- SHA-512 verification, separate per-version profile, settings preset, backups and recovery on failed updates. No telemetry, account handling or background updates.
- [Complementary Reimagined r5.10.1](https://www.complementary.dev/reimagined/) by EminGT / Complementary Development is enabled by default. CozyCraft takes responsibility for its integration and related issues.

