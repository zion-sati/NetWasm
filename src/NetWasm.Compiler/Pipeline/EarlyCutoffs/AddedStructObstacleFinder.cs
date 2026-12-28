// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// An object that is a struct is compared and hashed by the dispatch functions of Object, which have a case for each struct. A
/// case calls the methods of the struct's fields, which the program may not have, so only a full compile writes one. Whoever
/// has a struct's Type can make an object of it too. The code that boxes is often not the edited method but a generic one it
/// calls with the struct (a comparer, an interpolated string): the edit brings that one's instantiation, which is asked here
/// as every method it writes.
/// </summary>
internal sealed class AddedStructObstacleFinder : IAddedStructObstacleFinder
{
    public string? Find(EditedMethods analyzed, UnitProgramFacts program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        if (program.AppendedTypes.IsEmpty) return null;
        foreach (var method in analyzed.Methods)
        {
            var facts = method.Instructions;
            var made = facts.AllocatedTypes.Concat(facts.TypeObjects).SelectMany(Named).FirstOrDefault(IsAddedStruct);
            if (made is not null) return $"{method.Method.CanonicalName} can make an object of {Name(made)}, a struct that an edit added";
            var compared = facts.CallSites.Where(site => ComparesFields(site.Target)).Select(static site => site.ConstrainedType).OfType<CliTypeIdentity>()
                .SelectMany(Named).FirstOrDefault(IsAddedStruct);
            if (compared is not null) return $"{method.Method.CanonicalName} compares the fields of {Name(compared)}, a struct that an edit added";
        }
        return null;

        bool IsAddedStruct(CliTypeIdentity type) => type is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
            program.AppendedTypes.Contains(metadata.TypeDefinitions.ResolveTypeIdentity(type).Key);

        string Name(CliTypeIdentity type) => metadata.TypeDefinitions.ResolveTypeIdentity(type).FullName;

        bool ComparesFields(MethodInstanceModel target) => metadata.Intrinsics.TryGetIntrinsic(target.Definition.Key, out var intrinsic) &&
            RuntimeIntrinsicKinds.DependsOnReceiverType(intrinsic);
    }

    // The type and those it is built from: an array or a nullable of a struct can make an object of the struct.
    private static IEnumerable<CliTypeIdentity> Named(CliTypeIdentity type) => type.Components.SelectMany(Named).Prepend(type);
}
