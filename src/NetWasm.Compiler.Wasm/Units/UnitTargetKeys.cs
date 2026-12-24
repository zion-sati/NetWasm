// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>The keys a unit's queries name the module target's entries by.</summary>
internal static class UnitTargetKeys
{
    // A function address's key: a constructed method by canonical name, a definition by key.
    public static string FunctionAddress(MethodInstanceModel method) => method.IsConstructed
        ? "c:" + method.CanonicalName
        : "d:" + UnitQueryKeys.Of(method.Definition.Key);

    // An exception group's key as text: method, instance name and group id, separated by a
    // character no name holds.
    public static string ExceptionGroup(StructuredExceptionGroupKey key) =>
        $"{UnitQueryKeys.Of(key.Method)}\u001F{key.MethodInstanceCanonicalName}\u001F{key.Group.Value}";

    public static bool TryParseExceptionGroup(string text, out StructuredExceptionGroupKey key)
    {
        key = default;
        var parts = text.Split('\u001F');
        var separator = parts.Length == 3 ? parts[0].LastIndexOf(":0x", StringComparison.Ordinal) : -1;
        if (separator < 0 ||
            !int.TryParse(parts[0].AsSpan(separator + 3), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out var token) ||
            !int.TryParse(parts[2], NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var group))
        {
            return false;
        }
        key = new(new EntityKey(new AssemblyIdentity(parts[0][..separator]), token),
            parts[1].Length == 0 ? null : parts[1], new StructuredExceptionGroupId(group));
        return true;
    }
}
