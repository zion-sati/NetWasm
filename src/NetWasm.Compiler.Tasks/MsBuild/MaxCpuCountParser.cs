// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;

namespace NetWasm.Compiler.Tasks.MsBuild;

// NetWasmMaxCpuCount: the most cores the build's heaviest steps, the compiler and wasm-opt, run on at once.
internal static class MaxCpuCountParser
{
    // Null leaves a step every core: for an empty value, and for one the machine's own count already meets.
    public static int? Parse(string value, int processorCount)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count == 0)
        {
            throw new InvalidTaskInputException("NetWasmMaxCpuCount must be a whole number of at least 1, or empty.");
        }
        return count < processorCount ? count : null;
    }
}
