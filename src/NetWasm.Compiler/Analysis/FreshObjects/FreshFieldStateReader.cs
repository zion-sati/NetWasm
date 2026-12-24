// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal sealed class FreshFieldStateReader(
    IAccessedFieldReader fields,
    IReplaceableFieldClassifier followed,
    IFreshFieldDefaultReader defaults) : IFreshFieldStateReader
{
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IReplaceableFieldClassifier _followed = followed ?? throw new ArgumentNullException(nameof(followed));
    private readonly IFreshFieldDefaultReader _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));

    public FreshValue? Read(FreshObjectState state, CilInstruction load)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(load);
        state.Stack.Pop(out var receiver);
        if (receiver is not FreshValue.Object { Site: var site }) return null;
        var field = _fields.Read(load);
        return !_followed.Classify(field) ? null
            : state.Objects[site].TryGetValue(field.Field, out var held) ? held
            : _defaults.Read(field.Type);
    }
}
