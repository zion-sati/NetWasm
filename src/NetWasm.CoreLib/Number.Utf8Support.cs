// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Derived from dotnet/runtime System.Number.NumberBuffer.cs and Number.Parsing.cs.

namespace System;

internal static partial class Number
{
    private static int CountDigits(long value)
    {
        var magnitude = value < 0 ? -value : value;
        var count = magnitude == 0 ? 1 : 0;
        while (magnitude != 0)
        {
            count++;
            magnitude /= 10;
        }
        return count;
    }
}
