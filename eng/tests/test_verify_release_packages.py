# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import importlib.util
import json
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest import mock


SCRIPT = Path(__file__).parents[1] / "verify-release-packages.py"
SPEC = importlib.util.spec_from_file_location("verify_release_packages", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)


class VerifyReleasePackagesTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.manifest = {
            "schemaVersion": 1,
            "repository": "zion-sati/Example",
            "repositoryUrl": "https://github.com/zion-sati/Example",
            "releaseVersion": "0.1.0-rc.1",
            "releaseTag": "v0.1.0-rc.1",
            "sourceCommit": "a" * 40,
            "packages": ["NetWasm.Example"],
        }

    def tearDown(self) -> None:
        self.temporary.cleanup()

    def create_package(
        self,
        *,
        package_id: str = "NetWasm.Example",
        version: str = "0.1.0-rc.1",
        dependency_version: str = "[0.1.0-rc.1]",
        repository_commit: str | None = None,
        host_manifest: dict[str, object] | None = None,
        files: dict[str, str] | None = None,
        icon: str = "<icon>icon.png</icon>",
        icon_file: str = "icon.png",
    ) -> Path:
        repository_commit = repository_commit or "a" * 40
        path = self.root / f"{package_id}.{version}.nupkg"
        nuspec = f"""<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata>
    <id>{package_id}</id>
    <version>{version}</version>
    <authors>Zion Sati</authors>
    <description>Test package.</description>
    {icon}
    <repository type="git" url="https://github.com/zion-sati/Example" commit="{repository_commit}" />
    <dependencies>
      <group targetFramework="NetWasm,Version=v0.1">
        <dependency id="NetWasm.Dependency" version="{dependency_version}" />
      </group>
    </dependencies>
  </metadata>
</package>
"""
        with zipfile.ZipFile(path, "w") as archive:
            archive.writestr(f"{package_id}.nuspec", nuspec)
            archive.writestr(icon_file, "icon")
            if host_manifest is not None:
                archive.writestr("tools/host-tools-manifest.json", json.dumps(host_manifest))
            for name, content in (files or {}).items():
                archive.writestr(name, content)
        return path

    def test_accepts_exact_allowlisted_package(self) -> None:
        self.create_package()

        packages = MODULE.validate_packages(self.root, self.manifest)

        self.assertEqual(["NetWasm.Example"], [package["id"] for package in packages])
        self.assertEqual("a" * 40, packages[0]["repositoryCommit"])

    def test_rejects_unexpected_package(self) -> None:
        self.create_package(package_id="NetWasm.Unexpected")

        with self.assertRaisesRegex(ValueError, "allowlist mismatch"):
            MODULE.validate_packages(self.root, self.manifest)

    def test_rejects_unpinned_netwasm_dependency(self) -> None:
        self.create_package(dependency_version="0.1.0-rc.1")

        with self.assertRaisesRegex(ValueError, "not pinned"):
            MODULE.validate_packages(self.root, self.manifest)

    def test_rejects_wrong_repository_commit(self) -> None:
        self.create_package(repository_commit="b" * 40)

        with self.assertRaisesRegex(ValueError, "repository commit"):
            MODULE.validate_packages(self.root, self.manifest)

    def test_requires_an_icon_the_package_holds(self) -> None:
        for missing in ({"icon": ""}, {"icon_file": "other.png"}):
            with self.subTest(missing):
                self.create_package(**missing)

                with self.assertRaisesRegex(ValueError, "NetWasm.Example has no icon"):
                    MODULE.validate_packages(self.root, self.manifest)

    def test_requires_the_notices_of_the_code_a_package_holds(self) -> None:
        for package_id, notices in MODULE.REQUIRED_NOTICES.items():
            complete = {name: "\n".join(phrases) for name, phrases in notices.items()}
            path = self.create_package(package_id=package_id, files=complete)
            self.assertEqual(package_id, MODULE.inspect_package(path, self.manifest)["id"])
            for name, phrases in notices.items():
                with self.subTest(package=package_id, missing=name):
                    path = self.create_package(
                        package_id=package_id, files={key: value for key, value in complete.items() if key != name})
                    with self.assertRaisesRegex(ValueError, f"missing the license notice {name}"):
                        MODULE.inspect_package(path, self.manifest)
                for phrase in phrases:
                    with self.subTest(package=package_id, name=name, without=phrase):
                        path = self.create_package(
                            package_id=package_id, files={**complete, name: complete[name].replace(phrase, "")})
                        with self.assertRaisesRegex(ValueError, "does not contain"):
                            MODULE.inspect_package(path, self.manifest)

    def test_the_repository_holds_every_required_notice(self) -> None:
        source = Path(__file__).parents[2] / "src"
        vendored = {
            "native/brotli.LICENSE.txt": "native/external/brotli/LICENSE",
            "native/openssl.LICENSE.txt": "native/external/openssl/LICENSE.txt",
            "native/zlib-ng.LICENSE.md": "native/external/zlib-ng/LICENSE.md",
        }
        for package_id, notices in MODULE.REQUIRED_NOTICES.items():
            files = {
                name: (source / vendored.get(name, f"NetWasm.CoreLib/{name}")).read_text(encoding="utf-8")
                for name in notices
            }
            MODULE.verify_notices(package_id, self.create_package(package_id=package_id, files=files))

    def test_writes_hash_bound_receipt(self) -> None:
        self.create_package()
        packages = MODULE.validate_packages(self.root, self.manifest)
        receipt_path = self.root / "receipt.json"

        MODULE.write_receipt(receipt_path, self.manifest, packages)

        receipt = json.loads(receipt_path.read_text(encoding="utf-8"))
        self.assertEqual("PASS", receipt["status"])
        self.assertEqual(1, receipt["packageCount"])
        self.assertEqual(64, len(receipt["packages"][0]["sha256"]))

    def test_writes_local_verification_timing(self) -> None:
        path = self.root / "timings" / "verification.json"

        MODULE.write_timing(path, self.manifest, 3, 1.23456)

        timing = json.loads(path.read_text(encoding="utf-8"))
        self.assertEqual("local-verification", timing["operation"])
        self.assertEqual("0.1.0-rc.1", timing["version"])
        self.assertEqual(3, timing["packageCount"])
        self.assertEqual(1.235, timing["durationSeconds"])

    def test_host_package_requires_release_source_and_records_provenance(self) -> None:
        package_id = "NetWasm.HostTools.osx-arm64"
        host_manifest = {
            "hostRid": "osx-arm64",
            "sourceCommit": self.manifest["sourceCommit"],
            "upstream": {"node": "26.7.0"},
        }
        package = self.create_package(
            package_id=package_id, host_manifest=host_manifest
        )

        with self.assertRaisesRegex(ValueError, "requires release source"):
            MODULE.inspect_package(package, self.manifest)

        source = self.root / "source"
        source.mkdir()
        with mock.patch.object(MODULE.subprocess, "run") as verify_host:
            result = MODULE.inspect_package(package, self.manifest, source)

        self.assertEqual(host_manifest, result["hostTools"])
        arguments = verify_host.call_args.args[0]
        self.assertIn("--source-commit", arguments)
        self.assertIn(self.manifest["sourceCommit"], arguments)
        self.assertIn(str(source / "eng/toolchain.json"), arguments)

    def test_runtime_pack_requires_release_source_and_runs_closure_gate(self) -> None:
        package = self.create_package(package_id="NetWasm.Runtime.Pack")
        with self.assertRaisesRegex(ValueError, "requires release source"):
            MODULE.inspect_package(package, self.manifest)

        source = self.root / "source"
        source.mkdir()
        with mock.patch.object(MODULE.subprocess, "run") as verify_runtime:
            MODULE.inspect_package(package, self.manifest, source)

        arguments = verify_runtime.call_args.args[0]
        self.assertIn("verify-runtime-pack-package.py", arguments[1])
        self.assertIn(str(source), arguments)

    def test_accepts_github_release_lightweight_tag_without_signer_policy(self) -> None:
        source = self.root / "source"
        source.mkdir()
        subprocess.run(["git", "init", "-q", source], check=True)
        subprocess.run(["git", "-C", source, "config", "user.name", "Test"], check=True)
        subprocess.run(
            ["git", "-C", source, "config", "user.email", "test@example.invalid"],
            check=True,
        )
        (source / "file.txt").write_text("release\n", encoding="utf-8")
        subprocess.run(["git", "-C", source, "add", "file.txt"], check=True)
        subprocess.run(["git", "-C", source, "commit", "-q", "-m", "Release"], check=True)
        subprocess.run(
            ["git", "-C", source, "tag", self.manifest["releaseTag"]], check=True
        )
        self.manifest["sourceCommit"] = subprocess.check_output(
            ["git", "-C", source, "rev-parse", "HEAD"], text=True
        ).strip()

        MODULE.verify_source(source, self.manifest)

        with mock.patch.object(MODULE, "verify_signature") as verify_signature:
            MODULE.verify_source(source, self.manifest, self.root / "allowed-signers")

        verify_signature.assert_called_once_with(
            source,
            self.root / "allowed-signers",
            "verify-commit",
            self.manifest["sourceCommit"],
        )

    def test_accepts_transparent_merge_with_signed_second_parent(self) -> None:
        source = self.root / "source"
        allowed_signers = self.root / "allowed-signers"
        calls = {
            ("rev-list", "--parents", "-n", "1", "merge"): "merge base signed-head",
            ("rev-parse", "merge^{tree}"): "release-tree",
            ("rev-parse", "signed-head^{tree}"): "release-tree",
        }
        direct_error = subprocess.CalledProcessError(1, ["git", "verify-commit"])
        with mock.patch.object(
            MODULE, "verify_signature", side_effect=[direct_error, None]
        ) as verify_signature, mock.patch.object(
            MODULE, "git", side_effect=lambda _root, *arguments: calls[arguments]
        ):
            MODULE.verify_commit_signature(source, allowed_signers, "merge")

        self.assertEqual(
            [
                mock.call(source, allowed_signers, "verify-commit", "merge"),
                mock.call(source, allowed_signers, "verify-commit", "signed-head"),
            ],
            verify_signature.call_args_list,
        )

    def test_rejects_merge_when_signed_parent_changes_the_tree(self) -> None:
        source = self.root / "source"
        allowed_signers = self.root / "allowed-signers"
        calls = {
            ("rev-list", "--parents", "-n", "1", "merge"): "merge base signed-head",
            ("rev-parse", "merge^{tree}"): "merge-tree",
            ("rev-parse", "signed-head^{tree}"): "signed-tree",
        }
        direct_error = subprocess.CalledProcessError(1, ["git", "verify-commit"])
        with mock.patch.object(
            MODULE, "verify_signature", side_effect=direct_error
        ), mock.patch.object(
            MODULE, "git", side_effect=lambda _root, *arguments: calls[arguments]
        ), self.assertRaises(subprocess.CalledProcessError):
            MODULE.verify_commit_signature(source, allowed_signers, "merge")


if __name__ == "__main__":
    unittest.main()
