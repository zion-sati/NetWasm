// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// A call instruction and what is known of its arguments: a string or an int where the program passes a constant, else null.
internal sealed record ConstantCall(int Offset, OpCode Operation, int MethodToken, ImmutableArray<object?> Arguments);
