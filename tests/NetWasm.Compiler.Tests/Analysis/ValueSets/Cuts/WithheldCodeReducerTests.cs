// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Cuts;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Cuts;

public sealed class WithheldCodeReducerTests
{
    private static readonly ManagedMethodBody Returns = Body(Main, [], Op(CilOperation.Return));
    private static readonly ManagedMethodBody Tests = Body(Take, [], Number(0), Op(CilOperation.Return));
    private static readonly ManagedMethodBody Recursive = Validated(MakeLeaf, Body(MakeLeaf, [], Op(CilOperation.Return)).Body with
    {
        GenericRecursion = new("M<List<List<int>>>", "aborted"),
    });

    // Both sides of a method's tests can lead to one place, which is cut once. A method with nothing withheld and a body the
    // generic cycle cutoff made are left as they are. Enum and bool values are followed, and null is not.
    [Fact]
    public void EachBodyWithWithheldCodeIsCut()
    {
        var steps = new Steps([], Tests, Recursive, Returns);

        var changes = new WithheldCodeReducer(steps, steps, steps, steps).Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty);

        var (method, body) = Assert.Single(changes);
        Assert.Equal(Take.CanonicalName, method);
        Assert.Equal(99, body.MaxStack);
        Assert.Equal([5, 7], steps.Offsets);
        Assert.Equal([ValueFlowScope.EnumsBooleansAndNull], steps.Scopes);
    }

    // An instruction that never ends is reason enough.
    [Fact]
    public void ABodyWithCodeAfterAnInstructionThatNeverEndsIsCut()
    {
        var rest = new ValueEnding(3, new(ValueSource.Object, ValueSet.Of(1)), LeavesValue: false);
        var steps = new Steps(new() { [Main] = [rest] }, Returns);

        var changes = new WithheldCodeReducer(steps, steps, steps, steps).Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty);

        Assert.Equal(Main.CanonicalName, Assert.Single(changes).Key);
        Assert.Empty(steps.Offsets);
        Assert.Equal([rest], steps.Rests);
    }

    private sealed class Steps(Dictionary<MethodInstanceModel, ImmutableArray<ValueEnding>> rests, params ManagedMethodBody[] bodies) : IValueFlowRunner, IWithheldArmFinder, IWithheldRestFinder, IWithheldCodeCutter
    {
        public ImmutableArray<ValueFlowScope> Scopes { get; private set; }

        public ImmutableArray<int> Offsets { get; private set; }

        public ImmutableArray<ValueEnding> Rests { get; private set; }

        public ValueFlowRuns Run(ReachableProgram program, ReachabilityRoots roots, ImmutableArray<ValueFlowScope> scopes)
        {
            Scopes = scopes;
            return new([.. bodies], [new(new ValueFlowGraph(), [.. bodies.Select(static body => new ValueFlowMethod(body, new([]), []))])]);
        }

        public ImmutableArray<WithheldArm> Find(ValueFlowMethod method, ValueFlowGraph graph) => method.Body.Method == Main
            ? []
            : [new(2, 5, ValueSet.Zero, ValueSet.Of(3)), new(4, 5, ValueSet.Zero, ValueSet.Of(4)), new(4, 7, ValueSet.Zero, ValueSet.Of(5))];

        public ImmutableArray<ValueEnding> Find(ValueFlowMethod method) => rests.GetValueOrDefault(method.Body.Method, []);

        public CilMethodBody Cut(CilMethodBody body, ImmutableArray<int> arms, ImmutableArray<ValueEnding> rests)
        {
            Offsets = arms;
            Rests = rests;
            return body with { MaxStack = 99 };
        }
    }
}
