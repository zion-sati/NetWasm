# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Synthetic package gates for the restore-owned native host tools."""

from __future__ import annotations

import copy
import hashlib
import io
import importlib.util
import json
import stat
import sys
import tarfile
import tempfile
import unittest
import urllib.error
import zipfile
from pathlib import Path
from unittest.mock import patch


ROOT = Path(__file__).resolve().parents[2]
ICON = ROOT / "eng/package-icon.png"


def load(name: str, file: str):
    spec = importlib.util.spec_from_file_location(name, ROOT / "eng" / file)
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


stage = load("netwasm_stage_host_tools", "stage-host-tools.py")
verify = load("netwasm_verify_host_tools", "verify-host-tools-package.py")
build_host_tools = load("netwasm_build_host_tools", "build-host-tools-package.py")


class HostToolsPackageTests(unittest.TestCase):
    def test_release_train_publishes_and_stages_nwc_for_each_version(self):
        output = Path(self.temporary.name) / "output"
        cache = Path(self.temporary.name) / "cache"
        events = []

        def run(command, **_kwargs):
            command = [str(value) for value in command]
            if command[:2] == ["dotnet", "publish"]:
                events.append(("publish", next(
                    value.removeprefix("-p:Version=") for value in command
                    if value.startswith("-p:Version="))))
                self.assertIn("-p:PublishAot=true", command)
                self.assertEqual("1", _kwargs["env"]["ZERO_AR_DATE"])
                self.assertEqual("win-x64", command[command.index("-r") + 1])
                compiler = Path(command[command.index("-o") + 1]) / "nwc.exe"
                compiler.parent.mkdir(parents=True)
                compiler.write_bytes(b"nwc")
            elif command[1].endswith("stage-host-tools.py"):
                events.append(("stage", command[command.index("--version") + 1]))
                self.assertTrue(Path(command[command.index("--compiler") + 1]).is_file())
                stage_root = Path(command[command.index("--output") + 1])
                version = command[command.index("--version") + 1]
                (stage_root / "tools/bin").mkdir(parents=True)
                (stage_root / "tools/bin/node.exe").write_bytes(b"node")
                (stage_root / "tools/host-tools-manifest.json").write_text(
                    json.dumps({
                        "hostRid": "win-x64",
                        "packageVersion": version,
                        "files": [{"path": "tools/bin/node.exe"}],
                    })
                )
            elif command[0] == "dotnet":
                version = next(
                    value.removeprefix("-p:PackageVersion=")
                    for value in command if value.startswith("-p:PackageVersion=")
                )
                stage_root = Path(next(
                    value.removeprefix("-p:NetWasmHostToolsStagingRoot=")
                    for value in command
                    if value.startswith("-p:NetWasmHostToolsStagingRoot=")
                ))
                destination = output / f"NetWasm.HostTools.win-x64.{version}.nupkg"
                destination.parent.mkdir(parents=True, exist_ok=True)
                with zipfile.ZipFile(destination, "w") as archive:
                    archive.write(
                        stage_root / "tools/host-tools-manifest.json",
                        "tools/host-tools-manifest.json",
                    )
                    archive.writestr("tools/bin/node.exe", b"node")
                events.append(("pack", version))
            else:
                events.append(("verify", command[command.index("--version") + 1]))
            return None

        with patch.object(
            build_host_tools.subprocess,
            "check_output",
            side_effect=("a" * 40 + "\n", "1\n"),
        ), patch.object(build_host_tools.subprocess, "run", side_effect=run), \
                patch.object(build_host_tools, "ROOT", Path(self.temporary.name) / "repository"):
            results = build_host_tools.build_many(
                "win-x64", ["0.5.0-preview.1", "0.5.0"], output, cache
            )

        self.assertEqual(
            [
                ("publish", "0.5.0-preview.1"), ("stage", "0.5.0-preview.1"), ("pack", "0.5.0-preview.1"),
                ("publish", "0.5.0"), ("stage", "0.5.0"), ("pack", "0.5.0"),
            ],
            [event for event in events if event[0] != "verify"],
        )
        self.assertEqual(2, len(results))

    RID = "osx-arm64"
    VERSION = "0.1.0"
    PACKAGE_ID = "NetWasm.HostTools.osx-arm64"

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="netwasm-host-tools-test-")
        self.addCleanup(self.temporary.cleanup)
        self.package = Path(self.temporary.name) / f"{self.PACKAGE_ID}.{self.VERSION}.nupkg"
        self.pins = json.loads((ROOT / "eng/toolchain.json").read_text())

    def make_package(self, *, defect: str | None = None) -> None:
        executable = b"\xcf\xfa\xed\xfe\x0c\x00\x00\x01" + b"test"
        payload = {
            "LICENSE.txt": b"combined",
            "README.md": b"readme",
            "licenses/Node-LICENSE": b"node notice",
            "licenses/LLVM-LICENSE.txt": b"llvm notice",
            "licenses/LLD-LICENSE.txt": b"lld notice",
            "licenses/LLVM-BLAKE3-LICENSE": b"blake3 notice",
            "licenses/LLVM-ThirdParty-NOTICES.txt": b"embedded notices",
            "licenses/Binaryen-LICENSE": b"binaryen notice",
            **{notice: b"wasm-tools notice" for notice in verify.WASM_TOOLS_NOTICES},
            **{packaged: (ROOT / source).read_bytes() for packaged, source in verify.COMPILER_NOTICES.items()},
            **{f"tools/bin/{role}": executable for role in verify.ROLES},
        }
        roles = {role: f"tools/bin/{role}" for role in verify.ROLES}
        manifest = {
            "schemaVersion": 1,
            "packageId": self.PACKAGE_ID,
            "packageVersion": self.VERSION,
            "hostRid": "win-x64" if defect == "wrong-host" else self.RID,
            "sourceCommit": "a" * 40,
            "upstream": {
                "emscripten": self.pins["emscripten"],
                "emsdkReleaseCommit": self.pins["hostArtifacts"]["emsdkReleaseCommit"],
                "lldOrigin": "emsdk-release",
                "llvmLld": self.pins["llvmLld"],
                "binaryen": self.pins["binaryen"],
                "node": self.pins["node"],
                "wasmTools": self.pins["wasmTools"],
                "archives": [
                    {"role": role, **self.pins["hostArtifacts"]["hosts"][self.RID][role]}
                    for role in ("emsdk", "node", "wasmTools")
                ],
            },
            "roles": roles,
            "files": [
                {
                    "path": name,
                    "size": len(data),
                    "sha256": hashlib.sha256(data).hexdigest(),
                }
                for name, data in sorted(payload.items())
            ],
        }
        if defect == "wrong-architecture":
            payload["tools/bin/node"] = b"\x7fELFwrong"
            data = payload["tools/bin/node"]
            file = next(item for item in manifest["files"] if item["path"] == "tools/bin/node")
            file["size"] = len(data)
            file["sha256"] = hashlib.sha256(data).hexdigest()
        if defect == "wrong-hash":
            payload["tools/bin/node"] = b"changed"
        if defect == "unpinned-wasm-tools":
            manifest["upstream"]["wasmTools"] = "1.0.0"
        if defect == "missing-notice":
            del payload["licenses/Node-LICENSE"]
        if defect == "extra-binary":
            payload["tools/bin/unexpected"] = executable
        if defect == "changed-compiler-notice":
            payload["licenses/nwc-THIRD-PARTY-NOTICES.txt"] = b"changed"
            data = payload["licenses/nwc-THIRD-PARTY-NOTICES.txt"]
            file = next(item for item in manifest["files"]
                        if item["path"] == "licenses/nwc-THIRD-PARTY-NOTICES.txt")
            file["size"] = len(data)
            file["sha256"] = hashlib.sha256(data).hexdigest()
        with zipfile.ZipFile(self.package, "w") as archive:
            metadata = {
                "[Content_Types].xml": b"",
                "_rels/.rels": b"",
                "package/services/metadata/core-properties/core-properties.psmdcp": b"",
                f"{self.PACKAGE_ID}.nuspec": (
                    f'<package><metadata><id>{self.PACKAGE_ID}</id>'
                    f'<version>{self.VERSION}</version>'
                    '<repository type="git" url="https://github.com/zion-sati/netwasm" '
                    f'commit="{"a" * 40}"/></metadata></package>'
                ).encode(),
                "tools/host-tools-manifest.json": json.dumps(manifest).encode(),
                "icon.png": b"another icon" if defect == "icon" else ICON.read_bytes(),
            }
            for name, data in sorted((payload | metadata).items()):
                entry = zipfile.ZipInfo(name)
                entry.create_system = 3
                mode = stat.S_IFLNK | 0o777 if defect == "symlink" and name == "tools/bin/node" else (
                    stat.S_IFREG | (0o755 if name.startswith("tools/bin/") else 0o644)
                )
                entry.external_attr = mode << 16
                archive.writestr(entry, data)

    def test_valid_payload_is_accepted(self):
        self.make_package()
        result = verify.inspect(self.package, self.RID, self.VERSION)
        self.assertEqual(self.PACKAGE_ID, result["packageId"])
        self.assertEqual("a" * 40, result["sourceCommit"])

    def test_repository_signature_archive_entry_is_accepted(self):
        self.make_package()
        with zipfile.ZipFile(self.package, "a") as archive:
            archive.writestr(".signature.p7s", b"synthetic signature")
        result = verify.inspect(self.package, self.RID, self.VERSION)
        self.assertEqual(self.PACKAGE_ID, result["packageId"])

    def test_the_icon_is_the_repositorys(self):
        self.make_package(defect="icon")
        with self.assertRaisesRegex(ValueError, "icon differs from its source"):
            verify.inspect(self.package, self.RID, self.VERSION)

    def test_signature_entry_does_not_allow_other_archive_entries(self):
        for unexpected in (".signature.P7S", "nested/.signature.p7s", "extra.txt"):
            with self.subTest(entry=unexpected):
                self.make_package()
                with zipfile.ZipFile(self.package, "a") as archive:
                    archive.writestr(".signature.p7s", b"synthetic signature")
                    archive.writestr(unexpected, b"unexpected")
                with self.assertRaisesRegex(ValueError, "extra archive entries"):
                    verify.inspect(self.package, self.RID, self.VERSION)

    def test_invalid_signature_archive_shapes_are_rejected(self):
        for defect in ("compressed", "empty", "symlink", "directory", "duplicate"):
            with self.subTest(defect=defect):
                self.make_package()
                entry = zipfile.ZipInfo(".signature.p7s")
                entry.create_system = 3
                entry.external_attr = stat.S_IFREG << 16
                data = b"synthetic signature"
                if defect == "compressed":
                    entry.compress_type = zipfile.ZIP_DEFLATED
                elif defect == "empty":
                    data = b""
                elif defect == "symlink":
                    entry.external_attr = stat.S_IFLNK << 16
                elif defect == "directory":
                    entry.external_attr = stat.S_IFDIR << 16
                with zipfile.ZipFile(self.package, "a") as archive:
                    archive.writestr(entry, data)
                    if defect == "duplicate":
                        archive.writestr(entry, data)
                with self.assertRaises(ValueError):
                    verify.inspect(self.package, self.RID, self.VERSION)

    def test_missing_notice_extra_binary_bad_hash_architecture_symlink_and_host_fail(self):
        for defect in (
            "missing-notice", "extra-binary", "wrong-hash",
            "wrong-architecture", "symlink", "wrong-host", "changed-compiler-notice",
            "unpinned-wasm-tools",
        ):
            with self.subTest(defect=defect):
                self.make_package(defect=defect)
                with self.assertRaises(ValueError):
                    verify.inspect(self.package, self.RID, self.VERSION)

    def test_package_size_cap_is_enforced(self):
        self.make_package()
        with patch.object(verify, "MAX_PACKAGE_BYTES", 1):
            with self.assertRaisesRegex(ValueError, "size budget"):
                verify.inspect(self.package, self.RID, self.VERSION)

    def test_archive_path_traversal_and_symlink_escape_are_rejected(self):
        for unsafe in ("../escape", "/absolute", "nested/../escape", "nested\\escape"):
            with self.subTest(path=unsafe), self.assertRaises(ValueError):
                stage.safe_member(unsafe)

        archive = Path(self.temporary.name) / "escape.tar"
        with tarfile.open(archive, "w") as writer:
            link = tarfile.TarInfo("install/bin/wasm-ld")
            link.type = tarfile.SYMTYPE
            link.linkname = "../../outside"
            writer.addfile(link)
            for name in ("lld", "wasm-opt", "wasm-merge"):
                data = name.encode()
                item = tarfile.TarInfo(f"install/bin/{name}")
                item.size = len(data)
                writer.addfile(item, io.BytesIO(data))
        with self.assertRaisesRegex(ValueError, "in-archive link"):
            stage.read_members(archive, {
                "wasm-ld": "install/bin/lld",
                "wasm-opt": "install/bin/wasm-opt",
                "wasm-merge": "install/bin/wasm-merge",
            })

    def test_wasm_tools_comes_from_its_release_archive_with_its_licenses(self):
        cache = Path(self.temporary.name) / "cache"
        cache.mkdir()
        files = {name: name.encode() for name in stage.WASM_TOOLS_LICENSES}

        def pinned(name: str, data: bytes) -> dict[str, str]:
            sha = hashlib.sha256(data).hexdigest()
            (cache / f"{sha[:16]}-{name}").write_bytes(data)
            return {"url": f"https://example.invalid/v1/{name}", "sha256": sha}

        tar_bytes = io.BytesIO()
        with tarfile.open(fileobj=tar_bytes, mode="w:gz") as writer:
            for name, data in files.items() | {("wasm-tools", b"linux tool")}:
                item = tarfile.TarInfo(f"wasm-tools-1.0.0-x86_64-linux/{name}")
                item.size = len(data)
                writer.addfile(item, io.BytesIO(data))
        linux = stage.wasm_tools_files(
            pinned("wasm-tools-1.0.0-x86_64-linux.tar.gz", tar_bytes.getvalue()), "linux-x64", cache)
        self.assertEqual(files | {"wasm-tools": b"linux tool"}, linux)

        zip_bytes = io.BytesIO()
        with zipfile.ZipFile(zip_bytes, "w") as writer:
            for name, data in files.items() | {("wasm-tools.exe", b"windows tool")}:
                writer.writestr(f"wasm-tools-1.0.0-x86_64-windows/{name}", data)
        windows = stage.wasm_tools_files(
            pinned("wasm-tools-1.0.0-x86_64-windows.zip", zip_bytes.getvalue()), "win-x64", cache)
        self.assertEqual(b"windows tool", windows["wasm-tools"])

        with self.assertRaisesRegex(ValueError, "Unexpected wasm-tools archive"):
            stage.wasm_tools_files(pinned("wasm-tools.7z", b"other"), "linux-x64", cache)

    def test_release_archive_download_and_cache_are_hash_pinned(self):
        payload = b"versioned release asset"
        source = {
            "url": "https://example.invalid/wasm-ld.zip",
            "sha256": hashlib.sha256(payload).hexdigest(),
        }
        cache = Path(self.temporary.name) / "cache"
        with patch.object(stage.urllib.request, "urlopen", return_value=io.BytesIO(payload)):
            with self.assertRaisesRegex(ValueError, "archive digest mismatch"):
                stage.acquire(dict(source, sha256="0" * 64), cache)
        with patch.object(stage.urllib.request, "urlopen", return_value=io.BytesIO(payload)):
            cached = stage.acquire(source, cache)
        self.assertEqual(payload, cached.read_bytes())
        cached.write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "Cached host-tool archive digest mismatch"):
            stage.acquire(source, cache)

    # Windows refuses to move the staged directory while a scanner still holds an executable
    # in it open, as Windows Arm64 CI did once right after the native probe ran them.
    def test_staged_directory_move_waits_for_windows_to_release_it(self):
        refused = PermissionError(5, "Access is denied")
        with tempfile.TemporaryDirectory() as directory:
            source, target = Path(directory, "stage"), Path(directory, "output")
            with patch.object(stage.Path, "rename", side_effect=[refused, refused, None]) as rename, \
                    patch.object(stage.os, "name", "nt"), patch.object(stage.time, "sleep") as sleep:
                stage.rename_when_released(source, target)
            self.assertEqual(rename.call_count, 3)
            self.assertEqual([call.args[0] for call in sleep.call_args_list], [0.25, 0.5])

            with patch.object(stage.Path, "rename", side_effect=refused) as rename, \
                    patch.object(stage.os, "name", "nt"), patch.object(stage.time, "sleep") as sleep:
                with self.assertRaises(PermissionError):
                    stage.rename_when_released(source, target)
            self.assertEqual(rename.call_count, stage.RENAME_ATTEMPTS)
            self.assertEqual(sleep.call_count, stage.RENAME_ATTEMPTS - 1)
            self.assertEqual(max(call.args[0] for call in sleep.call_args_list), 8)

            with patch.object(stage.Path, "rename", side_effect=refused) as rename, \
                    patch.object(stage.os, "name", "posix"), patch.object(stage.time, "sleep") as sleep:
                with self.assertRaises(PermissionError):
                    stage.rename_when_released(source, target)
            self.assertEqual(rename.call_count, 1)
            sleep.assert_not_called()

    def test_download_retries_transient_http_failure_and_authenticates_github(self):
        payload = b"pinned input"
        source = {
            "url": "https://raw.githubusercontent.com/example/project/commit/LICENSE",
            "sha256": hashlib.sha256(payload).hexdigest(),
        }
        cache = Path(self.temporary.name) / "retry-cache"
        throttled = urllib.error.HTTPError(
            source["url"], 429, "rate limited", {"Retry-After": "0"}, None
        )
        self.addCleanup(throttled.close)
        requests = []

        def download(request, timeout):
            requests.append((request, timeout))
            if len(requests) == 1:
                raise throttled
            return io.BytesIO(payload)

        with (
            patch.dict(stage.os.environ, {"NETWASM_GITHUB_TOKEN": "test-token"}),
            patch.object(stage.urllib.request, "urlopen", side_effect=download),
            patch.object(stage.time, "sleep") as sleep,
        ):
            cached = stage.acquire(source, cache)

        self.assertEqual(payload, cached.read_bytes())
        self.assertEqual(2, len(requests))
        self.assertEqual("Bearer test-token", requests[0][0].get_header("Authorization"))
        sleep.assert_called_once_with(0.0)

    def test_download_waits_out_a_rate_limit_that_lasts_seven_attempts(self):
        payload = b"pinned input"
        source = {
            "url": "https://raw.githubusercontent.com/example/project/commit/LICENSE",
            "sha256": hashlib.sha256(payload).hexdigest(),
        }
        cache = Path(self.temporary.name) / "rate-limit-cache"
        attempts = []

        def download(request, timeout):
            attempts.append(request)
            if len(attempts) < stage.DOWNLOAD_ATTEMPTS:
                throttled = urllib.error.HTTPError(source["url"], 429, "rate limited", {}, None)
                self.addCleanup(throttled.close)
                raise throttled
            return io.BytesIO(payload)

        with (
            patch.object(stage.urllib.request, "urlopen", side_effect=download),
            patch.object(stage.time, "sleep") as sleep,
        ):
            cached = stage.acquire(source, cache)

        self.assertEqual(payload, cached.read_bytes())
        self.assertEqual(8, len(attempts))
        self.assertEqual(
            [1.0, 2.0, 4.0, 8.0, 16.0, 32.0, 60.0], [call.args[0] for call in sleep.call_args_list]
        )

    def test_retry_after_is_honored_up_to_a_minute(self):
        def throttled(retry_after):
            error = urllib.error.HTTPError(
                "https://example.invalid/", 429, "rate limited", {"Retry-After": retry_after}, None
            )
            self.addCleanup(error.close)
            return error

        self.assertEqual(45.0, stage.retry_delay(throttled("45"), 0))
        self.assertEqual(60.0, stage.retry_delay(throttled("600"), 0))
        self.assertEqual(4.0, stage.retry_delay(throttled("soon"), 2))

    def test_download_failure_removes_closed_partial_file(self):
        source = {
            "url": "https://example.invalid/missing.zip",
            "sha256": "0" * 64,
        }
        cache = Path(self.temporary.name) / "failure-cache"
        missing = urllib.error.HTTPError(source["url"], 404, "missing", {}, None)
        self.addCleanup(missing.close)

        with patch.object(stage.urllib.request, "urlopen", side_effect=missing):
            with self.assertRaises(urllib.error.HTTPError):
                stage.acquire(source, cache)

        self.assertEqual([], list(cache.iterdir()))

    def test_windows_arm64_release_binds_native_output_source_and_license(self):
        pins = copy.deepcopy(self.pins)
        license_bytes = b"pinned upstream LLVM license"
        notice_files = {
            "LLVM-LICENSE.txt": ("llvm", license_bytes),
            "LLD-LICENSE.txt": ("lld", b"pinned upstream LLD license"),
            "LLVM-BLAKE3-LICENSE": ("blake3", b"pinned bundled BLAKE3 license"),
            "LLVM-ThirdParty-NOTICES.txt": ("llvmThirdPartyNoticeSha256", b"pinned bundled notices"),
        }
        for _, (role, data) in notice_files.items():
            source = pins["hostArtifacts"]["licenseSources"]
            if role == "llvmThirdPartyNoticeSha256":
                source[role] = hashlib.sha256(data).hexdigest()
            else:
                source[role]["sha256"] = hashlib.sha256(data).hexdigest()
        binary = bytearray(128)
        binary[:2] = b"MZ"
        binary[0x3c:0x40] = (0x40).to_bytes(4, "little")
        binary[0x40:0x44] = b"PE\0\0"
        binary[0x44:0x46] = (0xAA64).to_bytes(2, "little")
        archive_path = Path(self.temporary.name) / "lld-release.zip"
        receipt = {
            "schemaVersion": 1,
            "hostRid": "win-arm64",
            "sourceCommit": pins["hostArtifacts"]["hosts"]["win-arm64"]["lldRelease"]["builderCommit"],
            "llvmCommit": pins["llvmLld"]["commit"],
            "sourceArchiveSha256": "b" * 64,
            "sourceTreeSha256": pins["hostArtifacts"]["hosts"]["win-arm64"]["llvmSource"]["treeSha256"],
            "outputSha256": hashlib.sha256(binary).hexdigest(),
            "outputSize": len(binary),
            "cmakeFlags": pins["hostArtifacts"]["winArm64LldCMakeFlags"],
            "compilerVersion": "19.50.1",
            "windowsSdkVersion": "10.0.26100.0",
            "cmakeVersion": "4.1.0",
            "ninjaVersion": "1.12.0",
        }

        def write_archive(license_payload=license_bytes):
            with zipfile.ZipFile(archive_path, "w") as archive:
                archive.writestr("wasm-ld.exe", binary)
                archive.writestr("build-receipt.json", json.dumps(receipt))
                for name, (_, data) in notice_files.items():
                    archive.writestr(name, license_payload if name == "LLVM-LICENSE.txt" else data)

        write_archive()
        payload, loaded = stage.published_windows_arm64_lld(archive_path, pins)
        self.assertEqual(bytes(binary), payload)
        self.assertEqual(receipt, loaded)

        binary[0x44:0x46] = (0x8664).to_bytes(2, "little")
        write_archive()
        with self.assertRaisesRegex(ValueError, "native Windows ARM64"):
            stage.published_windows_arm64_lld(archive_path, pins)

        binary[0x44:0x46] = (0xAA64).to_bytes(2, "little")
        receipt["sourceTreeSha256"] = "0" * 64
        write_archive()
        with self.assertRaisesRegex(ValueError, "pinned source"):
            stage.published_windows_arm64_lld(archive_path, pins)

        receipt["sourceTreeSha256"] = pins["hostArtifacts"]["hosts"]["win-arm64"]["llvmSource"]["treeSha256"]
        receipt["sourceCommit"] = "a" * 40
        write_archive()
        with self.assertRaisesRegex(ValueError, "pinned source"):
            stage.published_windows_arm64_lld(archive_path, pins)

        receipt["sourceCommit"] = pins["hostArtifacts"]["hosts"]["win-arm64"]["lldRelease"]["builderCommit"]
        write_archive(b"wrong license")
        with self.assertRaisesRegex(ValueError, "notice digest"):
            stage.published_windows_arm64_lld(archive_path, pins)

        with zipfile.ZipFile(archive_path, "w") as archive:
            archive.writestr("wasm-ld.exe", binary)
            archive.writestr("build-receipt.json", json.dumps(receipt))
        with self.assertRaisesRegex(ValueError, "inventory"):
            stage.published_windows_arm64_lld(archive_path, pins)

    def test_windows_arm64_package_accepts_pinned_tree_with_distinct_archive_hash(self):
        rid = "win-arm64"
        package_id = f"NetWasm.HostTools.{rid}"
        package = Path(self.temporary.name) / f"{package_id}.{self.VERSION}.nupkg"
        binary = bytearray(128)
        binary[:2] = b"MZ"
        binary[0x3c:0x40] = (0x40).to_bytes(4, "little")
        binary[0x40:0x44] = b"PE\0\0"
        binary[0x44:0x46] = (0xAA64).to_bytes(2, "little")
        roles = {role: f"tools/bin/{role}.exe" for role in verify.ROLES}
        payload = {
            "LICENSE.txt": b"combined",
            "README.md": b"readme",
            "licenses/Node-LICENSE": b"node notice",
            "licenses/LLVM-LICENSE.txt": b"llvm notice",
            "licenses/LLD-LICENSE.txt": b"lld notice",
            "licenses/LLVM-BLAKE3-LICENSE": b"blake3 notice",
            "licenses/LLVM-ThirdParty-NOTICES.txt": b"embedded notices",
            "licenses/Binaryen-LICENSE": b"binaryen notice",
            **{notice: b"wasm-tools notice" for notice in verify.WASM_TOOLS_NOTICES},
            **{packaged: (ROOT / source).read_bytes() for packaged, source in verify.COMPILER_NOTICES.items()},
            **{path: bytes(binary) for path in roles.values()},
        }
        artifacts = self.pins["hostArtifacts"]
        receipt = {
            "schemaVersion": 1,
            "hostRid": rid,
            "sourceCommit": artifacts["hosts"][rid]["lldRelease"]["builderCommit"],
            "llvmCommit": self.pins["llvmLld"]["commit"],
            "sourceArchiveSha256": "b" * 64,
            "sourceTreeSha256": artifacts["hosts"][rid]["llvmSource"]["treeSha256"],
            "outputSha256": hashlib.sha256(binary).hexdigest(),
            "outputSize": len(binary),
            "cmakeFlags": artifacts["winArm64LldCMakeFlags"],
            "compilerVersion": "19.50.1",
            "windowsSdkVersion": "10.0.26100.0",
            "cmakeVersion": "4.1.0",
            "ninjaVersion": "1.12.0",
        }
        manifest = {
            "schemaVersion": 1,
            "packageId": package_id,
            "packageVersion": self.VERSION,
            "hostRid": rid,
            "sourceCommit": "a" * 40,
            "upstream": {
                "emscripten": self.pins["emscripten"],
                "emsdkReleaseCommit": artifacts["emsdkReleaseCommit"],
                "lldOrigin": "pinned-native-tools-release",
                "llvmLld": self.pins["llvmLld"],
                "binaryen": self.pins["binaryen"],
                "node": self.pins["node"],
                "wasmTools": self.pins["wasmTools"],
                "archives": [
                    {"role": role, **artifacts["hosts"][rid][role]}
                    for role in ("llvmSource", "lldRelease", "binaryen", "node", "wasmTools")
                ],
                "lldBuild": receipt,
            },
            "roles": roles,
            "files": [
                {"path": name, "size": len(data),
                 "sha256": hashlib.sha256(data).hexdigest()}
                for name, data in sorted(payload.items())
            ],
        }
        with zipfile.ZipFile(package, "w") as archive:
            metadata = {
                "[Content_Types].xml": b"",
                "_rels/.rels": b"",
                "package/services/metadata/core-properties/core-properties.psmdcp": b"",
                f"{package_id}.nuspec": (
                    f'<package><metadata><id>{package_id}</id>'
                    f'<version>{self.VERSION}</version>'
                    '<repository type="git" url="https://github.com/zion-sati/netwasm" '
                    f'commit="{"a" * 40}"/></metadata></package>'
                ).encode(),
                "tools/host-tools-manifest.json": json.dumps(manifest).encode(),
                "icon.png": ICON.read_bytes(),
            }
            for name, data in sorted((payload | metadata).items()):
                entry = zipfile.ZipInfo(name)
                entry.create_system = 3
                entry.external_attr = (stat.S_IFREG | 0o644) << 16
                archive.writestr(entry, data)
        self.assertEqual(package_id, verify.inspect(package, rid, self.VERSION)["packageId"])


if __name__ == "__main__":
    unittest.main()
