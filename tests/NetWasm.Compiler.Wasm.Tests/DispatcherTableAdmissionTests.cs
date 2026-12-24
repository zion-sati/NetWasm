// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static DispatcherFixtures;

// Whether a dispatcher is worth a branch table: dense non-negative targets, and either many cases or a few that are
// acyclic with mostly direct transitions.
public sealed class DispatcherTableAdmissionTests
{
    private readonly DispatcherTableAdmission _admission = new();

    [Fact]
    public void RejectsAMissingDispatcher() =>
        Assert.Throws<ArgumentNullException>(() => _admission.Admits(null!, [], true));

    [Theory]
    [InlineData(32, true)]
    [InlineData(31, false)]
    [InlineData(40, true)]
    public void ManyDenseCasesAreAdmittedWhateverTheirTransitions(int count, bool admitted)
    {
        var dispatcher = Dispatcher(Enumerable.Range(0, count).Select(index => Block(index, null)));

        Assert.Equal(admitted, _admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: false));
    }

    [Fact]
    public void ANegativeTargetIsRejected()
    {
        var dispatcher = Dispatcher(Enumerable.Range(0, 31).Prepend(-1).Select(index => Block(index, null)));

        Assert.False(_admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: true));
    }

    // A table indexed by target is as long as the largest target: more than four times the cases is too sparse.
    [Theory]
    [InlineData(127, true)]
    [InlineData(128, false)]
    public void ATableMoreThanFourTimesTheCasesIsTooSparse(int largest, bool admitted)
    {
        var dispatcher = Dispatcher(Enumerable.Range(0, 31).Append(largest).Select(index => Block(index, null)));

        Assert.Equal(admitted, _admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: true));
    }

    // Eight cases are enough when no cycle needs a redispatch and half of them, rounded up, transition directly.
    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    [InlineData(7, true)]
    public void FewAcyclicCasesNeedHalfTheirTransitionsDirect(int direct, bool admitted)
    {
        var dispatcher = Dispatcher(Enumerable.Range(0, 8).Select(index => Block(index, index < direct ? index + 1 : null)));

        Assert.Equal(admitted, _admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: true));
    }

    [Fact]
    public void FewCasesWithACycleAreRejectedHoweverDirectTheirTransitions()
    {
        var dispatcher = Dispatcher(Enumerable.Range(0, 8).Select(index => Block(index, (index + 1) % 8)));

        Assert.False(_admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: false));
    }

    [Fact]
    public void FewerThanEightCasesAreRejected()
    {
        var dispatcher = Dispatcher(Enumerable.Range(0, 7).Select(index => Block(index, index < 6 ? index + 1 : null)));

        Assert.False(_admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: true));
    }

    // A transition to an exit with no code is direct; to one that runs code it is not.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ATransitionToAnExitIsDirectOnlyWhenTheExitHasNoCode(bool empty, bool admitted)
    {
        var exit = empty ? EmptyExit(7) : PopulatedExit(7);
        var dispatcher = Dispatcher(Enumerable.Range(0, 7).Select(index => Block(index, index < 4 ? 7 : null)), exit);

        Assert.Equal(admitted, _admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: true));
    }

    [Fact]
    public void BothOfABlocksTransitionsCount()
    {
        var dispatcher = Dispatcher(Enumerable.Range(0, 8).Select(index => index < 2 ? Block(index, 2, 3) : Block(index, null)));

        Assert.True(_admission.Admits(dispatcher, Candidates(dispatcher), isAcyclic: true));
    }
}
