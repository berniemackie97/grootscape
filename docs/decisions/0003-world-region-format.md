# 0003: World region source and runtime data

Status: Accepted.

The owner selected the design direction. PR #175 merged the proposal; issue #26 retains the acceptance and compiled fixture exit criteria.

## Context

Issue #26 defines the format for #24 and #35. The owner selected an original content format with import tools, JSON source, compiled binary data, signed coordinates, 64 x 64 regions, four planes, 32-bit collision flags, vertex heights and layered terrain materials.

TSPS uses four planes, 64 x 64 tiles, flat collision storage and directional collision masks. RuneLite independently exposes the same region dimensions and separate movement and line-of-sight flags. The TSPS map editor preserves explicit vertex heights at region boundaries; the cache editor separates definitions, placement and the original cache. RuneLite stores underlay, overlay, overlay path and rotation separately. These sources establish reference representation, not full OSRS behavior.

## Decision

Use the [region format v1 contract](../world/region-format-v1.md). Keep source JSON and compiled binary separate. The C# server and C++23 engine read the same documented binary layout. Use an offline .NET 10 compiler with System.Text.Json, explicit little-endian encoding and no new runtime dependency for the first region. Use one validator in the compiler and CI. Runtime readers must still reject invalid binary input and resolve material IDs against the compiled catalog from the same verified build. Verify the exact bytes used for decoding against trusted expected digests. A checksum alone does not authenticate a package. #54 owns the authenticated production manifest and activation policy; the compiler publishes new build directories without replacing earlier output.

Use the canonical format as the document boundary for the future first-party authoring workspace (#161). Do not build a temporary editor or depend on a reference cache at runtime. Tiled or other external editors can export through an importer later; their document models are not the runtime contract. The desktop host and UI framework for #160 remain separate product and dependency decisions; select them before implementing the editor, not as part of the region compiler.

The original fixture contains an authored region, original material colors and expected movement observations. The first compiler slice must compile the region and material catalog, record their checksums and verify reproducibility before #26 is complete. Do not add production world loading or rendering in this spike.

## Consequences

Explicit source defaults and per-coordinate overrides keep flat terrain concise without procedural runtime generation. Fixed-width dense arrays simplify bounds checks and independent readers. The first binary format is uncompressed; packaging and delivery belong to #54. A full region has 64 KiB of raw collision entries. This is a calculated array size, not a measured managed allocation or total region memory. #24 measures its actual storage.

Importers must identify the source revision and preserve or reject unsupported semantics. They must not silently collapse movement, projectile, route or dynamic occupancy flags. Bridge plane remapping, larger actor footprints, route-only blocking, line of sight and additional overlay geometry need their own evidence and regression tests. V1 is an initial static terrain and single-tile collision contract, not a complete cache implementation.

The fixture contains original data only. Record Apache-2.0 for this first-party verification fixture under the [licensing decision](0007-project-licensing.md). Keep fixture use in repository tests. Production content distribution remains outside this decision.

## Sources

- [TSPS region](https://github.com/RSPSApp/tsps/blob/7c49b9e31e34ee4b50258fb438fea4544553d399/server/src/main/typescript/elvarg/game/collision/Region.ts)
- [TSPS movement and terrain decoding](https://github.com/RSPSApp/tsps/blob/7c49b9e31e34ee4b50258fb438fea4544553d399/server/src/main/typescript/elvarg/game/collision/RegionManager.ts)
- [TSPS collision flag categories](https://github.com/RSPSApp/tsps/blob/7c49b9e31e34ee4b50258fb438fea4544553d399/client/common/CollisionFlag.ts)
- [TSPS terrain geometry](https://github.com/RSPSApp/tsps/blob/7c49b9e31e34ee4b50258fb438fea4544553d399/client/rs/scene/SceneTileModel.ts)
- [TSPS map editor](https://github.com/RSPSApp/tsps/blob/7c49b9e31e34ee4b50258fb438fea4544553d399/docs/map-editor-area-copy.md)
- [TSPS cache editor](https://github.com/RSPSApp/tsps/blob/7c49b9e31e34ee4b50258fb438fea4544553d399/server/docs/agents/cache-editor.md)
- [RuneLite region](https://github.com/runelite/runelite/blob/ba34df51158d41e86365be1250ae018e62b96d14/cache/src/main/java/net/runelite/cache/region/Region.java)
- [RuneLite world coordinates](https://github.com/runelite/runelite/blob/ba34df51158d41e86365be1250ae018e62b96d14/runelite-api/src/main/java/net/runelite/api/coords/WorldPoint.java)
- [RuneLite collision flags](https://github.com/runelite/runelite/blob/ba34df51158d41e86365be1250ae018e62b96d14/runelite-api/src/main/java/net/runelite/api/CollisionDataFlag.java)

Local research MCP was unavailable. The format choices are Grootscape decisions. No reference source code or assets enter the fixture.

## Verification and approval

The owner selected the format direction recorded above and approved the offline .NET compiler project. The engineering review in [PR #178](https://github.com/berniemackie97/grootscape/pull/178) confirms the v1 contract and its validation and publication boundaries; acceptance takes effect on merge. Issue #174 tracks implementation and verification; #26 tracks the compiled fixture exit evidence.
