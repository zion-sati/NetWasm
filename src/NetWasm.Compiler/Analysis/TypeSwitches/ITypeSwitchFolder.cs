// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchFolder
{
    // Answers false, in the bodies the finished closure holds, each comparison with a type whose Type object the program
    // cannot make, and erases the code its equal edge guarded; the types it folded.
    ImmutableArray<CliTypeIdentity> Fold(TypeSwitchFoldRequest request);
}
