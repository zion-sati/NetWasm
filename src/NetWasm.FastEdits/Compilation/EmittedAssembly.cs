// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace NetWasm.FastEdits.Compilation;

/// <summary>The C# compiler's output. After an error the assembly and its symbols are empty.</summary>
internal sealed record EmittedAssembly(ImmutableArray<byte> Assembly, ImmutableArray<byte> Symbols, ImmutableArray<Diagnostic> Diagnostics);
