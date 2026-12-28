// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class TypeRegistrationPlanner(IRuntimeImportResolver runtimeImports) : ITypeRegistrationPlanner
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public ImmutableArray<PatchStartCall> Plan(int typeTable, ImmutableArray<TypeObjectRun> objects, RuntimeImportSelection imports) =>
    [
        new(_runtimeImports.Resolve(RuntimeImportSymbol.ExtendTypes, imports), [new(typeTable, IsAddress: true)]),
        .. objects.Select(run => new PatchStartCall(_runtimeImports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, imports),
            [new(run.Address, IsAddress: true), new(run.Count), new(run.Size)])),
    ];
}
