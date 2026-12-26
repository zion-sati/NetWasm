// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface IKeptFoldVerifier
{
    // Keeps the folds of the bodies a reduction rewrote since the last build from a body that build folded, and records
    // a contradiction once the program can make the type of a fold it keeps.
    void Verify(
        TypeSwitchLedger switches,
        ImmutableDictionary<string, CilMethodBody>? rewrittenBodies,
        IReadOnlyDictionary<string, ImmutableArray<CliTypeIdentity>> lastFolds);
}
