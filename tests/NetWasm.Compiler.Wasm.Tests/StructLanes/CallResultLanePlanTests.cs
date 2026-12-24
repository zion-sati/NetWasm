// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class CallResultLanePlanTests
{
    [Fact]
    public void AStoreOfAWholeResultAddsItsCall()
    {
        var plan = CallResultLanePlan.Empty with { Calls = ImmutableDictionary<int, StructResultShape>.Empty.Add(1, PairShape), Locals = [4] };

        var stored = plan.WithWholeStores(ImmutableDictionary<int, (int, StructResultShape)>.Empty.Add(9, (8, PairShape)));

        Assert.Equal([1, 8], stored.Calls.Keys.Order());
        Assert.Same(PairShape, stored.WholeStores[9]);
        Assert.Equal([4], stored.Locals);
    }

    [Fact]
    public void WithoutStoresThePlanStays() =>
        Assert.Same(CallResultLanePlan.Empty, CallResultLanePlan.Empty.WithWholeStores([]));
}
