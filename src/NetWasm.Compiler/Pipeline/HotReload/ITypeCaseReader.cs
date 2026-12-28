// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ITypeCaseReader
{
    // The program's methods whose code has cases for types, by what the cases are for.
    ImmutableArray<UnitTypeCases> Read(IEnumerable<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, IRuntimeIntrinsicRegistry intrinsics);
}
