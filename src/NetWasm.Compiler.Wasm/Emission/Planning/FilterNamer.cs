// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// A filter reads its method's frame, so a method an edit wrote again has filters of its own: a call of the method before
// may still wait for an exception.
internal sealed class FilterNamer : IFilterNamer
{
    public string Name(StructuredMethodEmission method, int filterOffset)
    {
        ArgumentNullException.ThrowIfNull(method);
        var header = method.Method.Header;
        var content = new UnitFingerprintBuilder();
        foreach (var local in header.LocalSignatureTypes) content.Add(local);
        foreach (var instruction in header.Instructions) content.Add(instruction);
        return string.Create(CultureInfo.InvariantCulture, $"{method.Identity.CanonicalName}@{filterOffset}:{content.Finish()}");
    }
}
