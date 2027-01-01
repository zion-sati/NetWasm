// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

public sealed class LaneKeepingOperationsTests
{
    [Fact]
    public void WhatCallsBranchesAllocatesOrThrowsIsNotOne()
    {
        foreach (var operation in new[] { CilOperation.LoadLocal, CilOperation.LoadInt32, CilOperation.Add, CilOperation.LoadField, CilOperation.Nop })
        {
            Assert.True(LaneKeepingOperations.Contains(operation));
        }

        foreach (var operation in new[]
        {
            CilOperation.Call, CilOperation.CallVirtual, CilOperation.NewObject, CilOperation.NewArray, CilOperation.Branch, CilOperation.BranchIfTrue,
            CilOperation.Divide, CilOperation.LoadStaticField, CilOperation.Throw,
        })
        {
            Assert.False(LaneKeepingOperations.Contains(operation));
        }
    }
}
