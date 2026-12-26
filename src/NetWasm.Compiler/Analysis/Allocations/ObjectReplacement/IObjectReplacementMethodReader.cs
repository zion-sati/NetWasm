// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectReplacementMethodReader
{
    // The facts of a body that the steps of replacing its objects share.
    ObjectReplacementMethod Read(CilMethodBody body, IReadOnlySet<int> entries);
}
