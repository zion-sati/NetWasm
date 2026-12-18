// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

// What an UnsafeAccessorTypeAttribute name resolves against: the accessor's assembly, and the generic parameters of
// its class and of itself, which "!N" and "!!N" name and whose constraints a constructed name's arguments may meet.
internal sealed record UnsafeAccessorTypeNameScope(AssemblyIdentity Assembly)
{
    public int TypeArity { get; init; }
    public int MethodArity { get; init; }
    public MethodDefinitionModel? Accessor { get; init; }

    public static UnsafeAccessorTypeNameScope Of(MethodInstanceModel accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        return new(accessor.Definition.Key.Assembly)
        {
            TypeArity = accessor.DeclaringType.TypeArguments.Length,
            MethodArity = accessor.Definition.GenericArity,
            Accessor = accessor.Definition,
        };
    }
}
