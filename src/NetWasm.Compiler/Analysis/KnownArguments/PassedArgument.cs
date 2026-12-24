// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// An argument of the call at the index, and the instruction that pushes it, where there is one.
internal readonly record struct PassedArgument(int Call, MethodInstanceModel Callee, int Argument, int? Producer);
