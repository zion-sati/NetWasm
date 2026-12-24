// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal interface ISuffixBranchChecker
{
    // Whether any instruction of the body branches to an instruction of the suffix.
    bool IsBranchedInto(CilMethodBody body, ImmutableArray<CilInstruction> suffix);
}
