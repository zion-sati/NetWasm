// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

internal sealed class NamedFeatureReader(IWasmIndexOperandScanner scanner) : INamedFeatureReader
{
    private readonly IWasmIndexOperandScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));

    // A call and a function taken as a value (ref.func) both need the import.
    public ImmutableArray<string> Read(ReadOnlySpan<byte> body, ImmutableArray<string?> features) =>
        [.. _scanner.Scan(body)
            .Where(operand => operand.Space == WasmIndexSpace.Function && operand.Index < (uint)features.Length)
            .Select(operand => features[(int)operand.Index])
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];
}
