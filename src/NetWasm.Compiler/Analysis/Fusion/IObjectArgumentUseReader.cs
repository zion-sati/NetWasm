// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectArgumentUseReader
{
    // Every use the body makes of the object in the argument, or default where one of them is unknown.
    ImmutableArray<ObjectArgumentUse> Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType);
}
