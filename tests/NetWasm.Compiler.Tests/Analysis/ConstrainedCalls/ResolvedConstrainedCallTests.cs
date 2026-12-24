// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ResolvedConstrainedCallTests
{
    [Theory]
    [InlineData(CilOperation.Call, true, CilOperation.Call)]
    [InlineData(CilOperation.Call, false, CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual, true, CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual, false, CilOperation.CallVirtual)]
    [InlineData(CilOperation.LoadFunction, true, CilOperation.LoadFunction)]
    [InlineData(CilOperation.LoadFunction, false, CilOperation.LoadFunction)]
    public void ACallBindsDirectlyUnlessAReferenceTypesReceiverCouldBeNull(CilOperation operation, bool isValueType, CilOperation expected)
    {
        var call = Resolved(Site(concrete: Type(100, isValueType), operation: operation));

        Assert.Equal(expected, call.DirectOperation);
    }
}
