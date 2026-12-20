# Credits and download permissions

This catalog covers the **CozyCraft 0.3.0** reference files for Minecraft Java 26.3. We checked the official project records on 19 and 20 December 2026. Project links lead to the authors’ pages. Version links open the exact file metadata or CurseForge file page. The [manifest](../catalog/manifest.json) records the IDs, checksums and the policy for each entry. The installer’s license does not apply to third-party content.

**[Complementary Reimagined](https://www.complementary.dev/reimagined/) by EminGT / Complementary Development is enabled by default.** CozyCraft takes responsibility for issues arising from its use in this pack. Report integration issues to CozyCraft. The original archive stays unchanged. Iris reads settings from separate files.

## Installer artwork and version listings

The private Windows icon uses the first frame of the lit [Campfire (S) JE2 BE2](https://minecraft.wiki/w/File:Campfire_(S)_JE2_BE2.gif) from [Minecraft Wiki](https://minecraft.wiki/w/Campfire). The underlying game asset belongs to Mojang and Microsoft. Setup converts the transparent 300-pixel GIF to ten Windows icon sizes. The forest banner was supplied as `reim1_oldGrowth.jpg` for this project. The image, generated icon and embedded previews are excluded from Git. Verify permission for both images or replace them before distributing a build.

The [saved CurseForge listings](../catalog/curseforge-releases.json) reflect the 26.3 Fabric listings checked on 20 December 2026 for [Weather Glass](https://www.curseforge.com/minecraft/mc-mods/weather-glass), [Hold My Items Iris Crash Fix](https://www.curseforge.com/minecraft/mc-mods/hold-my-items-iris-crash-fix) and [Cinematic Interactions](https://www.curseforge.com/minecraft/mc-mods/cinematic-interactions/files/9345442). The 0.18.30 beta for Cinematic Interactions is shown for comparison. The installer uses the reviewed 0.18.2 release. These listings provide comparison labels only.

## How to read the tables

On a clean reference install, Setup downloads 33 files from the original Modrinth projects and reads three original JARs from the EXE. The source repository contains no mod binaries. CozyCraft runs no file mirror.

- **API** means the user requests a private installation from the original author's Modrinth listing. The [Modrinth API terms](https://modrinth.com/legal/terms) grant conditional access for in-app downloads. The [official API](https://docs.modrinth.com/api/) supplies the file location and SHA-512.
- **Review** uses the same private download path. Public distribution of a collection outside the hosting platform needs further review. Check the project-specific conditions below.
- **Bundled** means the private build embeds the unmodified JAR and setup verifies it before installation. Players need no separate copy. The installer makes no requests to CurseForge or Maven at runtime. Clicking a project link opens the original listing in the user's browser.

## Bundled files and notices

The official file pages list the following [Curse Maven](https://www.cursemaven.com/) build coordinates. Curse Maven is a third-party dependency service. CozyCraft calculated all three SHA-512 values locally. The Weather Glass and crash fix inputs matched previously recorded local reference hashes. Cinematic Interactions has only the hash calculated from its Maven build input. No publisher checksum was available for these files. A matching digest verifies the file against the reference. It does not grant distribution rights.

| Original file | Build coordinate | SHA-512 reference |
|---|---|---|
| [Weather Glass 0.6.2](https://www.curseforge.com/minecraft/mc-mods/weather-glass/files/9613436) | `curse.maven:weather-glass-1757481:9613436` | Earlier local copy and Maven input |
| [Hold My Items Iris Crash Fix 1.0.0](https://www.curseforge.com/minecraft/mc-mods/hold-my-items-iris-crash-fix/files/10247669) | `curse.maven:hold-my-items-iris-crash-fix-1869941:10247669` | Earlier local copy and Maven input |
| [Cinematic Interactions 0.18.2](https://www.curseforge.com/minecraft/mc-mods/cinematic-interactions/files/9220070) | `curse.maven:cinematic-interactions-1743441:9220070` | Maven input only |

[ThirdPartyNotices.txt](ThirdPartyNotices.txt) includes the Weather Glass required notice and [PolyForm Shield 1.0.0](https://polyformproject.org/licenses/shield/1.0.0) URL. The license restricts competing uses. Keep its notice and terms with every copy.

The crash fix's `fabric.mod.json` credits Tylor Kok and specifies [MIT](https://spdx.org/licenses/MIT.html). The JAR contains no separate copyright or license text. CozyCraft supplies the MIT text and a provisional attribution using that author and the 2026 publication year from the file listing. Confirm the copyright holder and year with the author before distributing this build.

Cinematic Interactions 0.18.2 credits Southware. Both `LICENSE` and `fabric.mod.json` in the pinned JAR declare MIT for the code, consistent with the [upstream license](https://github.com/neoldev/CinematicInteractions/blob/main/LICENSE) (copyright © 2026 Southware). The [CurseForge listing](https://www.curseforge.com/minecraft/mc-mods/cinematic-interactions/files/9220070) displays All Rights Reserved. Confirm the distribution terms for this exact build with the author before a public release.

The [upstream credits](https://github.com/neoldev/CinematicInteractions/blob/main/CREDITS.md) identify [Just a Hammer](https://sketchfab.com/3d-models/just-a-hammer-0b069177ed664af1b8efec018bc55cee) by [RDiamonds](https://sketchfab.com/RDiamonds) as the source of the hammer model and textures under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Southware converted the model to Minecraft JSON, changed the UV mapping, renamed texture files and adjusted the scale and grip for the anvil animation. CozyCraft preserves the original JAR. No creator endorsement is implied.

## Mods and libraries

**ItemPhysic Full** is downloaded directly from Modrinth during installation. The [Modrinth listing](https://modrinth.com/mod/itemphysic) and [CurseForge listing](https://www.curseforge.com/minecraft/mc-mods/itemphysic) show LGPL 2.1. The verified 1.8.18 Fabric JAR declares LGPL-3.0-only in `fabric.mod.json`, consistent with the [26.x source license](https://github.com/CreativeMD/ItemPhysic/blob/26.x/LICENSE). Confirm the applicable terms with CreativeMD before redistributing this file.

| Project | Credited creators and maintainers | License or terms | 26.3 reference version | Method |
|---|---|---|---|---|
| [Sodium](https://modrinth.com/mod/sodium) | CaffeineMC (JellySquid, IMS and douira) | [PolyForm Shield 1.0.0](https://github.com/CaffeineMC/sodium/blob/dev/LICENSE.md) | [mc26.3-0.9.3-fabric](https://api.modrinth.com/v2/version/tFcTKXDx) | API |
| [Lithium](https://modrinth.com/mod/lithium) | CaffeineMC (JellySquid and 2No2Name) | [LGPL-3.0-only](https://spdx.org/licenses/LGPL-3.0-only.html) | [mc26.3-0.26.6-fabric](https://api.modrinth.com/v2/version/W9og9eYF) | API |
| [Iris Shaders](https://modrinth.com/mod/iris) | Iris team (coderbot, IMS212, Justsnoopy30 and FoundationGames) | [LGPL-3.0-only](https://spdx.org/licenses/LGPL-3.0-only.html) | [1.12.3+26.3-fabric](https://api.modrinth.com/v2/version/fvZhQOqk) | API |
| [LambDynamicLights](https://modrinth.com/mod/lambdynamiclights) | LambdAurora | [Lambda License](https://github.com/LambdAurora/LambDynamicLights/blob/26.3/LICENSE) | [4.13.1+26.3](https://api.modrinth.com/v2/version/psn1Sf1S) | API |
| [Continuity](https://modrinth.com/mod/continuity) | PepperCode1 (Pepper_Bell) | [LGPL-3.0-only](https://spdx.org/licenses/LGPL-3.0-only.html) | [3.0.1+26.3](https://api.modrinth.com/v2/version/Jt2sCWTQ) | API |
| [Weather Glass](https://www.curseforge.com/minecraft/mc-mods/weather-glass/files/9613436) | DuffoPuffo | [PolyForm Shield 1.0.0](https://polyformproject.org/licenses/shield/1.0.0) | [0.6.2](https://www.curseforge.com/minecraft/mc-mods/weather-glass/files/9613436) | Bundled |
| [Particle Rain](https://modrinth.com/mod/particle-rain) | PigCart | [MIT](https://spdx.org/licenses/MIT.html) | [v4.0.5+26.3-fabric](https://api.modrinth.com/v2/version/SccvbU3Z) | API |
| [Subtle Effects](https://modrinth.com/mod/subtle-effects) | MincraftEinstein and TheEnderCore | All rights reserved | [1.15.3](https://api.modrinth.com/v2/version/igsrd43g) | API |
| [Living Wind](https://modrinth.com/mod/living-wind) | MacatMovie | All rights reserved | [v1.5.1.1-Fabric-26.3.x](https://api.modrinth.com/v2/version/bvRcZx9a) | Review |
| [Fancy World Animations](https://modrinth.com/mod/fwa) | maDU59_ | [MIT](https://spdx.org/licenses/MIT.html) | [1.3.15](https://api.modrinth.com/v2/version/LkxiwjWg) | API |
| [ItemPhysic Full](https://modrinth.com/mod/itemphysic) | CreativeMD | [LGPL 2.1 listing](https://api.modrinth.com/v2/project/aT8BzaOj) / [LGPL 3.0 source](https://github.com/CreativeMD/ItemPhysic/blob/26.x/LICENSE) | [1.8.18](https://api.modrinth.com/v2/version/dPCINVjI) | API |
| [Hold My Items](https://modrinth.com/mod/hold-my-items) | thesapling, jonthemoron and the Hold My Items team | All rights reserved | [6.0.1](https://api.modrinth.com/v2/version/oPZbBEqa) | API |
| [Hold My Items Iris Crash Fix](https://www.curseforge.com/minecraft/mc-mods/hold-my-items-iris-crash-fix/files/10247669) | Tylor Kok (CurseForge uploader user_itz8j7h84tpzuzww) | [MIT](https://spdx.org/licenses/MIT.html) | [1.0.0](https://www.curseforge.com/minecraft/mc-mods/hold-my-items-iris-crash-fix/files/10247669) | Bundled |
| [Entity Model Features](https://modrinth.com/mod/entity-model-features) | Traben | [LGPL-3.0-only](https://spdx.org/licenses/LGPL-3.0-only.html) | [3.3.16-fabric-26.3](https://api.modrinth.com/v2/version/GVxY2L5M) | API |
| [Entity Texture Features](https://modrinth.com/mod/entitytexturefeatures) | Traben | [LGPL-3.0-only](https://spdx.org/licenses/LGPL-3.0-only.html) | [7.2.10-fabric-26.3](https://api.modrinth.com/v2/version/sDdsuQIE) | API |
| [Presence Footsteps](https://modrinth.com/mod/presence-footsteps) | Sollace and Hurricaaane (Ha3) | [PolyForm Shield 1.0](https://polyformproject.org/licenses/shield/1.0.0) | [1.15.0+26.3](https://api.modrinth.com/v2/version/dadB31Pe) | API |
| [Sound Physics Remastered](https://modrinth.com/mod/sound-physics-remastered) | Max Henkel, Sonic Ether, vlad2305m and Saint | [GPL-3.0-only](https://spdx.org/licenses/GPL-3.0-only.html) | [fabric-1.5.5+26.3](https://api.modrinth.com/v2/version/JETFdFk8) **beta** | API |
| [Macaw's Furniture](https://modrinth.com/mod/macaws-furniture) | Sketch Macaw and Peachy Macaw | All rights reserved | [3.4.2](https://api.modrinth.com/v2/version/8Z6HSCVW) | API |
| [Cinematic Interactions](https://www.curseforge.com/minecraft/mc-mods/cinematic-interactions/files/9220070) | Southware (CurseForge file uploader Meridusk) | [MIT for code](https://github.com/neoldev/CinematicInteractions/blob/main/LICENSE), [CC BY 4.0 for hammer](https://github.com/neoldev/CinematicInteractions/blob/main/CREDITS.md), listing requires review | [0.18.2](https://www.curseforge.com/minecraft/mc-mods/cinematic-interactions/files/9220070) | Bundled |
| [Farmer's Delight Refabricated](https://modrinth.com/mod/farmers-delight-refabricated) | vectorwing, ChrysanthCow, Cassian, MehVahdJukaar and ProbablyEkho | [MIT](https://spdx.org/licenses/MIT.html) | [26.3-3.6.32](https://api.modrinth.com/v2/version/DgSkU0Wt) | API |
| [Hands-On Delight](https://modrinth.com/mod/handson-delight) | Pocky (Pocky-l) | [MIT](https://spdx.org/licenses/MIT.html) | [1.9.1+26.3-fabric](https://api.modrinth.com/v2/version/wO50S32m) | API |
| [Display Delight Fabric](https://modrinth.com/mod/display-delight-fabric) | cargocats (cargocat) | [LGPL-3.0-or-later](https://spdx.org/licenses/LGPL-3.0-or-later.html) | [1.8.5-mc26.3](https://api.modrinth.com/v2/version/1NU2weOx) | API |
| [Tough As Nails](https://modrinth.com/mod/tough-as-nails) | Adubbz and Forstride | All rights reserved | [21.11.0.17](https://api.modrinth.com/v2/version/mS9YLbjr) **beta** | Review |
| [Serene Seasons](https://modrinth.com/mod/serene-seasons) | Adubbz and Forstride | All rights reserved | [26.1.2.0.12](https://api.modrinth.com/v2/version/ebrw0hDS) **beta** | Review |
| [Fabric API](https://modrinth.com/mod/fabric-api) | FabricMC contributors | [Apache-2.0](https://spdx.org/licenses/Apache-2.0.html) | [0.170.0+26.3](https://api.modrinth.com/v2/version/uim1dISX) | API |
| [GlitchCore](https://modrinth.com/mod/glitchcore) | Adubbz | All rights reserved | [26.3.0.0.5](https://api.modrinth.com/v2/version/kfFeDnrp) **beta** | Review |
| [CreativeCore](https://modrinth.com/mod/creativecore) | CreativeMD and AriaFreeze | [LGPL-3.0-only](https://spdx.org/licenses/LGPL-3.0-only.html) | [2.14.25](https://api.modrinth.com/v2/version/pB8O6fTf) | API |
| [Fzzy Config](https://modrinth.com/mod/fzzy-config) | fzzyhmstrs | [TDL-M 1.3](https://github.com/fzzyhmstrs/Timefall-Development-Licence-Modified) | [0.7.7+fix3+26.3](https://api.modrinth.com/v2/version/YkOumqzV) | API |
| [Diegesis](https://modrinth.com/mod/diegesis-api) | Pocky (Pocky-l) | [MIT](https://spdx.org/licenses/MIT.html) | [1.0.0-beta.28+26.3-fabric](https://api.modrinth.com/v2/version/nzPUDKIz) **beta** | API |
| [Fabric Language Kotlin](https://modrinth.com/mod/fabric-language-kotlin) | FabricMC contributors | [Apache-2.0](https://spdx.org/licenses/Apache-2.0.html) | [1.14.4+kotlin.2.5.0](https://api.modrinth.com/v2/version/5gm6MHc3) | API |
| [Polytone](https://modrinth.com/mod/polytone) | MehVahdJukaar and Plantkillable | [Supplementaries Team License 1.6](https://github.com/MehVahdJukaar/polytone/blob/26.3/LICENSE.md#5-modpack-clarification) in the JAR, GPL-3.0-or-later on the listing | [26.3-6.9.1](https://modrinth.com/mod/polytone/version/yAdrA45K) **beta** | API |

## Resource packs and shader

| Project | Credited creators and maintainers | License or terms | 26.3 reference version | Method |
|---|---|---|---|---|
| [Fresh Animations](https://modrinth.com/resourcepack/fresh-animations) | FreshLX | FreshLX terms | [1.11.2](https://api.modrinth.com/v2/version/xfE3qfr5) | API |
| [Actually 3D Stuff](https://modrinth.com/resourcepack/actually-3d-stuff) | arch1vways | [MIT](https://spdx.org/licenses/MIT.html) | [1.5](https://api.modrinth.com/v2/version/4V80raWR) | API |
| [Animated Items](https://modrinth.com/resourcepack/animated-items) | Palette (palettemc) | [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/) | [1.7.1](https://api.modrinth.com/v2/version/dTBLoIsL), unmodified | API |
| [Visual Effects+ (VFX+)](https://modrinth.com/resourcepack/visual-effects-plus) | dosya | All rights reserved | [1.4.0](https://modrinth.com/resourcepack/visual-effects-plus/version/gWRRuDUY) **beta** | Review |
| [Complementary Reimagined](https://modrinth.com/shader/complementary-reimagined) | EminGT / Complementary Development | [Complementary License 1.8](https://github.com/ComplementaryDevelopment/ComplementaryReimagined/blob/main/License.txt) | [r5.10.1](https://api.modrinth.com/v2/version/fokAwHpM) | API |

## Why these versions

- The [official Minecraft manifest](https://piston-meta.mojang.com/mc/game/version_manifest_v2.json) listed 26.4.1 as the latest release at review time. The [Hold My Items Iris Crash Fix](https://www.curseforge.com/minecraft/mc-mods/hold-my-items-iris-crash-fix) listing supports only 26.3, Iris 1.12.x and Fabric Loader 0.20 or newer. [Fabric’s metadata](https://meta.fabricmc.net/v2/versions/loader/26.3) listed Loader 0.20.1 as stable. The [loader](https://github.com/FabricMC/fabric-loader/tree/0.20.1) is by FabricMC contributors under [Apache-2.0](https://github.com/FabricMC/fabric-loader/blob/0.20.1/LICENSE).
- The [Iris version record](https://api.modrinth.com/v2/version/fvZhQOqk) pins [Sodium 0.9.3](https://api.modrinth.com/v2/version/tFcTKXDx). [Fzzy Config](https://api.modrinth.com/v2/version/YkOumqzV) brings in Fabric Language Kotlin. The tables show each installed file once. Libraries inside unmodified upstream archives retain their own notices.
- Cinematic Interactions 0.18.2 is the latest stable Fabric build for 26.3 at review time. It requires Fabric API 0.163.0+26.3 or later, Fabric Loader 0.19.5 or later and Java 25 or later. The reference plan uses Fabric API 0.170.0+26.3 and Loader 0.20.1 with the launcher's Java 25 runtime. Cloth Config and Mod Menu are optional. Hands-On Delight and Diegesis remain in the pack.
- The three bundled mods limit this build to Minecraft 26.3. Seven beta files appear in the reference plan, including Visual Effects+ and Polytone. Setup shows their names before installation.
- Visual Effects+ requires Polytone. Its Fabric JAR adds a required Fabric API dependency that the Modrinth version metadata omits. Sodium 0.9.3 rejects Polytone builds through 26.3-6.8.6. Setup checks both directions using the actual mod metadata. Polytone is downloaded unchanged from Modrinth in accordance with section 5 of the license inside the JAR.
- Display Delight Fabric credits [Display Delight by jkvin114](https://modrinth.com/mod/display-delight) for assets and parts of its code. The built-in packs are supplied by their parent mods and do not require separate downloads.

## Checks before a public pack release

Sharing the EXE also distributes the three embedded mods. Before publishing, verify that the intended use meets the Weather Glass noncompete condition, confirm the crash fix's attribution and resolve the conflicting Cinematic Interactions license information. Review the applicable provider terms and include the [required notices](#bundled-files-and-notices), including credit for the modified hammer model and textures. Review the separate Modrinth conditions below as well.

1. [Living Wind](https://modrinth.com/mod/living-wind) asks authors of public packs hosted outside Modrinth and CurseForge to contact MacatMovie for specific permission.
2. [Serene Seasons](https://modrinth.com/mod/serene-seasons) and [Tough As Nails](https://modrinth.com/mod/tough-as-nails) describe permission for free Modrinth-hosted packs using official builds. Confirm permission for an independent public installer with the authors.
3. [GlitchCore](https://modrinth.com/mod/glitchcore) lists all rights reserved. Confirm terms for an independent public pack with Adubbz.
4. Retain the credit and links for [Subtle Effects](https://modrinth.com/mod/subtle-effects), [Macaw’s Furniture](https://modrinth.com/mod/macaws-furniture), [Hold My Items](https://modrinth.com/mod/hold-my-items), [Farmer’s Delight Refabricated](https://modrinth.com/mod/farmers-delight-refabricated) and [Fresh Animations](https://modrinth.com/resourcepack/fresh-animations). Their project pages set specific conditions on use in packs or redistribution.
5. Keep [LambDynamicLights](https://github.com/LambdAurora/LambDynamicLights/blob/26.3/LICENSE) binaries on the author’s hosting service. [Fzzy Config’s license](https://github.com/fzzyhmstrs/Timefall-Development-Licence-Modified) expressly allows a manifest that downloads from Modrinth or CurseForge. [Complementary’s license](https://github.com/ComplementaryDevelopment/ComplementaryReimagined/blob/main/License.txt) requires the existing Modrinth or CurseForge system, an unmodified archive, visible attribution on each description page when enabled by default, and responsibility for integration issues.
6. [Visual Effects+](https://modrinth.com/resourcepack/visual-effects-plus) reserves all rights. Confirm permission for this distribution channel with dosya before public release. Keep [Animated Items](https://modrinth.com/resourcepack/animated-items) unmodified and credited for noncommercial use. Download [Polytone](https://modrinth.com/mod/polytone) directly from its official source. Do not bundle it.
7. Recheck terms when changing versions or hosting arrangements. The project-specific review flags are release notes for maintainers. They do not grant publication or redistribution rights.
