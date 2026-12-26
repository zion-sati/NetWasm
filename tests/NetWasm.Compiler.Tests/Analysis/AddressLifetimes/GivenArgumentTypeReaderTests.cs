// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class GivenArgumentTypeReaderTests
{
    [Fact]
    public void AConstructorsNewObjectIsNoneOfItsArguments()
    {
        var constructor = Method(1, Void, [Int32, To(Cell)], View);

        Assert.Equal([To(View), Int32, To(Cell)], Given.Read(new(constructor, false)));
        Assert.Equal([Int32, To(Cell)], Given.Read(new(constructor, true)));
        Assert.Equal([Int32], Given.Read(new(Method(2, Void, [Int32]), false)));
    }

    [Fact]
    public void RejectsMissingInputs() => Assert.Throws<ArgumentNullException>(() => new GivenArgumentTypeReader(null!));
}
