"""A changed working tree must not overwrite a historical source snapshot."""
from pathlib import Path
import csv
import hashlib
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

raw = Path(__file__).resolve().parent
classes = {c.get("classname").split(".")[-1]
           for c in ET.parse(raw / "Unity-CardEffects.xml").getroot().findall(".//test-case")}
with tempfile.TemporaryDirectory(prefix="evidence-check-", dir=raw) as temp:
    project = Path(temp)
    assert project.resolve().is_relative_to(raw.resolve())
    target = project / "Test Case Result" / "_raw" / "synthetic-history"
    snapshots = target / "test-sources"
    sources = project / "Assets" / "Tests" / "EditMode"
    snapshots.mkdir(parents=True)
    sources.mkdir(parents=True)
    for filename in ["export_results.py", "Unity-CardEffects.xml", "run-info.json", "exit-info.json"]:
        shutil.copy2(raw / filename, target / filename)
    original = b"authentic source used for the historical run\n"
    rows = []
    for cls in classes:
        source = sources / (cls + ".cs")
        source.write_bytes(b"subsequently changed working source\n")
        (snapshots / source.name).write_bytes(original)
        rows.append({"Path": str(source), "Hash": hashlib.sha256(original).hexdigest().upper()})
    with (target / "source-sha256.csv").open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=["Path", "Hash"])
        writer.writeheader()
        writer.writerows(rows)
    result = subprocess.run([sys.executable, str(target / "export_results.py")],
                            capture_output=True, text=True)
    assert result.returncode != 0 and "Source changed" in result.stderr
    assert all(path.read_bytes() == original for path in snapshots.glob("*.cs"))
    assert not (target / "source-consistency.json").exists()
    assert not (project / "Test Case Result" / "SUMMARY.md").exists()
print("PASS: changed sources reject re-export before changing preserved evidence or result files.")
