// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A program's analyzed bodies by the identity units name methods by.</summary>
internal static class UnitMethodBodies
{
    internal static FrozenDictionary<string, ManagedMethodBody> Index(
        IEnumerable<ManagedMethodBody> methods, IEnumerable<ManagedMethodBody> constructed)
    {
        var bodies = new Dictionary<string, ManagedMethodBody>(StringComparer.Ordinal);
        foreach (var body in methods.Concat(constructed)) bodies[body.Method.CanonicalName] = body;
        return bodies.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
