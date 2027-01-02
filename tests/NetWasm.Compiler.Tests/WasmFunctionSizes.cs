// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests;

// The body sizes of a module's defined functions, read from its import, code and name sections.
internal static class WasmFunctionSizes
{
    // Each defined function's body size, by the name the module's name section gives it.
    internal static Dictionary<string, int> Of(byte[] module)
    {
        var imports = 0;
        (int Start, int End)? code = null;
        var names = new Dictionary<int, string>();
        for (var position = 8; position < module.Length;)
        {
            var id = module[position];
            var size = (int)Unsigned(module, ref position, 1);
            var end = position + size;
            if (id == 2)
            {
                imports = FunctionImports(module, position);
            }
            else if (id == 10)
            {
                code = (position, end);
            }
            else if (id == 0)
            {
                var at = position;
                var length = (int)Unsigned(module, ref at);
                if (module.AsSpan(at, length).SequenceEqual("name"u8))
                {
                    for (at += length; at < end;)
                    {
                        var subsection = module[at];
                        var subsectionSize = (int)Unsigned(module, ref at, 1);
                        if (subsection == 1)
                        {
                            var entry = at;
                            for (var count = Unsigned(module, ref entry); count > 0; count--)
                            {
                                var index = (int)Unsigned(module, ref entry);
                                var nameLength = (int)Unsigned(module, ref entry);
                                names[index] = System.Text.Encoding.UTF8.GetString(module, entry, nameLength);
                                entry += nameLength;
                            }
                        }
                        at += subsectionSize;
                    }
                }
            }
            position = end;
        }
        Assert.True(code is not null, "The module has no code section.");
        var sizes = new Dictionary<string, int>(StringComparer.Ordinal);
        var body = code.Value.Start;
        var functions = (int)Unsigned(module, ref body);
        for (var function = 0; function < functions; function++)
        {
            var size = (int)Unsigned(module, ref body);
            if (names.TryGetValue(imports + function, out var name)) sizes[name] = size;
            body += size;
        }
        return sizes;
    }

    /// <summary>How many functions the module imports: its own ones have the numbers after theirs.</summary>
    internal static int Imports(byte[] module)
    {
        for (var position = 8; position < module.Length;)
        {
            var id = module[position];
            var size = (int)Unsigned(module, ref position, 1);
            if (id == 2) return FunctionImports(module, position);
            position += size;
        }
        return 0;
    }

    private static int FunctionImports(byte[] module, int section)
    {
        var (imports, at) = (0, section);
        for (var count = Unsigned(module, ref at); count > 0; count--)
        {
            // The module's and the field's names.
            for (var name = 0; name < 2; name++)
            {
                var nameLength = (int)Unsigned(module, ref at);
                at += nameLength;
            }
            var kind = module[at++];
            switch (kind)
            {
                case 0:
                    imports++;
                    Unsigned(module, ref at);
                    break;
                case 1:
                    at++;
                    if ((Unsigned(module, ref at) & 1) != 0) Unsigned(module, ref at);
                    Unsigned(module, ref at);
                    break;
                case 2:
                    var flags = Unsigned(module, ref at);
                    Unsigned(module, ref at);
                    if ((flags & 1) != 0) Unsigned(module, ref at);
                    break;
                case 3:
                    at += 2;
                    break;
                default:
                    at++;
                    Unsigned(module, ref at);
                    break;
            }
        }
        return imports;
    }

    private static ulong Unsigned(byte[] bytes, ref int position, int skip = 0)
    {
        position += skip;
        ulong value = 0;
        for (var shift = 0; ; shift += 7)
        {
            var next = bytes[position++];
            value |= (ulong)(next & 0x7f) << shift;
            if ((next & 0x80) == 0) return value;
        }
    }
}
