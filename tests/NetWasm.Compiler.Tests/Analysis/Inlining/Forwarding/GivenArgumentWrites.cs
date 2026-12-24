// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Forwarding;

// The arguments a callee's body is said to write.
internal sealed class GivenArgumentWrites(params int[] written) : IArgumentWriteDecider
{
    public bool IsWritten(CilMethodBody body, int argument) => written.Contains(argument);
}
