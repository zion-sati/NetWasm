// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ArgumentUses;

// Answers that every address reads only a field, or none does, and records the addresses it was asked of.
internal sealed class GivenFieldReads(bool fieldOnly) : IFieldAddressReadDecider
{
    internal List<int> Asked { get; } = [];

    public bool ReadsFieldOnly(CilMethodBody body, int address)
    {
        Asked.Add(address);
        return fieldOnly;
    }
}
