// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Liveness;

public sealed class CilLivenessAnalyzerTests
{
    // Locals 0 and 1, arguments 2 and 3; the address of local 1 and of argument 3 is taken.
    private static readonly CilMethodBody Method = Body((CilOperation.LoadLocalAddress, Slot(1)), (CilOperation.LoadArgumentAddress, Slot(1)),
        (CilOperation.Return, None)) with
    { Locals = [CliValueKind.I4, CliValueKind.I4] };

    private static readonly CilAddressUses Addresses = CilAddressUses.Compute(Method, 2, _ => false);

    private readonly Steps _steps = new();

    private CilLiveness Analyze(IReadOnlyCollection<int>? offsets) =>
        new CilLivenessAnalyzer(_steps, _steps, _steps, _steps).Analyze(Method, Addresses, offsets);

    [Fact]
    public void OnlyWhatNoAddressExposesIsWalked()
    {
        var liveness = Analyze(null);

        Assert.Equal([0, 2], _steps.Walked);
        Assert.Equal([0, 1, 2], _steps.Recorded);
        Assert.True(liveness.LocalLiveAfter(2, 0));
        Assert.True(liveness.LocalLiveAfter(2, 1));
        Assert.True(liveness.ArgumentLiveAfter(2, 0));
        Assert.True(liveness.ArgumentLiveAfter(2, 1));
    }

    // An offset the body does not have is not recorded.
    [Fact]
    public void OnlyTheOffsetsGivenAreRecorded()
    {
        Analyze([1, 77]);

        Assert.Equal([1], _steps.Recorded);
    }

    [Fact]
    public void ABodyAndItsAddressesAreRequired()
    {
        var analyzer = new CilLivenessAnalyzer(_steps, _steps, _steps, _steps);
        Assert.Throws<ArgumentNullException>("body", () => analyzer.Analyze(null!, Addresses, null));
        Assert.Throws<ArgumentNullException>("addresses", () => analyzer.Analyze(Method, null!, null));
    }

    private sealed class Steps : IFlowPredecessorFinder, IVariableTouchReader, IExposedReadFinder, ILiveRangeMarker
    {
        private static readonly VariableTouches Touches = new([]);
        private static readonly IReadOnlyList<IReadOnlyList<int>> Predecessors = [];

        public int[] Walked { get; private set; } = [];

        public int[] Recorded { get; private set; } = [];

        public IReadOnlyList<IReadOnlyList<int>> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions)
        {
            Assert.Same(Method, body);
            Assert.Equal([(0, 0), (1, 1), (2, 2)], positions.Select(pair => (pair.Key, pair.Value)));
            return Predecessors;
        }

        public VariableTouches Read(CilMethodBody body, CilAddressUses addresses)
        {
            Assert.Same(Addresses, addresses);
            return Touches;
        }

        public IReadOnlyDictionary<int, IReadOnlyList<int>> Find(VariableTouches touches)
        {
            Assert.Same(Touches, touches);
            return Enumerable.Range(0, 4).ToDictionary(variable => variable, _ => (IReadOnlyList<int>)[0]);
        }

        public void Mark(IReadOnlyList<IReadOnlyList<int>> predecessors, VariableTouches touches,
            IEnumerable<KeyValuePair<int, IReadOnlyList<int>>> reads, IReadOnlyDictionary<int, HashSet<int>> liveAfter)
        {
            Assert.Same(Predecessors, predecessors);
            Assert.Same(Touches, touches);
            Walked = [.. reads.Select(read => read.Key)];
            Recorded = [.. liveAfter.Keys];
            foreach (var live in liveAfter.Values) live.UnionWith(Walked);
        }
    }
}
