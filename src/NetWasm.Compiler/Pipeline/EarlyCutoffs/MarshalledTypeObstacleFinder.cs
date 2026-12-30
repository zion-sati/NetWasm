// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Marshal.SizeOf and its like tell a type that has no size for native code from one they know nothing about. A full compile describes
// every type that code names for them (StructMarshallingRootContributor), a class of the usual layout too, an edit none.
internal sealed class MarshalledTypeObstacleFinder(IStructMarshallingTypeFinderFactory structures) : IMarshalledTypeObstacleFinder
{
    private readonly IStructMarshallingTypeFinderFactory _structures = structures ?? throw new ArgumentNullException(nameof(structures));

    public string? Find(EditedMethods analyzed, KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        if (!kept.Plans.Program.TypeCases.Any(static cases => cases.Reason == UnitTypeCaseReason.StructMarshalling)) return null;
        var named = analyzed.Methods.SelectMany(static method => method.Instructions.RuntimeTypes).Distinct().ToArray();
        var described = kept.Plans.Numbers.StaticData;
        return _structures.Create(metadata.TypeDefinitions).Find(new(new(MarshalStructures: true), [], named, [], []))
            .FirstOrDefault(type => !described.ContainsKey(new(StaticDataKind.StructMarshalling, type.CanonicalName))) is { } type
            ? $"Marshal's structure members can be passed {type}, which the program does not describe for native code"
            : null;
    }
}
