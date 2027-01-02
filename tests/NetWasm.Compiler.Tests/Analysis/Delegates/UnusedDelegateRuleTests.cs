// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.KnownArguments;

namespace NetWasm.Compiler.Tests.Analysis.Delegates;

using static KnownArgumentTestKit;
using Code = (CilOperation Operation, CilOperand? Operand, int Height);

public sealed class UnusedDelegateRuleTests
{
    private static readonly MethodInstanceModel Static = Method("Static", 1, 1);
    private static readonly MethodInstanceModel Instance = Method("Instance", 2, 1, isStatic: false);

    private static Code[] Made(MethodInstanceModel method) =>
        [Argument(0, 0), Calls(CilOperation.LoadFunction, method, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2)];

    private static CilMethodBody Of(params Code[] code) => Body(Method("Owner", 3, 1, returns: false), [.. code, Row(CilOperation.Return, 0)]);

    private static UnusedDelegateRule Rule(Proven? proven = null) =>
        new(Resolver.Instance, new DelegateMethods(), new NonFallthroughEntryFinder(), proven ?? new Proven());

    private static CilOperation[] Operations(CilMethodBody body) => [.. body.Instructions.Select(static instruction => instruction.Operation)];

    [Fact]
    public void ADelegateOverAStaticMethodLeavesItsTargetToBePopped()
    {
        var flow = new Proven();
        var body = Of([.. Made(Static), Row(CilOperation.Nop, 1), Row(CilOperation.Pop, 1)]);

        var rewritten = Rule(flow).Rewrite(body);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Pop, CilOperation.Return],
            Operations(rewritten));
        Assert.All(rewritten.Instructions.Skip(1).Take(3), static nop => Assert.IsType<CilOperand.None>(nop.Operand));
        Assert.Equal(0, flow.Solves);
    }

    // new D(null, instance method) throws.
    [Fact]
    public void ADelegateOverAnInstanceMethodGoesOnlyWhenItsTargetIsNotNull()
    {
        var body = Of([.. Made(Instance), Row(CilOperation.Pop, 1), .. Made(Instance), Row(CilOperation.Pop, 1), .. Made(Static), Row(CilOperation.Pop, 1)]);
        var flow = new Proven(6);

        var kept = Rule(flow).Rewrite(body).Instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadFunction or CilOperation.NewObject);

        Assert.Equal("1,2", string.Join(",", kept.Select(static instruction => instruction.Offset)));
        Assert.Equal(1, flow.Solves);
        var unproven = Of([.. Made(Instance), Row(CilOperation.Pop, 1)]);
        Assert.Same(unproven, Rule().Rewrite(unproven));
        // Nor is one over a method not resolved known to be static.
        var unresolved = Of([Argument(0, 0), Row(CilOperation.LoadFunction, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2), Row(CilOperation.Pop, 1)]);
        Assert.Same(unresolved, Rule().Rewrite(unresolved));
    }

    public static TheoryData<string> Kept => ["used", "another class", "unresolved", "not made", "last", "entered"];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnythingElseStays(string shape)
    {
        var body = shape switch
        {
            "used" => Of([.. Made(Static), Row(CilOperation.StoreStaticField, 1)]),
            "another class" => Of([.. Made(Static)[..2], Calls(CilOperation.NewObject, Method(".ctor", 9, 2, isStatic: false, declaringType: Circle), 2),
                Row(CilOperation.Pop, 1)]),
            "unresolved" => Of([.. Made(Static)[..2], Row(CilOperation.NewObject, 2), Row(CilOperation.Pop, 1)]),
            "not made" => Of([.. Made(Static)[..2], Row(CilOperation.Pop, 2), Row(CilOperation.Pop, 1)]),
            "last" => Body(Method("Owner", 3, 1, returns: false), Made(Static)[..2]),
            // The pop also takes what the branch brings.
            _ => Of([Argument(0, 0), Row(CilOperation.Duplicate, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(5)),
                Calls(CilOperation.LoadFunction, Static, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2), Row(CilOperation.Pop, 1)]),
        };

        Assert.Same(body, Rule().Rewrite(body));
    }

    // A branch to the load of the method's address brings only the target.
    [Fact]
    public void ABranchToTheFirstOfThemIsNoMatter()
    {
        var body = Of([Argument(0, 0), Row(CilOperation.Duplicate, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(4)), Row(CilOperation.Nop, 1),
            Calls(CilOperation.LoadFunction, Static, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2), Row(CilOperation.Pop, 1)]);

        Assert.DoesNotContain(CilOperation.NewObject, Operations(Rule().Rewrite(body)));
    }

    [Fact]
    public void ABodyOfNoInstanceStays()
    {
        var body = Of([.. Made(Static), Row(CilOperation.Pop, 1)]) with { MethodInstance = null };

        Assert.Same(body, Rule().Rewrite(body));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var (methods, entries, flow) = (new DelegateMethods(), new NonFallthroughEntryFinder(), new Proven());
        Assert.Throws<ArgumentNullException>(() => new UnusedDelegateRule(null!, methods, entries, flow));
        Assert.Throws<ArgumentNullException>(() => new UnusedDelegateRule(Resolver.Instance, null!, entries, flow));
        Assert.Throws<ArgumentNullException>(() => new UnusedDelegateRule(Resolver.Instance, methods, null!, flow));
        Assert.Throws<ArgumentNullException>(() => new UnusedDelegateRule(Resolver.Instance, methods, entries, null!));
        Assert.Throws<ArgumentNullException>(() => Rule().Rewrite(null!));
    }

    // Proves the targets of the delegates made at the offsets given.
    private sealed class Proven(params int[] offsets) : INonNullBodyFlow
    {
        internal int Solves { get; private set; }

        public NonNullFlow Solve(CilMethodBody body, MethodInstanceModel method)
        {
            Solves++;
            return new([], new([], 0, static _ => false), null) { ProvenReceivers = [.. offsets] };
        }
    }
}
