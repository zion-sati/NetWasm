// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A hot-reload build has a Type object for every type from the start, also for one that no code names in a typeof. The last compile
/// holds only what its code asked for, and the numbers of the running program have the rest.
/// </summary>
internal sealed class HeldTypeObjectFinder : IHeldTypeObjectFinder
{
    public ImmutableDictionary<string, ProgramNumber> Find(EditedMethods analyzed, ProgramNumbers numbers, UnitAnswers last)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(last);
        var found = ImmutableDictionary.CreateBuilder<string, ProgramNumber>(StringComparer.Ordinal);
        foreach (var name in analyzed.Methods.SelectMany(static method => method.Instructions.RuntimeTypes).Select(static type => type.CanonicalName).Distinct(StringComparer.Ordinal))
        {
            if (!last.Holds(UnitQueryKind.TypeObjectAddress, name) && numbers.StaticData.TryGetValue(new(StaticDataKind.TypeObject, name), out var place))
                found.Add(name, new(ProgramNumberKind.TypeObject, place.Address));
        }
        return found.ToImmutable();
    }
}
