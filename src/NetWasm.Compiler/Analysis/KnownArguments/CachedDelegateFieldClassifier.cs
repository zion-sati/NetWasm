// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICachedDelegateFieldClassifier
{
    // Whether every write of the field stores a new delegate the constructor makes over ldftn of the method, so a value
    // read from it is null or such a delegate. In a field of an object the delegate is made over that object. The field is
    // the operand that names it, since each instantiation of a generic type has a field of its own.
    bool HoldsOnly(CilOperand field, MethodInstanceModel constructor, MethodInstanceModel method);
}

// A write is kept in the terms of the field's type, and is asked about with the arguments of the field a reader names.
internal sealed class CachedDelegateFieldClassifier(ICachedDelegateNestReader nests) : ICachedDelegateFieldClassifier
{
    private readonly ICachedDelegateNestReader _nests = nests ?? throw new ArgumentNullException(nameof(nests));

    public bool HoldsOnly(CilOperand field, MethodInstanceModel constructor, MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(constructor);
        ArgumentNullException.ThrowIfNull(method);
        var definition = CilOperands.FieldKey(field);
        return !IsOpen(constructor) && !IsOpen(method) &&
            _nests.Read(definition) is { } nest &&
            nest.Stores.TryGetValue(definition, out var store) &&
            store is not null && store.With(CachedDelegateFieldOwner.Arguments(field), []).IsSameAs(new(constructor, method));
    }

    private static bool IsOpen(MethodInstanceModel method) =>
        method.DeclaringType.ContainsGenericParameters || method.MethodArguments.Any(static type => type.ContainsGenericParameters);
}
