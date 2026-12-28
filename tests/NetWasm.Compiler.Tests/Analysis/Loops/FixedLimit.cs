// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Every loop runs at most this many iterations; null when nothing is known.
internal sealed class FixedLimit(long? limit) : IIterationLimitReaderFactory, IIterationLimitReader
{
    public IIterationLimitReader Create(CilMethodBody body) => this;

    public long? Read(int jump, int test) => limit;
}
