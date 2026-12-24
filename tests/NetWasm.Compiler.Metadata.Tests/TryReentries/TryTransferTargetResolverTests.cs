// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class TryTransferTargetResolverTests
{
    [Theory]
    [InlineData(8, 9, 0, 0)]
    [InlineData(5, 6, 0, 1)]
    [InlineData(0, 2, 0, 2)]
    [InlineData(1, 2, 0, 2)]
    [InlineData(8, 9, 3, 5)]
    public void ATransferGoesToTheEntryPointOfTheOutermostTryItIsOutsideOrToTheInstruction(int start, int end, int target, int index) =>
        Assert.Equal(index, new TryTransferTargetResolver().Resolve(NestedPlan(), NestedPlacement(), new(start, end), target));
}
