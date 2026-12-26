// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Suspensions;

internal interface ISuspensionPointReader
{
    // Where a call of the method can wait and go on later, in the order of the code; none where it always runs to its end.
    ImmutableArray<SuspensionPoint> Read(CilMethodBody body, IFieldRepository fields);
}
