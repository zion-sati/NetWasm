// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

using static TerminalContinuationShapes;

public sealed class TerminalCallSiteCheckerTests
{
    private readonly ITerminalCallSiteChecker _checker =
        Assert.IsAssignableFrom<ITerminalCallSiteChecker>(new TerminalCallSiteChecker());

    [Fact]
    public void AcceptsAPlainCallOfAVoidStaticMethodThatTheNextInstructionFollows()
    {
        Assert.True(_checker.IsTerminalCall(Request().Request));
    }

    [Fact]
    public void NonReturnCalleeInstructionsDoNotRequireReturnStackProof()
    {
        var (request, _) = Request();
        request = request with
        {
            Inlining = request.Inlining with
            {
                Body = request.Inlining.Body with
                {
                    Instructions = [new(0, 1, CilOperation.Nop, new CilOperand.None()),
                    new(1, 2, CilOperation.Return, new CilOperand.None())]
                },
                InstructionEntryStacks = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(1, []),
            },
        };

        Assert.True(_checker.IsTerminalCall(request));
    }

    [Fact]
    public void RejectsACalleeThatIsNotAVoidStaticMethod()
    {
        var (request, _) = Request();
        var nonVoid = Method("NonVoid", MethodSignatureModel.Create(Int32, Int32), 3);
        var instance = Method("Instance", MethodSignatureModel.Create(Void, Int32), 4, isStatic: false);

        Assert.False(_checker.IsTerminalCall(request with
        {
            Inlining = new(nonVoid, request.Inlining.Body) { ILBytes = request.Inlining.ILBytes },
        }));
        Assert.False(_checker.IsTerminalCall(request with
        {
            Inlining = new(instance, request.Inlining.Body) { ILBytes = request.Inlining.ILBytes },
        }));
    }

    [Fact]
    public void RejectsAnInstructionThatIsNotAPlainCall()
    {
        var (request, _) = Request();
        var instructions = request.CallerBody.Instructions.SetItem(
            1, request.CallerBody.Instructions[1] with { Operation = CilOperation.CallVirtual });

        Assert.False(_checker.IsTerminalCall(request with
        {
            CallerBody = request.CallerBody with { Instructions = instructions },
        }));
    }

    [Fact]
    public void RejectsACallThatEndsTheBodyOrWhoseNextInstructionDoesNotFollow()
    {
        var (request, _) = Request();
        var instructions = request.CallerBody.Instructions;

        Assert.False(_checker.IsTerminalCall(request with { CallIndex = instructions.Length - 1 }));
        Assert.False(_checker.IsTerminalCall(request with
        {
            CallerBody = request.CallerBody with
            {
                Instructions = instructions.SetItem(1, instructions[1] with { NextOffset = 9 }),
            },
        }));
    }

    [Fact]
    public void RejectsACallWhoseEntryStackIsMissingOrNotTheArguments()
    {
        var (request, _) = Request();

        Assert.False(_checker.IsTerminalCall(request with
        {
            InstructionEntryStacks = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
        }));
        Assert.False(_checker.IsTerminalCall(request with
        {
            InstructionEntryStacks = new Dictionary<int, ImmutableArray<CliValueKind>>
            { [1] = [CliValueKind.I4, CliValueKind.I4] },
        }));
    }

    [Fact]
    public void RejectsACalleeReturnWithoutProofOfAnEmptyStack()
    {
        var (request, _) = Request();
        var returnOffset = request.Inlining.Body.Instructions[^1].Offset;

        Assert.False(_checker.IsTerminalCall(request with
        {
            Inlining = request.Inlining with { InstructionEntryStacks = [] },
        }));
        Assert.False(_checker.IsTerminalCall(request with
        {
            Inlining = request.Inlining with
            {
                InstructionEntryStacks =
                    ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty
                        .Add(returnOffset, [CliValueKind.I4]),
            },
        }));
    }

    [Fact]
    public void RequiresARequest()
    {
        Assert.Throws<ArgumentNullException>(() => _checker.IsTerminalCall(null!));
    }
}
