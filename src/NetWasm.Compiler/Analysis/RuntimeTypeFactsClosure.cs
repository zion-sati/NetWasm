// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// A type facts closure planned so far for one set of reads: the types it visited and those it requires. Each type's
/// part of the closure depends only on the type and the reads, so planning more seeds against it visits only the types
/// they reach that it has not, and requires the same types a plan of all the seeds at once would.
/// </summary>
internal sealed class RuntimeTypeFactsClosure(RuntimeTypeFactReads reads)
{
    internal RuntimeTypeFactReads Reads { get; } = reads;

    internal HashSet<CliTypeIdentity> Visited { get; } = [];

    internal HashSet<CliTypeIdentity> Required { get; } = [];
}
