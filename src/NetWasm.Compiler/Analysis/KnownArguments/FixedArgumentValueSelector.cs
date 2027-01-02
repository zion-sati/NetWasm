// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A value the compiler knows (IKnownArgumentValueReader) is fixed where the callee profits from it
// (IKnownArgumentProfitClassifier). Of any other, a copy can have its class, where the callee compares it with that one
// (IExactArgumentTypeSelector), or what its declared type and the caller's own copy answer of the callee's type tests
// (IKnownTypeAnswerReader).
internal sealed class FixedArgumentValueSelector(
    IKnownArgumentValueReader values,
    IKnownArgumentProfitClassifier profits,
    IExactArgumentTypeSelector exactTypes,
    IKnownTypeAnswerReader answers) : IFixedArgumentValueSelector
{
    private readonly IKnownArgumentValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IKnownArgumentProfitClassifier _profits = profits ?? throw new ArgumentNullException(nameof(profits));
    private readonly IExactArgumentTypeSelector _exactTypes = exactTypes ?? throw new ArgumentNullException(nameof(exactTypes));
    private readonly IKnownTypeAnswerReader _answers = answers ?? throw new ArgumentNullException(nameof(answers));

    public KnownValue? Select(KnownValueBody body, Lazy<TypeFactBody> types, PassedArgument passed)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(types);
        var value = passed.Producer is { } producer ? _values.Read(body, producer) : null;
        if (value is null or KnownTypeAnswers or KnownObjectOrNull)
        {
            return _exactTypes.Select(types, passed.Call, passed.Callee, passed.Argument) is { } type
                ? new KnownObjectOrNull(type)
                : _answers.Read(types, passed.Call, passed.Callee, passed.Argument, value as KnownTypeAnswers);
        }
        return _profits.Profits(passed.Callee, passed.Argument, value) ? value : null;
    }
}
