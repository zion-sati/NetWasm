// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBoxDescriber
{
    // Names a box of a value of this type, and how the program may do without it.
    string Describe(CliTypeIdentity type, ProgramReachability program);
}
