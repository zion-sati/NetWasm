// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Toolchain.Resolution;

public sealed class JcoClosureIntegrityVerifier : IJcoClosureIntegrityVerifier
{
    private readonly IJavaScriptClosureIntegrityVerifier _closures;

    public JcoClosureIntegrityVerifier()
        : this(JavaScriptClosureIntegrityVerifierFactory.Create())
    {
    }

    internal JcoClosureIntegrityVerifier(IJavaScriptClosureIntegrityVerifier closures) =>
        _closures = closures ?? throw new ArgumentNullException(nameof(closures));

    public void Verify(string packageRoot, string manifestRelativePath) =>
        _closures.Verify(
            packageRoot,
            manifestRelativePath,
            allowBundleCommand: false,
            allowJcoPatchProvenance: true);
}
