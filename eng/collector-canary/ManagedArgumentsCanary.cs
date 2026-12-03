// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

internal static class Program
{
    private static int Main(string[] args)
    {
        var expected = new[] { "configured value", "first", "", "two words", "λ" };
        if (args.Length != expected.Length) return 11;
        for (var index = 0; index < expected.Length; index++)
        {
            if (args[index] != expected[index]) return 12;
        }

        var commandLine = Environment.GetCommandLineArgs();
        if (commandLine.Length != expected.Length + 1 || commandLine[0] != "NetWasmApp") return 13;
        for (var index = 0; index < expected.Length; index++)
        {
            if (commandLine[index + 1] != expected[index]) return 14;
        }
        Console.WriteLine(42);
        return 0;
    }
}
