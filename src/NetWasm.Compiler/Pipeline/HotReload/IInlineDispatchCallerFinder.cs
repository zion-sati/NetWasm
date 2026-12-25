// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IInlineDispatchCallerFinder
{
    // The names of the methods that hold, or that an edit may have hold, a dispatch over the program's types in their own code.
    IReadOnlySet<string> Find(ReachableProgram program);
}
