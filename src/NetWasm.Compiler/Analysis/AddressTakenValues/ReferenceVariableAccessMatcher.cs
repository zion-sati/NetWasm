// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// A reference type's local or argument: initobj of a reference type through its address stores null, as ldnull and
// stind.ref would (ECMA-335, initobj), so it becomes the variable's store of null, as an enumerator's or an out
// parameter's clear to default leaves it once inlined; an ldobj or stobj of the variable's own type loads or stores its
// value, as a generic out parameter's `value = found` leaves it, and so do ldind.ref and stind.ref, which name object and are
// what C# writes for a ref or out parameter of any class. An access naming another class stays, so the value on the stack keeps
// the type the access names.
internal sealed class ReferenceVariableAccessMatcher : IAddressedVariableAccessMatcher
{
    private const string Object = "primitive:object";

    private static readonly WholeVariableAccess Clear = new((CilOperation.LoadNull, new CilOperand.None()));

    public ImmutableArray<CliValueKind> Kinds { get; } = [CliValueKind.ManagedReference];

    public WholeVariableAccess? Match(CilInstruction access, CliTypeIdentity variable)
    {
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(variable);
        return access switch
        {
            { Operation: CilOperation.InitializeObject, Operand: CilOperand.TypeIdentity { Value.StackKind: CliValueKind.ManagedReference } } =>
                Clear,
            { Operation: CilOperation.LoadObject or CilOperation.StoreObject, Operand: CilOperand.TypeIdentity { Value: var type } }
                when type.Equals(variable) || type.CanonicalName == Object => WholeVariableAccess.Value,
            _ => null,
        };
    }
}
