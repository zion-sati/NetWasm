// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Wit.Bindings.Cancellation;

public sealed class WitSentHandleFinder : IWitSentHandleFinder
{
    public bool Finds(CanonicalAbiType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Kind is CanonicalAbiTypeKind.OwnedResource or CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future ||
            Parts(type).Any(Finds);
    }

    private static IEnumerable<CanonicalAbiType> Parts(CanonicalAbiType type) =>
        type.Fields.Select(static field => field.Type)
            .Concat(type.Cases.Select(static @case => @case.Type).OfType<CanonicalAbiType>())
            .Concat(new[] { type.ElementType, type.SuccessType, type.ErrorType }.OfType<CanonicalAbiType>());
}
