// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface INewObjectLocalFinder
{
    // The locals that hold new objects of one class and nothing else once they are stored to, with the class.
    IReadOnlyDictionary<int, CliTypeIdentity> Find(CilMethodBody body);
}
