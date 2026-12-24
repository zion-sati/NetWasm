// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface INewObjectDescriber
{
    // The C# that makes an object of the class: a lambda, an iterator or a plain new.
    string Describe(CliTypeIdentity type, ProgramReachability program);
}
