// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ArgumentTypeReaderTests
{
    private readonly ArgumentTypeReader _reader = new();

    [Fact]
    public void AStaticMethodsArgumentsAreItsParameters()
    {
        var method = ByRefFixtures.Empty(ByRefFixtures.PairAddress, ByRefFixtures.Int);

        Assert.Equal(ByRefFixtures.PairAddress, _reader.Read(method, 0));
        Assert.Equal(ByRefFixtures.Int, _reader.Read(method, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReceiverIsArgumentZeroAndAValueTypesIsItsAddress(bool valueType)
    {
        var definition = ByRefFixtures.Method(1, ByRefFixtures.Void, ByRefFixtures.Int) with
        {
            IsStatic = false,
            DeclaringType = valueType ? ByRefFixtures.PairKey : ByRefFixtures.OwnerKey,
        };
        var method = ByRefFixtures.Body(new Methods(), definition, ByRefFixtures.I(0, CilOperation.Return));

        Assert.Equal(valueType ? ByRefFixtures.PairAddress : ByRefFixtures.Owner, _reader.Read(method, 0));
        Assert.Equal(ByRefFixtures.Int, _reader.Read(method, 1));
    }
}
