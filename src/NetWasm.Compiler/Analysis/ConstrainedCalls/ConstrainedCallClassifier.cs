// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal sealed class ConstrainedCallClassifier(
    ITypeDefinitionResolver typeDefinitions,
    IConstrainedReceiverIntrinsicChecker receivers) : IConstrainedCallClassifier
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IConstrainedReceiverIntrinsicChecker _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));

    public ConstrainedCallKind Classify(ResolvedConstrainedCall call)
    {
        var concreteType = call.Site.ConcreteType;
        var implementation = call.Site.Implementation;
        // A value type that does not implement the method, so that a default
        // interface method runs, calls it virtually on a box of its value
        // (ECMA-335 III.2.1), which dispatch binds to the most specific
        // default; what the method does to the box leaves the caller's value
        // as it was.
        if (concreteType.IsValueType && !implementation.IsStatic && call.DirectOperation == CilOperation.Call &&
            _typeDefinitions.ResolveTypeIdentity(call.Target.DeclaringType).IsInterface)
        {
            return ConstrainedCallKind.DefaultInterfaceBox;
        }
        // A value type whose method a reference type implements (System.Enum's methods for an enum, such as its
        // explicit ISpanFormattable.TryFormat and IConvertible members) takes the call on a box of its value, as
        // the prefix does (ECMA-335 III.2.1): that method's this is an object. The box's type is exact, so the
        // call is direct. Only the intrinsics whose emitters read the value at the prefix's managed pointer keep
        // the prefix.
        if (concreteType.IsValueType && !implementation.IsStatic && call.DirectOperation == CilOperation.Call &&
            implementation.DeclaringType != concreteType.Key &&
            !_typeDefinitions.ResolveTypeIdentity(call.Target.DeclaringType).IsValueType &&
            !_receivers.Check(implementation))
        {
            return ConstrainedCallKind.ReferenceImplementationBox;
        }
        return ConstrainedCallKind.Direct;
    }
}
