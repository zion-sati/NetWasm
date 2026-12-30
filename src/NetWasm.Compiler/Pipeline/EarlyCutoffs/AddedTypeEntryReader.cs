// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// As RuntimeTypeTableBuilder describes the type in a full compile.
/// </summary>
internal sealed class AddedTypeEntryReader : IAddedTypeEntryReader
{
    public CutoffFinding<RuntimeTypeTableEntry> Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(numbers);
        var (assembly, declaring) = (numbers.Assemblies.IndexOf(type.Definition.Key.Assembly) + 1, 0);
        // A program that asks for no type's assembly has none, and then every type is of none.
        if (assembly == 0 && !numbers.Assemblies.IsEmpty) return Blocked($"the program has no type of {type.Definition.Key.Assembly.Name}");
        if (facts.Reads.DeclaringTypes && type.DeclaringType is { } outer)
        {
            if (!numbers.Types.TryGetValue(outer.CanonicalName, out var number)) return Blocked($"the program does not have {outer}, which {type.Identity} is nested in");
            declaring = number.TypeId;
        }
        var generic = type.Identity.Shape == CliTypeShape.GenericInstantiation;
        ImmutableArray<CliTypeIdentity> asked = generic
            ? [.. facts.Reads.GenericArguments ? type.Identity.TypeArguments : [], .. facts.Reads.GenericDefinitions ? [type.Identity.ElementType!] : Array.Empty<CliTypeIdentity>()]
            : [];
        if (asked.FirstOrDefault(part => !numbers.Types.ContainsKey(part.CanonicalName)) is { } unknown)
            return Blocked($"the program does not have {unknown}, which it can ask {type.Identity} for");
        // As the full compile's builder has it, an interface has the flag also where the program asks for no other.
        var flags = facts.Types ? RuntimeTypeFactsEncoding.Word(type.Identity, type.Definition) : 0;
        return new RuntimeTypeTableEntry(type.Layout.TypeId.Value,
            type.Definition.IsInterface ? flags | (uint)RuntimeTypeFactsFlags.Interface : flags,
            type.Layout.Size, type.Layout.ReferenceOffsets, type.BaseTypeId, type.AssignableTypeIds)
        {
            Value = type.Value,
            RelatedTypeId = declaring,
            GenericArgumentTypeIds = generic && facts.Reads.GenericArguments ? [.. type.Identity.TypeArguments.Select(Number)] : [],
            GenericDefinitionTypeId = generic && facts.Reads.GenericDefinitions ? Number(type.Identity.ElementType!) : 0,
            AssemblyIndex = assembly,
            ImplementedInterfaceTypeIds = type.ImplementedInterfaceTypeIds,
            TypeAttributes = facts.Attributes ? type.Definition.Attributes : 0,
        };

        int Number(CliTypeIdentity part) => numbers.Types[part.CanonicalName].TypeId;
    }

    private static CutoffFinding<RuntimeTypeTableEntry> Blocked(string obstacle) => CutoffFinding<RuntimeTypeTableEntry>.Blocked(obstacle);
}
