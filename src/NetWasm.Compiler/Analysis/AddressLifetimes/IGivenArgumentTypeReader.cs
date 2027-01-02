// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IGivenArgumentTypeReader
{
    // The types of the arguments a call of the method pushes, in order: a constructor's new object is none of them.
    ImmutableArray<CliTypeIdentity> Read(AddressedCallee callee);
}
