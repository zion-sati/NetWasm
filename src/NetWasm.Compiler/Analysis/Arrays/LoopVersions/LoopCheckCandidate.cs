// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// A compare branch of a loop's body, the stack it runs on with what is known of each value, and the locals the loop may
// change. The check compares two int values, so start, the index and the length it can test are int locals.
internal sealed record LoopCheckCandidate(
    CilInstruction Instruction,
    int Block,
    ImmutableArray<CliValueKind> Stack,
    IReadOnlyList<ValueOrigin> Origins,
    ArrayLoopInduction Loop,
    LoopChanges Changes);
