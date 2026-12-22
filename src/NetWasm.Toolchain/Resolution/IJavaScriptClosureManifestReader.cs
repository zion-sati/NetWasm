// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Toolchain.Manifest;

namespace NetWasm.Toolchain.Resolution;

internal interface IJavaScriptClosureManifestReader
{
    // A closure's integrity manifest: of the supported schema, with at least one file.
    JcoClosureIntegrityManifest Read(string path);
}
