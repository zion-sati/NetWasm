// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The code from Start up to Next leaves the delegate a closure keeps. The loads from Start up to Read, which reads the
// closure's field, are of the closure, and what starts at Creation makes the delegate over the same closure where it has none.
internal sealed record ClosureDelegateCache(int Start, int Read, int Creation, int Next);
