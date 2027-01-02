// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IIterationValuesFactory
{
    // For one method, with the index each of its instructions' offsets has.
    IIterationValues Create(CilMethodBody method, IReadOnlyDictionary<int, int> indices);
}
