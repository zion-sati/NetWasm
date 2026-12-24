// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class UnobservableInstructionClassifierTests
{
    private static readonly HashSet<CilOperation> Observable =
    [
        CilOperation.Call, CilOperation.CallVirtual, CilOperation.NewObject, CilOperation.Divide, CilOperation.LoadField,
        CilOperation.StoreField, CilOperation.LoadStaticField, CilOperation.StoreStaticField, CilOperation.LoadArrayLength,
        CilOperation.LoadObject, CilOperation.StoreObject, CilOperation.Return, CilOperation.Throw, CilOperation.Box,
    ];

    [Theory]
    [InlineData(CilOperation.Nop)]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.LoadString)]
    [InlineData(CilOperation.Multiply)]
    [InlineData(CilOperation.ConvertInt64)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.Switch)]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    [InlineData(CilOperation.LoadFunction)]
    [InlineData(CilOperation.LoadStaticFieldAddress)]
    public void ArithmeticBranchesAndTheMethodsOwnSlotsAreUnobservable(CilOperation operation) =>
        Assert.True(new UnobservableInstructionClassifier().Classify(Op(operation)));

    [Fact]
    public void MemoryCallsAllocationsAndThrowsAreObservable() =>
        Assert.All(Observable, operation => Assert.False(new UnobservableInstructionClassifier().Classify(Op(operation))));

    [Fact]
    public void AnInstructionIsRequired() =>
        Assert.Throws<ArgumentNullException>("instruction", () => new UnobservableInstructionClassifier().Classify(null!));
}
