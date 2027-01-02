// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class HeldCodeReader(IHeldMethodReader held) : IHeldCodeReader
{
    private readonly IHeldMethodReader _held = held ?? throw new ArgumentNullException(nameof(held));

    public CutoffFinding<WrittenMethod[]> Read(IEnumerable<UnitTypeCases> cases, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(program);
        var methods = new List<WrittenMethod>();
        // Nobody calls code that an edit took away, and there is nothing left to compile it from.
        foreach (var method in cases.SelectMany(static held => held.Methods).Where(method => program.Assemblies.Any(assembly =>
            assembly.Identity == method.Definition.Assembly && assembly.Methods.ContainsKey(method.Definition.MetadataToken))).DistinctBy(static method => (method.Definition, Convert.ToHexString(method.Encoding))))
        {
            // One that is no instantiation is its definition.
            if (method.Encoding.Length == 0) methods.Add(new(method.Definition));
            else if (_held.Read(method, removed, program, metadata).Holds(out var instance, out var unread)) methods.Add(new(method.Definition, instance));
            else return CutoffFinding<WrittenMethod[]>.Blocked(unread);
        }

        return methods.ToArray();
    }
}
