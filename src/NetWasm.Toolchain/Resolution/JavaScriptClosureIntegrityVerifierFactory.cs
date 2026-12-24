// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Toolchain.Resolution;

internal static class JavaScriptClosureIntegrityVerifierFactory
{
    public static IJavaScriptClosureIntegrityVerifier Create()
    {
        var containment = new PhysicalContainmentChecker();
        return new JavaScriptClosureIntegrityVerifier(
            new JavaScriptClosureManifestReader(),
            containment,
            new JavaScriptClosureEntryVerifier(containment),
            new JavaScriptClosureFileLister());
    }
}
