// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A do-while that walks Reference over Count elements: Roslyn's
// `do { ...; p = ref Unsafe.Add(ref p, 1); n--; } while (n != 0)`. Head and Back
// index its first instruction and its `brtrue`; Body is what it does per
// element, without the decrement; Advance is the Unsafe.Add call that moves p
// one Element on.
internal sealed record CountedWalk(
    int Head,
    int Back,
    int Reference,
    int Count,
    CilInstruction Advance,
    CliTypeIdentity Element,
    CilInstruction[] Body);
