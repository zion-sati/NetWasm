// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;

internal interface IAcceptedArgumentTypeFinder
{
    // The parameter's own storage is first.
    ImmutableArray<AcceptedArgumentType> Find(CliTypeIdentity parameter);
}
