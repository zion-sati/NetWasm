// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBarebonesConstructReader
{
    // What the program's body does that a barebones program may not.
    IEnumerable<BarebonesConstruct> Read(CilMethodBody body, ProgramReachability program, CompilerOptions options);
}
