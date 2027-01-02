// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// A method's analysis, and the instructions whose value is the System.Type object of a known type, by index, with the type.
internal sealed record KnownTypeBody(
    ValidatedControlFlowGraph Validated, StackSlotOrigins Origins, IReadOnlyDictionary<int, CliTypeIdentity> Types);
