// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Types;

// The type whose initialization a static field access checks: each
// instantiation of a generic type initializes on its own.
public sealed record StaticFieldOwner(EntityKey Type, CliTypeIdentity? Instantiation)
{
    public bool Initializes(StaticFieldOwner other) =>
        Type == other.Type &&
        (Instantiation?.Shape != CliTypeShape.GenericInstantiation &&
            other.Instantiation?.Shape != CliTypeShape.GenericInstantiation ||
            Instantiation is not null && Instantiation.Equals(other.Instantiation));

    // What Initializes compares, as a key: two owners initialize each other exactly when their keys are equal.
    public (EntityKey Type, CliTypeIdentity? Instantiation) InitializationKey =>
        (Type, Instantiation?.Shape == CliTypeShape.GenericInstantiation ? Instantiation : null);
}
