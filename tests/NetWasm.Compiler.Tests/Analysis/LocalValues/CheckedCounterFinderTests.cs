// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

public sealed class CheckedCounterFinderTests
{
    // Local 1 counts, with a load of its own at 5 between two others.
    private static IntegerCode Counted(CilOperation operation) =>
        new IntegerCode().Load(0).Ld(1).Op(operation).Store(1).Load(0).Load(1).Load(2).Op(CilOperation.Return);

    [Theory]
    [InlineData(CilOperation.AddChecked)]
    [InlineData(CilOperation.SubtractChecked)]
    public void OnlyTheLoadsOfACheckedCounterAreFound(CilOperation operation) =>
        Assert.Equal([5], new CheckedCounterFinder(new Derived()).Find(Methods.Read(Ints(Counted(operation)))).Keys);

    [Fact]
    public void AMethodWithoutACheckedCounterIsNotLookedInto()
    {
        IntegerCode[] others =
        [
            Counted(CilOperation.Add),
            // Not a constant, and a sum that is not stored.
            new IntegerCode().Load(0).Load(1).Op(CilOperation.AddChecked).Store(1).Load(1).Op(CilOperation.Return),
            new IntegerCode().Load(0).Ld(1).Op(CilOperation.AddChecked).Op(CilOperation.Return),
        ];
        foreach (var code in others)
        {
            var derived = new Derived();
            Assert.Empty(new CheckedCounterFinder(derived).Find(Methods.Read(Ints(code))));
            Assert.Equal(0, derived.Runs);
        }
    }

    [Fact]
    public void AMethodIsRequired() => Assert.Throws<ArgumentNullException>("method", () => new CheckedCounterFinder(new Derived()).Find(null!));

    // Reads every load of a local as another.
    private sealed class Derived : IDerivedLocalFinder
    {
        public int Runs { get; private set; }

        public IReadOnlyDictionary<int, DerivedLoad> Find(LocalMethod method)
        {
            Runs++;
            return method.Body.Instructions.Where(static instruction => instruction.Operation == CilOperation.LoadLocal)
                .ToDictionary(static load => load.Offset, static load => new DerivedLoad(3, load.Offset));
        }
    }
}
