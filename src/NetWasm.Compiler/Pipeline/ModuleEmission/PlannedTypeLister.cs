// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

// An enum named from another assembly carries no underlying type, one named from its own does, and the two are equal: a list the
// analysis fills on several threads holds whichever came first. So each enum of a listed type, itself or a part, gets the
// underlying type of its definition.
internal sealed class PlannedTypeLister : IPlannedTypeLister
{
    public ImmutableArray<CliTypeIdentity> List(IEnumerable<CliTypeIdentity> types, ITypeDefinitionResolver definitions)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(definitions);
        return [.. types.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal).Select(type => Settle(type, definitions))];
    }

    private static CliTypeIdentity Settle(CliTypeIdentity type, ITypeDefinitionResolver definitions)
    {
        var settled = type.Shape switch
        {
            CliTypeShape.GenericInstantiation => CliTypeIdentity.GenericInstantiation(type.ElementType!,
                [.. type.TypeArguments.Select(argument => Settle(argument, definitions))]),
            CliTypeShape.SzArray => CliTypeIdentity.SzArray(Settle(type.ElementType!, definitions)),
            CliTypeShape.Array => CliTypeIdentity.Array(Settle(type.ElementType!, definitions), type.ArrayRank),
            _ => type,
        };
        return StackStorageTypes.Of(type, definitions) is { } storage ? settled.WithStackStorageType(storage) : settled;
    }
}
