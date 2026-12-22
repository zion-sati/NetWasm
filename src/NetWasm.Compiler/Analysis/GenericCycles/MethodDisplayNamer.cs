// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Frozen;
using System.Linq;
using System.Text;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal sealed class MethodDisplayNamer : IMethodDisplayNamer
{
    // Its type and name, then its type arguments with C#'s names for primitives and without the assemblies, as Native
    // AOT's IL3054 names it.
    public string Name(MethodInstanceModel method)
    {
        var type = DisplayType(method.DeclaringType);
        var arguments = method.MethodArguments.IsEmpty
            ? ""
            : $"<{string.Join(", ", method.MethodArguments.Select(DisplayType))}>";
        return $"{type}.{method.Definition.Name}{arguments}";
    }

    // A type as a user reads it: without the assemblies its names start with ("[System.Runtime]"), and with C#'s names
    // for primitives. An array's brackets hold nothing, '*' or commas, and stay.
    private static string DisplayType(CliTypeIdentity type)
    {
        var name = type.CanonicalName;
        var text = new StringBuilder(name.Length);
        var index = 0;
        while (index < name.Length)
        {
            var close = name[index] == '[' ? name.IndexOf(']', index) : -1;
            if (close >= 0 && name.AsSpan(index + 1, close - index - 1).ContainsAnyExcept(",*"))
            {
                index = close + 1;
            }
            else if (name.AsSpan(index).StartsWith(PrimitivePrefix, StringComparison.Ordinal))
            {
                var start = index + PrimitivePrefix.Length;
                index = start;
                while (index < name.Length && char.IsAsciiLetterOrDigit(name[index])) index++;
                var primitive = name[start..index];
                text.Append(CSharpPrimitives.GetValueOrDefault(primitive, primitive));
            }
            else
            {
                text.Append(name[index++]);
            }
        }
        return text.ToString();
    }

    private const string PrimitivePrefix = "primitive:";

    // C#'s names for the primitives whose names differ (bool, char, string, object and void are the same).
    private static readonly FrozenDictionary<string, string> CSharpPrimitives = new Dictionary<string, string>
    {
        ["i1"] = "sbyte",
        ["u1"] = "byte",
        ["i2"] = "short",
        ["u2"] = "ushort",
        ["i4"] = "int",
        ["u4"] = "uint",
        ["i8"] = "long",
        ["u8"] = "ulong",
        ["f4"] = "float",
        ["f8"] = "double",
        ["nativeint"] = "nint",
        ["nativeuint"] = "nuint",
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
