// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// What a compile that was patched from a kept one has from it byte for byte: always the plans and the function indices, and a
/// symbols sidecar where no name or line in it changed.
/// </summary>
/// <param name="Compile">The compile that it was patched from, whose files are the kept ones.</param>
internal sealed record UnitCarriedFiles(Guid Compile, bool TypeSymbols, bool MethodSymbols);
