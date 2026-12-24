// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// Where paths meet with different types in one slot (C#'s `flag ? null : box`, `flag ? aByte : 0` or
// `flag ? Color.Red : color` under an await), it takes what both are: two references are objects, two numbers of one stack
// type (primitives or enums) that stack type; anything else is unknown.
internal sealed class StackTypeJoiner : IStackTypeJoiner
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    public CliTypeIdentity? Join(CliTypeIdentity? left, CliTypeIdentity? right)
    {
        if (Equals(left, right)) return left;
        if (left is null || right is null) return null;
        if (IsReference(left) && IsReference(right)) return Object;
        // Two numbers of one stack type: primitives, or an enum (which has its underlying type's) and a primitive.
        return left.StackKind == right.StackKind && left.Shape != CliTypeShape.ManagedByReference &&
            left.StackKind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt
            ? CliTypeIdentity.FromStackKind(left.StackKind)
            : null;
    }

    // A class, interface, array or string: what sits on the reference stack. A value type, a pointer or a by-reference
    // type has another stack kind, and a generic parameter that may be a value type an unknown one.
    private static bool IsReference(CliTypeIdentity type) => type.StackKind == CliValueKind.ManagedReference;
}
