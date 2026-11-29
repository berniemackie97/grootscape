"""Verify the offline region compiler through its normal executable entry point."""
import copy
import hashlib
import json
import struct
import subprocess
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FIXTURE = ROOT / "tests/fixtures/world/region-v1"
DLL = ROOT / "tools/Grootscape.RegionCompiler/bin/Release/net10.0/Grootscape.RegionCompiler.dll"
NAMES = ("materials.grm", "region_-1_0.grg", "SHA256SUMS")


def run(*args):
    return subprocess.run(
        ["dotnet", str(DLL), *map(str, args)],
        cwd=ROOT, capture_output=True, text=True, check=False, timeout=60,
    )


def compile_regions(materials, regions, output):
    args = ["--materials", str(materials)]
    for region in regions:
        args.extend(["--region", str(region)])
    return run(*args, "--output", output)


def expect_success(result):
    assert result.returncode == 0, (result.returncode, result.stdout, result.stderr)


def expect_failure(result, diagnostic):
    assert result.returncode != 0, (result.stdout, result.stderr)
    assert diagnostic.lower() in result.stderr.lower(), result.stderr


def write_json(path, value):
    path.write_text(json.dumps(value), encoding="utf-8")
    return path


def verify_bytes(directory):
    assert sorted(p.name for p in directory.iterdir()) == sorted(NAMES)
    for name in NAMES:
        assert (directory / name).read_bytes() == (FIXTURE / name).read_bytes(), name
    region = (directory / NAMES[1]).read_bytes()
    materials = (directory / NAMES[0]).read_bytes()
    assert len(region) == 362536
    assert struct.unpack_from("<4sHHiiBBHI", region) == (b"GREG", 1, 24, -1, 0, 4, 64, 0, 362512)
    assert len(materials) == 32
    assert struct.unpack_from("<4sHHII", materials) == (b"GMAT", 1, 16, 2, 0)
    assert struct.unpack_from("<IBBBB", materials, 16) == (1, 84, 132, 68, 255)
    assert struct.unpack_from("<IBBBB", materials, 24) == (2, 156, 149, 138, 255)

    def u32(plane, offset, x, y):
        return struct.unpack_from("<I", region, 24 + plane * 90628 + offset + 4 * (x * 64 + y))[0]

    assert u32(0, 74244, 5, 5) == 0x200000
    assert u32(0, 74244, 10, 10) == 8
    assert u32(0, 74244, 11, 10) == 0x80
    assert u32(0, 74244, 25, 25) == 4
    assert u32(0, 74244, 26, 26) == 0x40
    assert u32(0, 33284, 20, 20) == 2
    assert region[24 + 49668 + 20 * 64 + 20] == 2
    assert region[24 + 53764 + 20 * 64 + 20] == 1
    assert struct.unpack_from("<i", region, 24 + 4 * (20 * 65 + 21))[0] == 64
    assert struct.unpack_from("<i", region, 24 + 3 * 90628)[0] == 720
    assert u32(1, 16900, 8, 8) == 2
    assert u32(1, 74244, 7, 8) == 0x200000
    assert u32(3, 74244, 0, 0) == 0x200000
    sums = b"".join(
        f"{hashlib.sha256((directory / name).read_bytes()).hexdigest()}  {name}\n".encode("ascii")
        for name in sorted(NAMES[:2])
    )
    assert (directory / "SHA256SUMS").read_bytes() == sums


def main():
    materials = FIXTURE / "materials.json"
    region = FIXTURE / "region.json"
    source = json.loads(region.read_text(encoding="utf-8"))
    catalog = json.loads(materials.read_text(encoding="utf-8"))
    expect_success(run("--help"))
    expect_failure(run(), "required")
    expect_failure(run("--unknown"), "unknown")
    expect_failure(run("--materials"), "missing")
    expect_failure(run("--materials", "a", "--materials", "b"), "duplicate")

    with tempfile.TemporaryDirectory() as temp:
        root = Path(temp)
        out = root / "first"
        expect_success(compile_regions(materials, [region], out))
        verify_bytes(out)
        equivalent = copy.deepcopy(source)
        for plane in equivalent["planes"]:
            plane["tiles"].reverse()
            plane["vertices"].reverse()
        reverse_catalog = copy.deepcopy(catalog)
        reverse_catalog["materials"].reverse()
        alternate = root / "second"
        expect_success(compile_regions(
            write_json(root / "materials.json", reverse_catalog),
            [write_json(root / "equivalent.json", equivalent)], alternate,
        ))
        verify_bytes(alternate)
        expect_failure(compile_regions(materials, [region], out), "output already exists")
        verify_bytes(out)
        empty = root / "empty"
        empty.mkdir()
        expect_failure(compile_regions(materials, [region], empty), "output already exists")
        assert not list(empty.iterdir())
        occupied = root / "occupied"
        occupied.write_text("preserve", encoding="utf-8")
        expect_failure(compile_regions(materials, [region], occupied), "output already exists")
        assert occupied.read_text(encoding="utf-8") == "preserve"

        def reject(change, diagnostic):
            invalid = copy.deepcopy(source)
            change(invalid)
            path = write_json(root / "invalid.json", invalid)
            target = root / "rejected"
            expect_failure(compile_regions(materials, [path], target), diagnostic)
            assert not target.exists()

        reject(lambda s: s.update(version=2), "version")
        reject(lambda s: s.update(version=1.0), "integer")
        reject(lambda s: s["provenance"].update(license=None), "nonempty string")
        reject(lambda s: s["provenance"].update(source="\ud800"), "Unicode")
        reject(lambda s: s.update(extra=True), "unknown property")
        reject(lambda s: s.update(regionX=33554432), "range")
        reject(lambda s: s["provenance"].update(origin="imported"), "original")
        reject(lambda s: s["planes"][0]["tiles"].append(s["planes"][0]["tiles"][0]), "duplicate tile")
        reject(lambda s: s["planes"][0]["vertices"].append(s["planes"][0]["vertices"][0]), "duplicate vertex")
        reject(lambda s: s["planes"][0]["tiles"][0].update(x=64), "range")
        reject(lambda s: s["planes"][0]["vertices"][0].update(y=65), "range")
        reject(lambda s: s["planes"][0]["defaultTile"].update(underlay=99), "unknown material")
        reject(lambda s: s["planes"][0]["defaultTile"].update(shape=3), "shape")
        reject(lambda s: s["planes"][0]["defaultTile"].update(settings=["surface", "bridge"]), "bridge")
        reject(lambda s: s["planes"][0]["defaultTile"].update(collision=["route"]), "unsupported flag")
        reject(lambda s: s["planes"][0]["defaultTile"].update(collision=["floor", "floor"]), "duplicate flag")
        reject(lambda s: s["planes"][0]["tiles"][1]["tile"].update(collision=[]), "nonreciprocal")
        reject(lambda s: s["planes"][0]["tiles"].extend([s["planes"][0]["tiles"][0]] * 4096), "at most")
        malformed = root / "malformed.json"
        malformed.write_text(region.read_text(encoding="utf-8").replace('"version": 1', '"version": 1, "version": 1', 1), encoding="utf-8")
        expect_failure(compile_regions(materials, [malformed], root / "duplicate"), "duplicate property")
        malformed.write_bytes(region.read_bytes()[:-20])
        expect_failure(compile_regions(materials, [malformed], root / "truncated"), "malformed.json")
        malformed.write_bytes(b\'{"source":"\\xff"}\')
        expect_failure(compile_regions(materials, [malformed], root / "invalid-utf8"), "UTF-8")
        with malformed.open("wb") as stream:
            stream.truncate(16 * 1024 * 1024 + 1)
        expect_failure(compile_regions(materials, [malformed], root / "oversized"), "bytes")
        bad_catalog = copy.deepcopy(catalog)
        bad_catalog["materials"].append(bad_catalog["materials"][0])
        expect_failure(compile_regions(write_json(root / "bad-materials.json", bad_catalog), [region], root / "duplicate-material"), "duplicate material")
        bad_catalog["materials"] = [dict(catalog["materials"][0], id=0)]
        expect_failure(compile_regions(write_json(root / "bad-materials.json", bad_catalog), [region], root / "zero-id"), "nonzero")
        expect_failure(compile_regions(materials, [region, region], root / "duplicate-region"), "duplicate region")

        neighbor = copy.deepcopy(source)
        neighbor["regionX"] = 0
        neighbor_path = write_json(root / "neighbor.json", neighbor)
        expect_success(compile_regions(materials, [region, neighbor_path], root / "neighbors"))
        expect_success(compile_regions(materials, [neighbor_path, region], root / "reverse-neighbors"))
        for path in (root / "neighbors").iterdir():
            assert path.read_bytes() == (root / "reverse-neighbors" / path.name).read_bytes()
        neighbor["planes"][0]["vertices"].append({"x": 0, "y": 5, "height": 1})
        expect_failure(compile_regions(materials, [region, write_json(neighbor_path, neighbor)], root / "border"), "border height")
        neighbor["planes"][0]["vertices"].pop()
        tile = copy.deepcopy(neighbor["planes"][0]["defaultTile"])
        tile["collision"] = ["west"]
        neighbor["planes"][0]["tiles"].append({"x": 0, "y": 5, "tile": tile})
        expect_failure(compile_regions(materials, [region, write_json(neighbor_path, neighbor)], root / "wall"), "nonreciprocal")
        tile["collision"] = ["projectileWest"]
        expect_failure(compile_regions(materials, [region, write_json(neighbor_path, neighbor)], root / "projectile"), "nonreciprocal")
        neighbor["regionY"] = 1
        neighbor["planes"][0]["tiles"].pop()
        neighbor["planes"][0]["vertices"].append({"x": 0, "y": 0, "height": 1})
        expect_failure(compile_regions(materials, [region, write_json(neighbor_path, neighbor)], root / "diagonal-border"), "border height")

        race = root / "race"
        with ThreadPoolExecutor(max_workers=2) as executor:
            futures = [executor.submit(compile_regions, materials, [region], race) for _ in range(2)]
            results = [f.result() for f in futures]
        assert sorted(result.returncode for result in results) == [0, 1], results
        verify_bytes(race)
        # A later attempt using different source must not replace the completed build.
        older = copy.deepcopy(source)
        older["planes"][0]["defaultHeight"] = -1
        expect_failure(compile_regions(materials, [write_json(root / "older.json", older)], race), "output already exists")
        verify_bytes(race)
        assert not list(root.glob(".region-build-*"))
    print("Region compiler verification passed.")


if __name__ == "__main__":
    main()
