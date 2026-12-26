// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// A store through a reference that is no followed object cannot reach one. The value it stores can, from then on, be reached
// through that object. A field that may overlap another takes what is known of the whole object with it.
internal sealed class FreshFieldWriter(
    IAccessedFieldReader fields,
    IReplaceableFieldClassifier followed,
    IFreshFieldValueReader values,
    IFreshObjectDropper dropper) : IFreshFieldWriter
{
    internal const int MaximumFields = 64;

    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IReplaceableFieldClassifier _followed = followed ?? throw new ArgumentNullException(nameof(followed));
    private readonly IFreshFieldValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IFreshObjectDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));

    public FreshObjectState Write(FreshObjectMethod method, FreshObjectState state, CilInstruction store)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(store);
        state = state with { Stack = state.Stack.Pop(out var value).Pop(out var receiver) };
        if (receiver is not FreshValue.Object { Site: var site }) return _dropper.Drop(state, value);
        var field = _fields.Read(store);
        var known = state.Objects[site];
        if (!_followed.Classify(field) || known.Count >= MaximumFields && !known.ContainsKey(field.Field))
        {
            return _dropper.Drop(_dropper.Drop(state, receiver), value);
        }
        var kept = _values.Read(method.Body, field.Type, value);
        if (kept is null) state = _dropper.Drop(state, value);
        // The value may have been the object itself.
        return state.Objects.TryGetValue(site, out known)
            ? state with { Objects = state.Objects.SetItem(site, known.SetItem(field.Field, kept)) }
            : state;
    }
}
