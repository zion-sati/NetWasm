// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IBranchEntryCounter
{
    // How many ways control enters each offset of the body that something other than the instruction before it can
    // reach: each branch to it, and an exception region's boundary or filter start twice, so that no chain of
    // instructions may contain one.
    IReadOnlyDictionary<int, int> Count(CilMethodBody body);
}
