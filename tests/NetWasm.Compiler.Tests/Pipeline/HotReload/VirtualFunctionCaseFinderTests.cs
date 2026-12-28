// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class VirtualFunctionCaseFinderTests
{
    [Fact]
    public void OnlyAPointerToAVirtualMethodHasTheMethodsThatAnswer()
    {
        var (loads, calls) = (TypeCaseFixtures.Body(CilOperation.LoadVirtualFunction), TypeCaseFixtures.Body(CilOperation.CallVirtual));
        var (finder, sites) = (new VirtualFunctionCaseFinder(), TypeCaseFixtures.Sites(TypeCaseFixtures.Site(loads)));

        Assert.Equal([new(UnitTypeCaseReason.VirtualFunction, TypeCaseFixtures.Declaration, loads.Method)], finder.Find([calls, loads], sites, NoRuntimeIntrinsics.Instance));
        Assert.Empty(finder.Find([calls], sites, NoRuntimeIntrinsics.Instance));
        Assert.Throws<ArgumentNullException>("methods", () => finder.Find(null!, sites, NoRuntimeIntrinsics.Instance));
        Assert.Throws<ArgumentNullException>("sites", () => finder.Find([loads], null!, NoRuntimeIntrinsics.Instance));
    }
}
