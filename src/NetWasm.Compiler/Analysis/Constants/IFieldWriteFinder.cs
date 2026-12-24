// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IFieldWriteFinder
{
    // The indexes of the body's instructions that write a field, in order.
    IReadOnlyList<int> Find(CilMethodBody body);
}
