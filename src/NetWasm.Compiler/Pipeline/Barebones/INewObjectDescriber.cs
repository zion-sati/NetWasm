// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface INewObjectDescriber
{
    // What C# makes an object of this type for without a new in the source, or null where the source says new.
    string? Describe(CliTypeIdentity type, ProgramReachability program);
}
