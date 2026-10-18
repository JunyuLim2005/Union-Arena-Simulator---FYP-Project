import hashlib
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


PROJECT_ROOT = Path(__file__).resolve().parents[2]
PUBLISH_SCRIPT = PROJECT_ROOT / "Tools" / "publish-card-content.ps1"
TAG = "cards-test.1"
REPOSITORY = "JunyuLim2005/FYP-CardContent"


def catalog_hash(content):
    return hashlib.sha256(content).hexdigest()[:32]


class WindowsPowerShellPublishTests(unittest.TestCase):
    def test_validate_only_accepts_valid_payload_in_windows_powershell_51(self):
        with (
            tempfile.TemporaryDirectory(dir=PROJECT_ROOT / "Temp") as temporary,
            tempfile.TemporaryDirectory(dir=PROJECT_ROOT / "Temp") as harness,
        ):
            root = Path(temporary)
            harness_root = Path(harness)
            for platform, suffix in (
                ("WindowsPlayer", "windows"),
                ("Android", "android"),
            ):
                catalog = f"catalog-{suffix}".encode()
                bundle = f"bundle-{suffix}".encode()
                catalog_name = f"catalog-{suffix}.json"
                bundle_name = f"cards-{suffix}.bundle"
                (root / catalog_name).write_bytes(catalog)
                (root / bundle_name).write_bytes(bundle)
                manifest = {
                    "SchemaVersion": 1,
                    "ContentVersion": TAG,
                    "Platform": platform,
                    "CatalogUrl": (
                        f"https://github.com/{REPOSITORY}/releases/"
                        f"download/{TAG}/{catalog_name}"
                    ),
                    "CatalogHash": catalog_hash(catalog),
                    "TotalBytes": len(bundle),
                    "Bundles": [
                        {
                            "Name": bundle_name,
                            "Url": (
                                f"https://github.com/{REPOSITORY}/releases/"
                                f"download/{TAG}/{bundle_name}"
                            ),
                            "SizeBytes": len(bundle),
                            "Hash128": "0123456789abcdef0123456789abcdef",
                            "Sha256": hashlib.sha256(bundle).hexdigest(),
                        }
                    ],
                }
                (root / f"content-manifest-{suffix}.json").write_text(
                    json.dumps(manifest, separators=(",", ":")),
                    encoding="utf-8",
                )

            fake_gh = harness_root / "fake-gh.cmd"
            fake_gh.write_text("@exit /b 0\n", encoding="ascii")
            wrapper = harness_root / "invoke-publisher.ps1"
            wrapper.write_text(
                "param([string]$ScriptPath,[string]$PublishRoot,"
                "[string]$GhExecutable)\n"
                "$ErrorActionPreference = 'Stop'\n"
                "& $ScriptPath -Tag 'cards-test.1' "
                "-Repository 'JunyuLim2005/FYP-CardContent' "
                "-PublishRoot $PublishRoot -ValidateOnly "
                "-GhExecutable $GhExecutable "
                "-CardDataValidationCommand { 0 }\n",
                encoding="utf-8",
            )

            result = subprocess.run(
                [
                    "powershell.exe",
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(wrapper),
                    str(PUBLISH_SCRIPT),
                    str(root),
                    str(fake_gh),
                ],
                cwd=PROJECT_ROOT,
                env={**os.environ, "FYP_PYTHON": sys.executable},
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                check=False,
            )

            self.assertEqual(
                result.returncode,
                0,
                result.stdout + result.stderr,
            )
            self.assertIn(
                "Card content publish validation passed (ValidateOnly).",
                result.stdout,
            )

    def test_validate_only_accepts_reduced_v2_lineage_payload(self):
        with (
            tempfile.TemporaryDirectory(dir=PROJECT_ROOT / "Temp") as temporary,
            tempfile.TemporaryDirectory(dir=PROJECT_ROOT / "Temp") as previous,
            tempfile.TemporaryDirectory(dir=PROJECT_ROOT / "Temp") as harness,
        ):
            root = Path(temporary)
            previous_root = Path(previous)
            harness_root = Path(harness)
            for platform, suffix in (
                ("WindowsPlayer", "windows"),
                ("Android", "android"),
            ):
                inherited_name = f"{suffix}-inherited.bundle"
                inherited_bytes = f"inherited-{suffix}".encode()
                inherited = {
                    "Name": inherited_name,
                    "Url": (
                        f"https://github.com/{REPOSITORY}/releases/"
                        f"download/STEIN_GATE/{inherited_name}"
                    ),
                    "SizeBytes": len(inherited_bytes),
                    "Hash128": "1" * 32,
                    "Sha256": hashlib.sha256(inherited_bytes).hexdigest(),
                }
                previous_manifest = {
                    "SchemaVersion": 1,
                    "ContentVersion": "STEIN_GATE",
                    "Platform": platform,
                    "CatalogUrl": (
                        f"https://github.com/{REPOSITORY}/releases/"
                        f"download/STEIN_GATE/catalog-{suffix}.json"
                    ),
                    "CatalogHash": "0" * 32,
                    "TotalBytes": inherited["SizeBytes"],
                    "Bundles": [inherited],
                }
                (previous_root / f"content-manifest-{suffix}.json").write_text(
                    json.dumps(previous_manifest, separators=(",", ":")),
                    encoding="utf-8",
                )

                current_name = f"{suffix}-new.bundle"
                current_bytes = f"new-{suffix}".encode()
                (root / current_name).write_bytes(current_bytes)
                current = {
                    "Name": current_name,
                    "Url": (
                        f"https://github.com/{REPOSITORY}/releases/"
                        f"download/{TAG}/{current_name}"
                    ),
                    "SizeBytes": len(current_bytes),
                    "Hash128": "2" * 32,
                    "Sha256": hashlib.sha256(current_bytes).hexdigest(),
                }
                catalog_name = f"catalog-{suffix}.json"
                catalog = json.dumps(
                    {"m_InternalIds": [inherited["Url"], current["Url"]]},
                    separators=(",", ":"),
                ).encode()
                (root / catalog_name).write_bytes(catalog)
                candidate = {
                    "SchemaVersion": 2,
                    "ContentVersion": TAG,
                    "PreviousContentVersion": "STEIN_GATE",
                    "Platform": platform,
                    "CatalogUrl": (
                        f"https://github.com/{REPOSITORY}/releases/"
                        f"download/{TAG}/{catalog_name}"
                    ),
                    "CatalogHash": catalog_hash(catalog),
                    "TotalBytes": inherited["SizeBytes"] + current["SizeBytes"],
                    "Bundles": [inherited, current],
                }
                (root / f"content-manifest-{suffix}.json").write_text(
                    json.dumps(candidate, separators=(",", ":")),
                    encoding="utf-8",
                )
                (root / f"addressables-content-state-{suffix}.bin").write_bytes(
                    f"state-{suffix}".encode()
                )

            fake_gh = harness_root / "fake-gh.cmd"
            fake_gh.write_text("@exit /b 0\n", encoding="ascii")
            wrapper = harness_root / "invoke-publisher.ps1"
            wrapper.write_text(
                "param([string]$ScriptPath,[string]$PublishRoot,"
                "[string]$PreviousRoot,[string]$GhExecutable)\n"
                "$ErrorActionPreference = 'Stop'\n"
                "& $ScriptPath -Tag 'cards-test.1' "
                "-Repository 'JunyuLim2005/FYP-CardContent' "
                "-PublishRoot $PublishRoot -PreviousRoot $PreviousRoot "
                "-ValidateOnly -GhExecutable $GhExecutable "
                "-CardDataValidationCommand { 0 }\n",
                encoding="utf-8",
            )

            result = subprocess.run(
                [
                    "powershell.exe",
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(wrapper),
                    str(PUBLISH_SCRIPT),
                    str(root),
                    str(previous_root),
                    str(fake_gh),
                ],
                cwd=PROJECT_ROOT,
                env={**os.environ, "FYP_PYTHON": sys.executable},
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                check=False,
            )

            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            self.assertIn(
                "Card content publish validation passed (ValidateOnly).",
                result.stdout,
            )

            windows_path = root / "content-manifest-windows.json"
            altered = json.loads(windows_path.read_text(encoding="utf-8"))
            altered["Bundles"][0]["Sha256"] = "f" * 64
            windows_path.write_text(
                json.dumps(altered, separators=(",", ":")),
                encoding="utf-8",
            )
            rejected = subprocess.run(
                [
                    "powershell.exe",
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(wrapper),
                    str(PUBLISH_SCRIPT),
                    str(root),
                    str(previous_root),
                    str(fake_gh),
                ],
                cwd=PROJECT_ROOT,
                env={**os.environ, "FYP_PYTHON": sys.executable},
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                check=False,
            )
            self.assertNotEqual(rejected.returncode, 0)
            self.assertIn(
                "Inherited bundle metadata changed",
                rejected.stdout + rejected.stderr,
            )


if __name__ == "__main__":
    unittest.main()
