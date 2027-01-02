// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class InvokedMethodReaderTests
{
    private static readonly MethodInstanceModel Bound = Instance("Bound", isStatic: false);
    private static readonly MethodInstanceModel Described = Instance("Described", isStatic: false);
    private static readonly MethodInstanceModel Target = Instance("Target", isStatic: false);
    private static readonly MethodInstanceModel Invoke = Instance("Invoke", isStatic: false);

    private readonly InvokedMethodReader _reader = new();

    [Fact]
    public void ReadsWhatDelegatesBindToAndMemberExecutionInvokes()
    {
        var value = new ManagedDelegateValueBinding(Point, Point, ManagedDelegateAdaptation.Identity);
        var program = ValidationTestData.Program() with
        {
            DelegateBindings = [new ManagedDelegateBinding(new ManagedMethodIdentity(Invoke.CanonicalName),
                new ManagedMethodIdentity(Bound.CanonicalName), Invoke, Bound, [], value)],
            MemberExecution = MemberExecutionPlan.Empty with
            {
                Methods = ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty.Add(Described.CanonicalName,
                    new MemberMethodExecutionPlan(Bound, Described, true, [new DispatchTargetModel(Point, Target)])),
                DelegateInvocation = new DelegateDynamicInvokePlan(
                    ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(Invoke.CanonicalName, Invoke), [], Bound, Bound, Bound, Bound),
            },
        };

        Assert.Equal([Bound, Described, Target, Invoke], _reader.Read(program));
    }

    [Fact]
    public void AProgramWithoutThemHasNone() => Assert.Empty(_reader.Read(ValidationTestData.Program()));
}
