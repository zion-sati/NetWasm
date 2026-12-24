// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal interface IExposedSlotFinder
{
    // The arguments and locals whose address the body takes for more than a field read.
    IReadOnlySet<(bool IsArgument, int Index)> Find(CilMethodBody body);
}
