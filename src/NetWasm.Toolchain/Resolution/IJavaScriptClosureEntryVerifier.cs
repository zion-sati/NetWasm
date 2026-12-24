// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Toolchain.Manifest;

namespace NetWasm.Toolchain.Resolution;

internal interface IJavaScriptClosureEntryVerifier
{
    // The paths of a manifest's entries, once each names a different portable path in the closure and a regular file
    // there with the entry's digest.
    IReadOnlySet<string> Verify(string closureRoot, ImmutableArray<JcoClosureIntegrityEntry> entries);
}
