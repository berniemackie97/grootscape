"""Verify that the real server exits before serving traffic for invalid world builds."""
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[1]
FIXTURE = ROOT / "tests/fixtures/world/region-v1"
SERVER = ROOT / "src/server/Grootscape.Server/bin/Release/net10.0/Grootscape.Server.dll"
CATALOG_HASH = "d295b67bd6d5c4791cb2b2a094ebf6363e785456eded4721c9ec0fbb627d0ef7"
REGION_HASH = "098cdda6e14ff0730a8073d515610e20a4793d2add6086d9b13a3ce2324a887c"


def expect_startup_failure(settings, diagnostic):
    args = ["dotnet", str(SERVER)]
    args.extend(f"--WorldMap:{key}={value}" for key, value in settings.items())
    env = dict(os.environ, ASPNETCORE_URLS="http://127.0.0.1:0", ASPNETCORE_ENVIRONMENT="Production")
    result = subprocess.run(
        args, cwd=ROOT, env=env, capture_output=True,
        encoding="utf-8", errors="replace", timeout=30, check=False,
    )
    output = result.stdout + result.stderr
    assert result.returncode != 0, output
    assert diagnostic in output, output
    assert "Now listening on" not in output, output
    assert "Application started" not in output, output


def main():
    settings = {
        "Directory": str(FIXTURE),
        "CatalogSha256": CATALOG_HASH,
        "Regions:0:X": "-1",
        "Regions:0:Y": "0",
        "Regions:0:Sha256": REGION_HASH,
    }
    expect_startup_failure(dict(settings, CatalogSha256="0" * 64), "materials.grm: SHA-256 digest mismatch.")
    missing_coordinate = dict(settings)
    del missing_coordinate["Regions:0:Y"]
    expect_startup_failure(missing_coordinate, "Each configured region requires both X and Y coordinates.")
    print("World map startup rejection passed.")


if __name__ == "__main__":
    main()
