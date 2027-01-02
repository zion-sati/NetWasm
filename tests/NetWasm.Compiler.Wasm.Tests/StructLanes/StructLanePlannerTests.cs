// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class StructLanePlannerTests
{
    private static readonly StructuredMethod Planned = Method([Pair], Block(0, Return(0)));
    private static readonly ReturnLanePlan Returned = new([1], [], [], PairShape, [], ImmutableDictionary<int, int>.Empty.Add(50, 0), [], []);

    // A filter's locals and the promoted ones are captured, not a filter's arguments; a store into a lane and a projected
    // one are owned; and a local in lanes has no frame slot either.
    [Fact]
    public void EachFinderTakesTheLocalsAndStoresLeftToIt()
    {
        var finders = new Finders { Captures = [new(false, 5), new(true, 6)], Returns = Returned };

        var plan = Plan(finders, PairShape);

        Assert.Equal(["returned 5 7", "results 5 7", "arguments 5 7", "stores 50 60 70: 1 2 3 5 7"], finders.Asked);
        Assert.Same(Returned, plan.Return);
        Assert.Equal([1, 2, 3], plan.Locals.Order());
        Assert.Equal([3], plan.Arguments.Locals.Keys);
        Assert.Same(PairShape, plan.CallResults.WholeStores[80]);
        Assert.Same(PairShape, plan.CallResults.Calls[79]);
    }

    // A call whose result is returned as it is: with a returned local in lanes elsewhere, or as the only one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReturnedCallsResultStaysInTheReturnsLanes(bool besideALocal)
    {
        var finders = new Finders { Returns = besideALocal ? Returned : null, ReturnedCalls = ImmutableDictionary<int, int>.Empty.Add(41, 40) };

        var plan = Plan(finders, PairShape);

        Assert.Equal(besideALocal ? [1] : [], plan.Return!.Locals);
        Assert.Equal([41], plan.Return.Returns);
        Assert.Same(PairShape, plan.Return.Shape);
        Assert.Equal([40, 79], plan.CallResults.Calls.Keys.Order());
        Assert.Same(PairShape, plan.CallResults.Calls[40]);
    }

    [Fact]
    public void AMethodReturningNoShapeHasNoReturnedLocal()
    {
        var finders = new Finders { ReturnedCalls = ImmutableDictionary<int, int>.Empty.Add(41, 40) };

        Assert.Null(Plan(finders, null).Return);

        Assert.Equal(["results 7", "arguments 7", "stores 60 70: 2 3 7"], finders.Asked);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var planner = Planner(new Finders());
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, Roots(), null, Locals(), Locals()));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Planned, null!, null, Locals(), Locals()));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Planned, Roots(), null, null!, Locals()));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Planned, Roots(), null, Locals(), null!));
    }

    private static StructLanePlan Plan(Finders finders, StructResultShape? shape) =>
        Planner(finders).Plan(Planned, Roots(), shape, Locals(7), Locals(60));

    private static StructLanePlanner Planner(Finders finders) => new(finders, finders, finders, finders, finders, finders, finders);

    // Local 1 is the returned one's, local 2 a call result's and local 3 an argument's; each finder records the locals it
    // must leave alone.
    private sealed class Finders : ILocalReferenceReader, IFilterCaptureFinder, IReturnedLaneFinder, ICallResultLaneFinder,
        IArgumentLaneFinder, ICallResultStoreFinder, IReturnedCallFinder
    {
        private readonly Dictionary<int, LocalReferences> _references = [];

        public List<string> Asked { get; } = [];

        public ImmutableHashSet<CapturedSlot>? Captures { get; init; }

        public ReturnLanePlan? Returns { get; init; }

        public ImmutableDictionary<int, int> ReturnedCalls { get; init; } = ImmutableDictionary<int, int>.Empty;

        ImmutableDictionary<int, int> IReturnedCallFinder.Find(StructuredMethod method, StructResultShape shape) => ReturnedCalls;

        public IReadOnlyDictionary<int, LocalReferences> Read(StructuredMethod method) => _references;

        public ImmutableHashSet<CapturedSlot>? Find(StructuredMethod method, MethodRootMap roots) => Captures;

        public ReturnLanePlan? Find(StructuredMethod method, StructResultShape shape,
            IReadOnlyDictionary<int, LocalReferences> references, IReadOnlySet<int> captured)
        {
            Ask("returned", references, captured);
            return Returns;
        }

        CallResultLanePlan ICallResultLaneFinder.Find(StructuredMethod method, IReadOnlyDictionary<int, LocalReferences> references,
            IReadOnlySet<int> captured)
        {
            Ask("results", references, captured);
            return CallResultLanePlan.Empty with { Locals = [2] };
        }

        ArgumentLanePlan IArgumentLaneFinder.Find(StructuredMethod method, IReadOnlyDictionary<int, LocalReferences> references,
            IReadOnlySet<int> captured)
        {
            Ask("arguments", references, captured);
            return ArgumentLanePlan.Empty with
            {
                Locals = ImmutableDictionary<int, StructResultShape>.Empty.Add(3, PairShape),
                Stores = ImmutableDictionary<int, (int, int)>.Empty.Add(70, (3, 0)),
            };
        }

        public ImmutableDictionary<int, (int Call, StructResultShape Shape)> Find(StructuredMethod method,
            IReadOnlySet<int> ownedStores, IReadOnlySet<int> unframedLocals)
        {
            Asked.Add($"stores {string.Join(' ', ownedStores.Order())}: {string.Join(' ', unframedLocals.Order())}");
            return ImmutableDictionary<int, (int, StructResultShape)>.Empty.Add(80, (79, PairShape));
        }

        private void Ask(string finder, IReadOnlyDictionary<int, LocalReferences> references, IReadOnlySet<int> captured)
        {
            Assert.Same(_references, references);
            Asked.Add($"{finder} {string.Join(' ', captured.Order())}");
        }
    }
}
