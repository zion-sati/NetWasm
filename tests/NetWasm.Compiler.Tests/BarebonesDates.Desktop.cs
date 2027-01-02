// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

internal static partial class BarebonesDates
{
    // A barebones program reads the constant format. .NET reads others too, and those that it shares to the same value.
    private static bool ParseConstant(ReadOnlySpan<char> text, out TimeSpan value)
    {
        if (!TimeSpan.TryParseExact(text, "c", CultureInfo.InvariantCulture, out value)) return false;
        if (!TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out TimeSpan parsed) || parsed != value)
            throw new InvalidOperationException($"TimeSpan.Parse reads '{text}' as {parsed}, and its constant format as {value}.");
        return true;
    }
}
