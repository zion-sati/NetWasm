// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class BorrowingCallClassifierTests
{
    private static readonly MethodInstanceModel TryGet = Method(9, "TryGet", isStatic: false, Pair, CliTypeIdentity.ManagedByReference(Point));
    private readonly KeptAddresses _kept = new();

    private BorrowingCallClassifier Classifier() => new(new OperandMethodResolver(), _kept);

    private bool Borrows(MethodInstanceModel called, CilOperation operation = CilOperation.Call) =>
        Classifier().Borrows(new(0, 1, operation, new CilOperand.MethodInstance(called)), 1);

    [Fact]
    public void ACallBorrowsWhatItsMethodDoesNotKeep()
    {
        Assert.True(Borrows(TryGet));
        Assert.Equal(1, _kept.Asked);

        _kept.Keeping = true;
        Assert.False(Borrows(TryGet));
    }

    [Fact]
    public void AVirtualCallReachesAMethodNotKnown()
    {
        var overridable = TryGet with { Definition = TryGet.Definition with { IsVirtual = true } };

        Assert.True(Borrows(TryGet, CilOperation.CallVirtual));
        Assert.False(Borrows(overridable, CilOperation.CallVirtual));
        // A base call reaches the method it names.
        Assert.True(Borrows(overridable));
    }

    [Fact]
    public void ACallNotKnownBorrowsNothing() =>
        Assert.False(Classifier().Borrows(new(0, 1, CilOperation.Call, new CilOperand.None()), 0));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new BorrowingCallClassifier(null!, _kept));
        Assert.Throws<ArgumentNullException>(() => new BorrowingCallClassifier(new OperandMethodResolver(), null!));
        Assert.Throws<ArgumentNullException>(() => Classifier().Borrows(null!, 0));
    }

    private sealed class KeptAddresses : ICalleeKeptAddressReader
    {
        public bool Keeping { get; set; }

        public int? Asked { get; private set; }

        public bool Keeps(MethodInstanceModel callee, int argument)
        {
            Asked = argument;
            return Keeping;
        }
    }
}
