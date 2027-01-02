// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class SoleStoreFinderTests
{
    [Fact]
    public void ALocalStoredOnceHasThatStore() =>
        Assert.Equal([KeyValuePair.Create(0, 1)], Find(Argument(0, 0), Local(CilOperation.StoreLocal, 0, 1), Row(CilOperation.Return, 0)));

    [Fact]
    public void AStoreOfNullIsNotCounted() => Assert.Equal([KeyValuePair.Create(0, 3)], Find(
        Row(CilOperation.LoadNull, 0), Local(CilOperation.StoreLocal, 0, 1),
        Argument(0, 0), Local(CilOperation.StoreLocal, 0, 1), Row(CilOperation.Return, 0)));

    [Fact]
    public void ALocalStoredTwiceOrExposedHasNone() => Assert.Empty(Find(
        Argument(0, 0), Local(CilOperation.StoreLocal, 0, 1),
        Argument(0, 0), Local(CilOperation.StoreLocal, 0, 1),
        Argument(0, 0), Local(CilOperation.StoreLocal, 1, 1),
        Local(CilOperation.LoadLocalAddress, 1, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)));

    // A store no path reaches has no known value, so it counts.
    [Fact]
    public void AStoreNoPathReachesCounts()
    {
        var body = Body(Method("M", 1, 1), Row(CilOperation.LoadNull, 0), Local(CilOperation.StoreLocal, 0, 1), Row(CilOperation.Return, 0));
        var validator = new Validator();
        validator.Unreached.Add(1);
        var (_, origins) = Analyze(body);

        Assert.Equal([KeyValuePair.Create(0, 1)], new SoleStoreFinder().Find(validator.Validate(Graphs().Build(body)), origins));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var (validated, origins) = Analyze(Body(Method("M", 1, 0), Row(CilOperation.Return, 0)));

        Assert.Throws<ArgumentNullException>(() => new SoleStoreFinder().Find(null!, origins));
        Assert.Throws<ArgumentNullException>(() => new SoleStoreFinder().Find(validated, null!));
    }

    private static (CilOperation, CilOperand?, int) Local(CilOperation operation, int local, int height) =>
        Row(operation, height, new CilOperand.Index(local));

    private static IReadOnlyDictionary<int, int> Find(params (CilOperation, CilOperand?, int)[] rows)
    {
        var (validated, origins) = Analyze(Body(Method("M", 1, 1), rows));
        return new SoleStoreFinder().Find(validated, origins);
    }
}
