// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Toolchain.Resolution;

internal interface IJavaScriptClosureIntegrityVerifier
{
    // Rejects a packaged JavaScript closure that is not exactly what its manifest lists, apart from the closure's own
    // metadata files and the two a caller may allow.
    void Verify(
        string packageRoot,
        string manifestRelativePath,
        bool allowBundleCommand,
        bool allowJcoPatchProvenance);
}
