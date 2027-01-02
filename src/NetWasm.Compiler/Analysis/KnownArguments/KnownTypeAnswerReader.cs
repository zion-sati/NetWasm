// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The caller's types are read only for a callee that tests the argument, which few do.
internal sealed class KnownTypeAnswerReader(
    IArgumentTypeTestFinder tests,
    IReferenceTypeFactReader facts,
    ITypeTestDecider decider) : IKnownTypeAnswerReader
{
    private readonly IArgumentTypeTestFinder _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IReferenceTypeFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly ITypeTestDecider _decider = decider ?? throw new ArgumentNullException(nameof(decider));

    public KnownTypeAnswers? Read(
        Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument, KnownTypeAnswers? held)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(callee);
        var tested = _tests.Find(callee, argument);
        if (tested.IsEmpty)
        {
            return null;
        }
        var fact = _facts.Read(body.Value, call, callee.ArgumentCount - 1 - argument);
        List<KnownTypeAnswer> answers = [];
        foreach (var type in tested)
        {
            if ((held?.AnswerOf(type) ?? Decided(fact, type)) is { } passes)
            {
                answers.Add(new(type, passes));
            }
        }
        return answers.Count == 0 ? null : new(answers);
    }

    private bool? Decided(TypeFact? fact, CliTypeIdentity tested) =>
        fact is not { } known ? null : _decider.Decide(known, tested) switch
        {
            TypeTestAnswer.Always => true,
            TypeTestAnswer.Never => false,
            _ => null,
        };
}
