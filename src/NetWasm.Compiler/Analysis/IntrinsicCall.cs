// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A call of a method the compiler implements.
internal readonly record struct IntrinsicCall(MethodInstanceModel Callee, RuntimeIntrinsic Intrinsic);
