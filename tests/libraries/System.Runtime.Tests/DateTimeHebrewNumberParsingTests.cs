// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Runtime/tests/System.Runtime.Tests/System/
// DateTimeTests.cs.

using System;
using System.Globalization;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.CoreLib.Tests;

// Two numbers, a number with a CJK time suffix and three Hebrew numerals once overflowed the parser's three number
// slots; the parser now fails the input instead. Only a culture-aware parser lexes Hebrew letters as numbers, and
// NetWasm's globalization is invariant (as is this suite's desktop lane), so here the input fails before the numerals
// are lexed: the test pins the result both lanes must agree on.
public sealed class DateTimeHebrewNumberParsingTests
{
    [Test]
    [Arguments("時")]
    [Arguments("分")]
    [Arguments("秒")]
    public async Task TooManyNumbersFailToParse(string timeSuffix)
    {
        string input = $"1 2 3{timeSuffix} א' ב' ג'";

        await Assert.That(DateTime.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)).IsFalse();
    }
}
