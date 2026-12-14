// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Runtime.Numerics/tests/BigInteger/
// BigIntegerPropertyTests.cs (.NET 11.0.1).

using System;
using System.Numerics;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.CoreLib.Tests;

// A shift or power whose result would need more limbs than an array can hold throws OverflowException before it
// allocates, on wasm32's 32-bit limbs as on desktop's 64-bit ones.
public sealed class BigIntegerMaximumLengthTests
{
    [Test]
    public async Task PowerOfTwoResultsRespectMaximumLength()
    {
        await Assert.That(Overflows(() => BigInteger.One << int.MaxValue)).IsTrue();
        await Assert.That(Overflows(() => BigInteger.Pow(2, int.MaxValue))).IsTrue();

        BigInteger arrayBacked = (BigInteger.One << (nint.Size * 8)) + 1;
        await Assert.That(Overflows(() => arrayBacked << int.MaxValue)).IsTrue();
        await Assert.That(Overflows(() => arrayBacked >> int.MinValue)).IsTrue();

        int maxLength = Array.MaxLength / (nint.Size * 8);
        BigInteger allOnes = nint.Size == 8 ? ulong.MaxValue : uint.MaxValue;
        int shift = checked(((maxLength - 1) * nint.Size * 8) + 1);
        await Assert.That(Overflows(() => allOnes << shift)).IsTrue();
    }

    private static bool Overflows(Func<BigInteger> operation)
    {
        try
        {
            operation();
            return false;
        }
        catch (OverflowException)
        {
            return true;
        }
    }
}
