// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.Constants.SoleAllocatedTypeFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// A virtual call nothing in the program implements throws its receiver, its other arguments gone.
public sealed class UnimplementedVirtualCallProgramReducerTests
{
    private static readonly MethodInstanceModel Called = Method(2) with { Definition = Method(2).Definition with { IsStatic = false } };
    private static readonly CilInstruction Receiver = Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0));
    private static readonly CilInstruction Call = Instruction(3, CilOperation.CallVirtual, new CilOperand.MethodInstance(Called));

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadLocalAddress)]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadVector128)]
    [InlineData(CilOperation.LoadNull)]
    [InlineData(CilOperation.LoadString)]
    public void TheCallThrowsItsReceiverAndItsArgumentsPushesGo(CilOperation push) =>
        Assert.Equal([CilOperation.LoadArgument, CilOperation.Nop, CilOperation.Nop, CilOperation.Throw, CilOperation.Return],
            Operations(Calling(push), Site()));

    [Fact]
    public void AnArgumentThatDoesMoreThanPushIsPopped() =>
        Assert.Equal(Popped(CilOperation.Duplicate), Operations(Calling(CilOperation.Duplicate), Site()));

    // A jump that lands on an argument, or on the call, brings arguments of its own.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void AnArgumentAJumpLandsAfterIsPopped(int entered) =>
        Assert.Equal(Popped(CilOperation.LoadNull), Operations(Calling(CilOperation.LoadNull), Site(), entered));

    [Fact]
    public void ArgumentsPushedBeforeTheBodyBeginsArePopped()
    {
        var method = Managed(1, Call with { Offset = 0, NextOffset = 1 }, Instruction(1, CilOperation.Return));

        Assert.Equal([CilOperation.Pop, CilOperation.Pop, CilOperation.Throw, CilOperation.Return],
            Operations(method, Site() with { IlOffset = 0 }));
    }

    [Fact]
    public void ABoundedCallThrowsWhereNoTypeImplementsItsSlot()
    {
        var site = Site() with { BoundedTargets = true, SlotUnimplemented = true };
        Assert.Contains(CilOperation.Throw, Operations(Calling(CilOperation.LoadNull), site));
        AssertStays(Calling(CilOperation.LoadNull), site, audits: true);
        AssertStays(Calling(CilOperation.LoadNull), site with { SlotUnimplemented = false });
    }

    [Fact]
    public void ACallThatMayDispatchStays()
    {
        var calling = Calling(CilOperation.LoadNull);
        AssertStays(calling, Site() with { PreciseTargets = true });
        AssertStays(calling, Site() with { Targets = default });
        AssertStays(calling, Site() with { Targets = [new(Owner, Called)] });
        AssertStays(calling, Site() with { IlOffset = 7 });
        AssertStays(calling, Site(), delegates: Owner);
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        AssertStays(Managed(1, Receiver, Instruction(1, CilOperation.LoadNull), Instruction(2, CilOperation.Constrained), Call, Instruction(4, CilOperation.Return)), Site());
        AssertStays(Calling(CilOperation.LoadNull, Called with { Definition = Method(2).Definition }), Site());
        AssertStays(Calling(CilOperation.LoadNull, Called with { DeclaringType = CliTypeIdentity.Named(Assembly, "Fixture", "Value", true) }), Site());
        AssertStays(Trivial(), Site());
    }

    // A method the program holds under its definition and as an instance is one method.
    [Fact]
    public void AMethodListedTwiceIsReducedOnce()
    {
        var method = Calling(CilOperation.LoadNull);
        var program = WithSite(method, Site()) with
        {
            ConstructedMethods = new Dictionary<string, ManagedMethodBody> { [method.Method.CanonicalName] = method }.ToProgramDictionary(),
        };

        Assert.Equal([method.Method.CanonicalName], Reducer().Reduce(program, ReachabilityRoots.Empty).Keys);
    }

    // Without exceptions it stops the program where another one throws.
    [Fact]
    public void TheCallIsAStopWhereFailedChecksTrap()
    {
        CilOperand Thrown(IFailedCheckClassifier failedChecks) =>
            Assert.Single(new UnimplementedVirtualCallProgramReducer(new Delegates(null), new UnchangedMethods(), new Entered([]), failedChecks)
                .Reduce(WithSite(Calling(CilOperation.LoadNull), Site()), ReachabilityRoots.Empty)).Value.Instructions
                .Single(static instruction => instruction.Operation == CilOperation.Throw).Operand;

        Assert.Equal(new CilOperand.None(), Thrown(new ThrowingFailedChecks()));
        Assert.Equal(new CilOperand.NeverRuns(), Thrown(new TrappingFailedChecks()));
    }

    [Theory]
    [InlineData("delegates")]
    [InlineData("rewrites")]
    [InlineData("branchTargets")]
    [InlineData("failedChecks")]
    public void RejectsAMissingDependency(string missing) =>
        Assert.Equal(missing, Assert.Throws<ArgumentNullException>(() => new UnimplementedVirtualCallProgramReducer(
            missing == "delegates" ? null! : new Delegates(null), missing == "rewrites" ? null! : new UnchangedMethods(),
            missing == "branchTargets" ? null! : new Entered([]), missing == "failedChecks" ? null! : new ThrowingFailedChecks())).ParamName);

    [Fact]
    public void RejectsAMissingProgram() =>
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(null!, ReachabilityRoots.Empty));

    private static CilOperation[] Popped(CilOperation push) =>
        [CilOperation.LoadArgument, push, push, CilOperation.Pop, CilOperation.Pop, CilOperation.Throw, CilOperation.Return];

    private static ManagedMethodBody Calling(CilOperation push, MethodInstanceModel? called = null) => Managed(1,
        Receiver, Instruction(1, push), Instruction(2, push),
        called is null ? Call : Call with { Operand = new CilOperand.MethodInstance(called) }, Instruction(4, CilOperation.Return));

    private static DispatchCallSiteModel Site() => new(Method(1).CanonicalName, Call.Offset, Called, []);

    private static ReachableProgram WithSite(ManagedMethodBody method, DispatchCallSiteModel site) => Program(method) with
    {
        DispatchCallSites = new Dictionary<string, DispatchCallSiteModel> { [site.Key] = site }.ToProgramDictionary(),
    };

    private static CilOperation[] Operations(ManagedMethodBody method, DispatchCallSiteModel site, params int[] entered) =>
        [.. Assert.Single(Reducer(entered: entered).Reduce(WithSite(method, site), ReachabilityRoots.Empty)).Value.Instructions
            .Select(static instruction => instruction.Operation)];

    private static void AssertStays(ManagedMethodBody method, DispatchCallSiteModel site, bool audits = false, CliTypeIdentity? delegates = null) =>
        Assert.Empty(Reducer(audits, delegates).Reduce(WithSite(method, site), ReachabilityRoots.Empty));

    private static UnimplementedVirtualCallProgramReducer Reducer(bool audits = false, CliTypeIdentity? delegates = null, params int[] entered) =>
        new(new Delegates(delegates), new UnchangedMethods(), new Entered(entered), new ThrowingFailedChecks(), audits);

    private sealed class Delegates(CliTypeIdentity? type) : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity candidate) => candidate == type;
    }

    private sealed class Entered(int[] offsets) : IBranchTargetFinder
    {
        public IReadOnlySet<int> Find(ImmutableArray<CilInstruction> instructions) => offsets.ToHashSet();
    }
}
