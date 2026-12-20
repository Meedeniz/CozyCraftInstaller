<h1 align="center">CozyCraft</h1>
<p align="center"><strong>A Windows installer for a ready-to-play Minecraft Java profile</strong></p>
<p align="center">
  <a href="https://github.com/Meedeniz/CozyCraftInstaller/releases/download/v0.3.0/CozyCraftSetup.exe"><img src="download.svg" width="360" alt="Download CozyCraftSetup.exe for Windows x64"></a>
</p>
<p align="center">Windows x64 &nbsp; · &nbsp; Minecraft 26.3 &nbsp; · &nbsp; Fabric 0.20.1 &nbsp; · &nbsp; Setup 0.3.0</p>
<p align="center"><a href="#installation">Installation</a> &nbsp; · &nbsp; <a href="#included-content">Included content</a> &nbsp; · &nbsp; <a href="#updates">Updates</a> &nbsp; · &nbsp; <a href="docs/Credits.md">Credits</a> &nbsp; · &nbsp; <a href="CHANGELOG.md">Release notes</a></p>

---

CozyCraft sets up a separate **CozyCraft 26.3** installation in the official Minecraft Launcher. It checks which files work together, shows you the plan, then installs the mods, resource packs and shader you approved. Your other Minecraft installations keep their own worlds and settings.

| Fabric mods and libraries | Resource packs | Shader | Installed files |
|:---:|:---:|:---:|:---:|
| **31** | **4** | **1** | **36** |

> Setup passed an isolated installation test. Launching the profile in the official Minecraft Launcher and testing it in-game are still pending.

## Installation

Use Windows 10 or 11 x64, an internet connection and a licensed Minecraft Java Edition account. Setup is self-contained. No separate .NET installation is needed to run it.

1. Open the [official Minecraft Launcher](https://www.minecraft.net/download). Sign in there, start Java Edition once, then close Minecraft and the launcher.
2. Download [CozyCraftSetup.exe](https://github.com/Meedeniz/CozyCraftInstaller/releases/download/v0.3.0/CozyCraftSetup.exe). The Windows installer is unsigned.
3. Double-click the EXE. Choose **Check compatibility**. Click any project name to see its original page.
4. Review the selected versions, beta labels and destination. Choose **Download & install**. Click **OK** when installation finishes.
5. In **Minecraft Launcher → Java Edition → Installations**, select **CozyCraft 26.3** with the lit furnace icon and press **Play**. Enable the launcher's modded installations filter if needed.

Setup never asks for a Minecraft password or Microsoft sign-in details. The launcher handles the game, assets, Java runtime and Fabric libraries.

## Included content

| In the game | Selected projects |
| --- | --- |
| Performance and lighting | Sodium, Lithium, Iris Shaders, LambDynamicLights |
| Weather and seasons | Visual Effects+, Polytone, Weather Glass, Particle Rain, Living Wind, Serene Seasons |
| Items and movement | Animated Items, ItemPhysic Full, Hold My Items, Cinematic Interactions |
| Building and cooking | Macaw’s Furniture, Farmer’s Delight Refabricated, Hands-On Delight, Display Delight Fabric |
| Sound and textures | Presence Footsteps, Sound Physics Remastered, Fresh Animations, Actually 3D Stuff |

See the [complete list with authors and licenses](docs/Credits.md) or the [exact reference files](catalog/pack.lock.json).

**[Complementary Reimagined](https://www.complementary.dev/reimagined/) by EminGT / Complementary Development is enabled by default.** CozyCraft takes responsibility for its integration and related issues. Please direct integration reports to the CozyCraft maintainer.

Setup selects the four resource packs and the built-in packs, puts [Visual Effects+](https://modrinth.com/resourcepack/visual-effects-plus) at the top and enables [Animated Items](https://modrinth.com/resourcepack/animated-items). The preset requests borderless fullscreen, skips the Narrator welcome prompt, enables 3D held blocks and caps your own footstep gain at 25%. See [settings and pack order](docs/Settings.md).

## Updates

The goal is to recommend the **newest Minecraft release supported by the whole collection**. Setup reads [Mojang releases](https://piston-meta.mojang.com/mc/game/version_manifest_v2.json), [Fabric Meta](https://meta.fabricmc.net/) and [Modrinth](https://docs.modrinth.com/api/) on each check. It evaluates released games from newest to oldest, down to 26.3. When a release falls short, expand **Why newer releases were skipped** to see the blockers.

Setup prefers stable files, excludes Minecraft snapshots, alpha builds and unstable loaders, and names any required beta builds. The 26.3 reference uses seven betas — Sound Physics Remastered, Tough As Nails, Serene Seasons, GlitchCore, Diegesis, Visual Effects+ and Polytone. No update runs in the background.

### Why three mods are bundled

A clean installation downloads **33 files directly from Modrinth**. Three required mods have no verified alternative release feed that this installer can use automatically. CurseForge requires [authenticated file downloads](https://blog.curseforge.com/introducing-api-key-authentication-for-curseforge-file-downloads/) and respects each author's [distribution setting](https://support.curseforge.com/support/solutions/articles/9000207877-project-distribution-toggle). Its [developer terms](https://support.curseforge.com/support/solutions/articles/9000207405-curseforge-3rd-party-api-terms-and-conditions) restrict credential sharing.

Setup includes these three mods unchanged and verifies each file before installation. You don't need to download the JARs yourself. The EXE does not query CurseForge for new versions. The three **saved** comparison labels were checked on 20 December 2026.

| Included file | Version | Purpose |
| --- | --- | --- |
| [Weather Glass](https://www.curseforge.com/minecraft/mc-mods/weather-glass/files/9613436) | 0.6.2 | Weather effects on glass |
| [Hold My Items Iris Crash Fix](https://www.curseforge.com/minecraft/mc-mods/hold-my-items-iris-crash-fix/files/10247669) | 1.0.0 | Addresses a crash with Iris 1.12.x and held blocks |
| [Cinematic Interactions](https://www.curseforge.com/minecraft/mc-mods/cinematic-interactions/files/9220070) | 0.18.2 | Animated interactions with workstations |

**This build is limited to Minecraft 26.3.** Even if all three authors release 26.4 files tomorrow, this EXE will continue using its verified 26.3 files. Moving to a newer game requires a reviewed installer update and compatible releases for every required project. Setup never silently removes a required mod.

## Files and recovery

The [launcher profile](docs/Launcher.md) uses `%APPDATA%\.minecraft\CozyCraft\instances\26.3`. Reinstalling reuses verified files, preserves saves and backs up managed files under `CozyCraft\backups\26.3`. Downloads and settings are staged before the final file swap. A network failure, cancellation during staging or failed file check leaves the current installation in place.

Keep independent world backups. A system or power failure during the final swap may require manual recovery. Visual effects can vary by GPU and shader settings. Multiplayer servers also need ItemPhysic Full and its dependencies.

## Credits and independence

Every project retains its own [license and attribution](docs/Credits.md). The installer source has no selected license yet. No installer license grants rights over third-party content.

> This is an independent installer for Minecraft Java Edition. It is not an official Minecraft product and is neither approved by nor affiliated with Mojang or Microsoft. Third-party content is subject to its own licenses. This tool is provided as is, without any guarantee of compatibility.

> Bu, Minecraft Java Edition için bağımsız bir kurulum aracıdır. Resmî bir Minecraft ürünü değildir; Mojang veya Microsoft tarafından onaylanmamıştır ve onlarla bağlantılı değildir. Üçüncü taraf içerikler kendi lisanslarına tabidir. Araç olduğu gibi sunulur; uyumluluk garantisi verilmez.
