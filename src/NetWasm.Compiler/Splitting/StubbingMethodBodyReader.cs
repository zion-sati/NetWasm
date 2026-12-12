// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Splitting;

/// <summary>
/// What a code-splitting partition analysis replaces: the bodies of a piece's lambdas, and CoreLib's
/// <c>LazyModuleHost.Unknown</c>, whose value each replaced body returns.
/// </summary>
internal sealed record CodeSplittingStubs(IReadOnlySet<EntityKey> Bodies, MethodInstanceModel Unknown)
{
    // The whole program's answers to the questions its reducers fold from every method it reaches. The analysis
    // without a piece is held to them, so it reaches the code the shipped main module runs before the piece loads,
    // whatever the program without the piece would answer on its own (IProgramFactRecorder).
    public ProgramFactAnswers? HeldFacts { get; init; }
}

// Reads every body as the reader it decorates does, except the bodies of a piece's lambdas, which return a value the
// analysis cannot know (LazyModuleHost.Unknown's, converted to the lambda's return type): the program a partition
// analysis closes over is the one that runs while the piece is not loaded, when nothing runs the piece's code. A body
// that returns, rather than one that throws, keeps the code after its call running, as it does once the piece loads;
// an analysis that inlines a body that only throws would erase that code as never reached.
internal sealed class StubbingMethodBodyReader(IMethodBodyReader inner, CodeSplittingStubs stubs) : IMethodBodyReader
{
    private readonly IMethodBodyReader _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly CodeSplittingStubs _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));

    public CilMethodBody ReadMethodBody(MethodDefinitionModel method) =>
        _stubs.Bodies.Contains(method.Key)
            ? Stub(_inner.ReadMethodBody(method), method.Signature)
            : _inner.ReadMethodBody(method);

    public CilMethodBody ReadMethodBody(MethodInstanceModel method) =>
        _stubs.Bodies.Contains(method.Definition.Key)
            ? Stub(_inner.ReadMethodBody(method), method.Signature)
            : _inner.ReadMethodBody(method);

    private CilMethodBody Stub(CilMethodBody body, MethodSignatureModel signature)
    {
        var call = new CilInstruction(0, 5, CilOperation.Call, new CilOperand.MethodInstance(_stubs.Unknown));
        ImmutableArray<CilInstruction> instructions = signature.ReturnType == CliValueKind.Void
            ?
            [
                call,
                new(5, 6, CilOperation.Pop, new CilOperand.None()),
                new(6, 7, CilOperation.Return, new CilOperand.None()),
            ]
            :
            [
                call,
                new(5, 10, CilOperation.UnboxAny, new CilOperand.TypeIdentity(signature.ReturnSignatureType)),
                new(10, 11, CilOperation.Return, new CilOperand.None()),
            ];
        return body with
        {
            MaxStack = 1,
            Locals = [],
            LocalSignatureTypes = [],
            Instructions = instructions,
            ExceptionRegions = [],
            PinnedLocals = [],
            ArrayBoundsProof = null,
            IntegerCheckProof = null,
            ArrayStoreProof = null,
            MissingMember = null,
        };
    }
}
