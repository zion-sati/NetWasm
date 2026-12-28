// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The class of an object the callee, or one it passes it on to, calls virtual methods on: the collection Sum reads as an
// IEnumerable<T>. A boxed struct is left out, as its methods take an address.
internal sealed class CalledArgumentTypeSelector(IArgumentTypeTestFinder calls, IReferenceTypeFactReader facts) : IExactArgumentTypeSelector
{
    private readonly IArgumentTypeTestFinder _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IReferenceTypeFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));

    public CliTypeIdentity? Select(Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(callee);
        return !_calls.Find(callee, argument).IsEmpty &&
            _facts.Read(body.Value, call, callee.ArgumentCount - 1 - argument) is { IsExact: true, Type: { IsValueType: false } type }
                ? type
                : null;
    }
}
