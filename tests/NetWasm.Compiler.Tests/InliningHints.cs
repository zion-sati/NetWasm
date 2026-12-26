// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Compiler.Tests;

// Reads a compiled module's Binaryen function-level inlining hints and its functions' names and indices.
internal static class InliningHints
{
    // The function-level inlining hint of each function the module hints: 0 never to inline, 127 always.
    internal static Dictionary<uint, byte> Hints(byte[] module)
    {
        var hints = new Dictionary<uint, byte>();
        var (payload, at) = CustomSection(module, "binaryen.inline");
        var count = Leb(payload, ref at);
        for (var entry = 0u; entry < count; entry++)
        {
            var function = Leb(payload, ref at);
            Assert.Equal(1u, Leb(payload, ref at)); // One annotation,
            Assert.Equal(0u, Leb(payload, ref at)); // at the function, not an instruction,
            Assert.Equal(1u, Leb(payload, ref at)); // of one byte.
            hints[function] = payload[at++];
        }
        return hints;
    }

    // A function's index by the name section's function names.
    internal static uint FunctionIndex(byte[] module, string name)
    {
        foreach (var (index, function) in NamedFunctions(module))
        {
            if (function == name) return index;
        }
        throw new InvalidOperationException($"{name} has no function name.");
    }

    // The names of the functions the name section names.
    internal static IEnumerable<string> FunctionNames(byte[] module) => NamedFunctions(module).Select(static named => named.Name);

    private static IEnumerable<(uint Index, string Name)> NamedFunctions(byte[] module)
    {
        var (payload, at) = CustomSection(module, "name");
        while (at < payload.Length)
        {
            var kind = payload[at++];
            var size = (int)Leb(payload, ref at);
            var end = at + size;
            if (kind == 1)
            {
                var count = Leb(payload, ref at);
                for (var entry = 0u; entry < count; entry++)
                {
                    var index = Leb(payload, ref at);
                    var length = (int)Leb(payload, ref at);
                    yield return (index, Encoding.UTF8.GetString(payload, at, length));
                    at += length;
                }
            }
            at = end;
        }
    }

    // A custom section's payload and where its content starts, past the name.
    private static (byte[] Payload, int At) CustomSection(byte[] module, string name)
    {
        var at = 8;
        while (at < module.Length)
        {
            var id = module[at++];
            var size = (int)Leb(module, ref at);
            if (id == 0)
            {
                var payload = module[at..(at + size)];
                var start = 0;
                var length = (int)Leb(payload, ref start);
                if (Encoding.UTF8.GetString(payload, start, length) == name) return (payload, start + length);
            }
            at += size;
        }
        throw new InvalidOperationException($"The module has no {name} section.");
    }

    private static uint Leb(byte[] bytes, ref int at)
    {
        var value = 0u;
        for (var shift = 0; ; shift += 7)
        {
            var next = bytes[at++];
            value |= (uint)(next & 0x7F) << shift;
            if (next < 0x80) return value;
        }
    }
}
