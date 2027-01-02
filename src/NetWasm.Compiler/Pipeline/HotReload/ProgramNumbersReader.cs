// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

// What a program lost keeps its number, since code that still runs may name it.
internal sealed class ProgramNumbersReader : IProgramNumbersReader
{
    public ProgramNumbers Read(WasmModuleEmissionResult placed, ManagedLayoutSnapshot layouts, ProgramNumbers given)
    {
        ArgumentNullException.ThrowIfNull(placed);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(given);
        if (placed.Parts is not { } parts) return ProgramNumbers.None;
        var data = layouts.StaticData;
        return new()
        {
            Types = given.Types.SetItems(layouts.TypeNumbers),
            StaticData = given.StaticData.SetItems(data.Placements).SetItems(parts.Placements),
            NextAddress = parts.NextAddress,
            StringLiterals = new(data.StringLiteralsStart, data.StringLiteralsEnd - data.StringLiteralsStart),
            EndAddress = placed.StaticDataEnd,
            Functions = parts.Functions,
            NextFunction = placed.FunctionCount,
            EndFunction = given.EndFunction ?? placed.FunctionCount + PatchReserve.HotReload.Functions,
            TypeCapacity = data.TypeCapacity,
            StaticRootCapacity = data.StaticRootCapacity,
            StaticRoots = data.StaticRootAddresses,
            Filters = given.Filters.SetItems(parts.Filters),
            Assemblies = data.RuntimeAssemblies,
            StackTraces = parts.StackTraces,
            Rooms = given.Rooms,
        };
    }
}
