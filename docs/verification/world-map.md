# World map verification (#24)

## Scope and evidence

The accepted [v1 contract](../world/region-format-v1.md) controls behavior. The server loads only configured local files against independently supplied expected digests. Production package authentication and activation remain #54. No dynamic occupancy, bridge plane remapping, projectile traversal, multi-tile actors or pathfinding enter this slice.

The local research connector was not available. Review used pinned upstream source, not copied code:

- [TSPS RegionManager.ts, lines 728–793](https://github.com/RSPSApp/tsps/blob/7c49b9e31e34ee4b50258fb438fea4544553d399/server/src/main/typescript/elvarg/game/collision/RegionManager.ts#L728-L793): one-tile diagonal movement checks destination and both orthogonal neighbors; destination masks include reciprocal cardinal and diagonal walls, objects, floor decoration, blocked floor, unknown and unloaded flags. Projectile flags are separate. TSPS also allows multi-step calls and larger footprints.
- [RuneLite CollisionDataFlag.java](https://github.com/runelite/runelite/blob/ba34df51158d41e86365be1250ae018e62b96d14/runelite-api/src/main/java/net/runelite/api/CollisionDataFlag.java#L33-L62): movement and line-of-sight flags are distinct; full movement blocking combines object, floor decoration and floor.
- [RuneLite WorldArea.java](https://github.com/runelite/runelite/blob/ba34df51158d41e86365be1250ae018e62b96d14/runelite-api/src/main/java/net/runelite/api/coords/WorldArea.java#L261-L446): checks directional walls and orthogonal collision for diagonal travel.

Grootscape intentionally accepts one step on one plane only, rejects absent regions without I/O, checks source and destination wall bits, and rejects a diagonal if either orthogonal tile or any of the four cardinal edges is blocked. Source full-tile blocking does not prevent departure. Unknown and unloaded flags are not serialized; unavailable regions fail closed. The code preserves projectile flags but does not execute line-of-sight rules. This is v1 contract conformance, not a claim of full OSRS parity.

## Ownership and memory

The loader verifies a bounded private byte buffer once per file, validates the header, tile combinations and catalog references, and creates a flat collision array. Material IDs and the region bytes are transient. The map owns a dictionary of regions; after construction the dictionary and arrays are not mutated. The world loop owns the game state and does not load files during movement queries. A configured invalid build stops startup. An absent configuration retains the existing empty-world startup.

A region retains 16,384 32-bit collision entries (65,536 bytes of payload). The allocation regression warms the decoder, then measures thread-local managed allocations for 16 retained region objects, excluding the input buffer, shared material set, dictionary and test result array. It asserts 65,536–65,792 bytes per region, including object and array overhead, and reports the measured allocation through the test runner. CI enables detailed output to record the result. This is not process RSS or total map memory. The map dictionary adds shared overhead depending on region count.

### Measured result

The allocation test passed on all three .NET platforms in [Verify run 46306563460](https://github.com/berniemackie97/grootscape/actions/runs/46306563460), commit `35d3cd0`, SDK 10.0.404. Each measurement retained 16 decoded regions and excluded the transient inputs and map dictionary.

| Platform | Managed allocation per region |
| --- | ---: |
| [Linux x64](https://github.com/berniemackie97/grootscape/actions/runs/46306563460/job/141483230600) | 65,592 bytes |
| [macOS arm64](https://github.com/berniemackie97/grootscape/actions/runs/46306563460/job/141483230550) | 65,592 bytes |
| [Windows x64](https://github.com/berniemackie97/grootscape/actions/runs/46306563460/job/141483230674) | 65,592 bytes |

The macOS allocation test passed; the run also exposed a separate test-host disposal race during expected startup failure. The process-level startup check replaces that test-host failure check.

## Reproduce

Run the Release .NET commands in the root README. To display the allocation measurement, use:

```sh
dotnet test --project tests/server/Grootscape.World.Tests --configuration Release --no-build --filter-class Grootscape.World.Tests.WorldMapTests --output Detailed
```

The world test project compares the golden fixture against its independent expected observations, checks coordinates and signed bounds, both wall directions, corner restrictions, absent regions and planes, malformed binary data even with matching hashes, incorrect hashes, missing files, catalog identity, in-memory and actual file replacement after a read, reciprocal walls, and region allocation. The server test verifies configured startup. `python3 tools/test-world-map-startup.py` runs the actual Release server and verifies nonzero exit, the expected diagnostic and no listening endpoint for invalid configuration. The fixture is test-only; no content is included in the default server image.
