// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// Only the classes the callee compares with get a copy each: any other finds every comparison false, whichever it is. The
// caller's types are read only for a callee that compares, which few do.
internal sealed class ExactArgumentTypeSelector(IArgumentTypeTestFinder comparisons, IReferenceTypeFactReader facts)
    : IExactArgumentTypeSelector
{
    private readonly IArgumentTypeTestFinder _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IReferenceTypeFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));

    public CliTypeIdentity? Select(Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(callee);
        var compared = _comparisons.Find(callee, argument);
        return !compared.IsEmpty && _facts.Read(body.Value, call, callee.ArgumentCount - 1 - argument) is { IsExact: true, Type: var type } &&
            compared.Contains(type)
                ? type
                : null;
    }
}
