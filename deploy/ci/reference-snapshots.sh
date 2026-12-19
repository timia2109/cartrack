#!/usr/bin/env bash
set -euo pipefail

destination=${1:?Specify an isolated output directory}
mkdir -p "$destination"
for version in v2.154.0 v2.155.0; do
    mkdir -p "$destination/$version"
    for asset in datapackage.json vehicle-db.csv.tar.gz; do
        curl --fail --location --retry 3 --silent --show-error \
            "https://github.com/MeterApp/vehicle-db/releases/download/$version/$asset" \
            --output "$destination/$version/$asset"
    done
done
python3 - "$destination" <<'PYTHON'
import hashlib
from pathlib import Path
import sys

checksums = {
    "v2.154.0/datapackage.json": "a2566e77a54ddf97bb51518c6b7e9e3968c8048fabbaea6e5567dbf9ee87fbaa",
    "v2.154.0/vehicle-db.csv.tar.gz": "e439a92d8d0e08bef7a20bcdbde20e8576671e361f8d4c12f25765e913492272",
    "v2.155.0/datapackage.json": "3261f3f84e2895d3c1c18ca0da5d27fcb89cd46373081482db9f5b3330242443",
    "v2.155.0/vehicle-db.csv.tar.gz": "e5afdd6ddf3e85819cf89d0010797a1c730d07ef679a7b64892e70492e1cad82",
}
for filename, expected in checksums.items():
    with (Path(sys.argv[1]) / filename).open("rb") as source:
        actual = hashlib.file_digest(source, "sha256").hexdigest()
    if actual != expected:
        raise SystemExit(f"Reference asset hash mismatch: {filename}")
    print(f"{filename}: OK")
PYTHON
