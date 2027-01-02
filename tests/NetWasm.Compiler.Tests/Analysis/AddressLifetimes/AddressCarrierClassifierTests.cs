// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class AddressCarrierClassifierTests
{
    [Fact]
    public void ReferencesAndRefStructsCarryAddresses() =>
        Assert.Equal([true, true, true, false, false, false, false, false],
            ((CliTypeIdentity[])[To(Int32), View, Pair, Cell, Int32, Native, Object, Owner]).Select(Carriers.Carries));

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new AddressCarrierClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => Carriers.Carries(null!));
    }
}
