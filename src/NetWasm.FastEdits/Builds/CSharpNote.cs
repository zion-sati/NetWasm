// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.FastEdits.Builds;

/// <summary>What the last build that ran the C# compiler left. A later one that has nothing to compile takes it as it is.</summary>
/// <param name="Output">The SHA-256 of the assembly in hexadecimal digits, before any other step changed it.</param>
/// <param name="Started">When the C# compiler started. A source that was written after that may not be in the assembly.</param>
internal sealed record CSharpNote(ImmutableArray<string> Arguments, string Output, DateTime Started);
