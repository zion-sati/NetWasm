// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IEditDependentMethodFinder
{
    // The names of methods whose own code follows from what the program has, so that an edit elsewhere may change it.
    IReadOnlySet<string> Find(ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics);
}
