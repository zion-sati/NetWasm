// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal interface IInterfaceMapReader
{
    // Every interface the type has, once: its base type's first, then the ones it adds, each before those it derives from.
    ImmutableArray<CliTypeIdentity> Read(CliTypeIdentity type);
}
