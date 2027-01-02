// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

internal interface INamedFeatureReader
{
    // The runtime features whose functions a body names, each once; features holds each import's by its index.
    ImmutableArray<string> Read(ReadOnlySpan<byte> body, ImmutableArray<string?> features);
}
