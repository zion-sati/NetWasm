// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

// What is known of the reference in a stack slot: its static type where the body names one, whether it is null, and for an
// array whether its elements' static type is their actual one. The default says nothing.
public readonly record struct StackSlot(CliTypeIdentity? Type, bool IsExactArray = false)
{
    public static readonly StackSlot Null = new() { IsNull = true };

    public bool IsNull { get; private init; }

    // What is known of a slot that holds either value. Null fits every type, and a store into a null array throws first.
    public StackSlot Meet(StackSlot other) =>
        IsNull || this == other ? other
        : other.IsNull ? this
        : Type is not null && Type.Equals(other.Type) ? new(Type)
        : default;
}
