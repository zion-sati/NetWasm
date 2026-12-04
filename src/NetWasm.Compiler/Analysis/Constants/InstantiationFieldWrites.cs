// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The fields reachable code may write, told apart by the generic instantiation a store names. A field of a closed
// instantiation (List<int>._size) is written only by stores naming that instantiation: each instantiation's code is
// decoded for it, and an object of one instantiation is never accessed as another. Every other write (a field of a
// non-generic type, a store through a type that still names a generic parameter, a host or reflection root, which name
// definitions) writes the field in every instantiation.
internal sealed record InstantiationFieldWrites(
    ImmutableHashSet<EntityKey> Everywhere,
    ImmutableHashSet<EntityKey> SomeInstantiation,
    ImmutableHashSet<string> Instantiations)
{
    // Whether the field an access names may hold something other than its default. An access naming no closed
    // instantiation may reach any of them.
    public bool Writes(EntityKey definition, CilOperand operand) =>
        Everywhere.Contains(definition) || (Instantiation(operand) is { } instance
            ? Instantiations.Contains(instance.CanonicalName)
            : SomeInstantiation.Contains(definition));

    public static FieldInstanceModel? Instantiation(CilOperand operand) =>
        operand is CilOperand.FieldInstance { Value: { IsConstructed: true } instance } &&
        !instance.DeclaringType.ContainsGenericParameters
            ? instance
            : null;
}
