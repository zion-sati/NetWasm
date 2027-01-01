// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

public sealed class PassedAddressLifetimeReaderTests
{
    private static readonly MethodInstanceModel Callee = ReturnedArgumentsKit.Method(1, ReturnedArgumentsKit.Void);

    // Either proof is enough, and the call is asked about only when the argument's own fails.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void AnAddressOutlivesACallThatKeepsItAndThatAddressesOutlive(bool keeps, bool outlives, bool expected)
    {
        var calls = new Calls(outlives);

        Assert.Equal(expected, new PassedAddressLifetimeReader(new Kept(keeps), calls).Outlives(Callee, 2));
        Assert.Equal(keeps ? 1 : 0, calls.Asked);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PassedAddressLifetimeReader(null!, new Calls(true)));
        Assert.Throws<ArgumentNullException>(() => new PassedAddressLifetimeReader(new Kept(true), null!));
        Assert.Throws<ArgumentNullException>(() => new PassedAddressLifetimeReader(new Kept(true), new Calls(true)).Outlives(null!, 0));
    }

    private sealed class Kept(bool keeps) : ICalleeKeptAddressReader
    {
        public bool Keeps(MethodInstanceModel callee, int argument)
        {
            Assert.Equal((Callee, 2), (callee, argument));
            return keeps;
        }
    }

    private sealed class Calls(bool outlives) : ICallAddressLifetimeReader
    {
        public int Asked { get; private set; }

        public bool Outlives(MethodInstanceModel callee)
        {
            Asked++;
            return outlives;
        }
    }
}
