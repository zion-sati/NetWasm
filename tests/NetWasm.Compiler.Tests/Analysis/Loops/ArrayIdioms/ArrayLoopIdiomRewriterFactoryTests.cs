// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class ArrayLoopIdiomRewriterFactoryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComposesARewriterThatCallsAHelperOnlyWhenEnabled(bool enabled)
    {
        var body = Body(FillLoop());

        var rewritten = ArrayLoopIdiomRewriterFactory.Create(new FakeArrayMethods(), enabled).Rewrite(body);

        Assert.Equal(enabled, rewritten.Instructions.Any(instruction => instruction.Operation == CilOperation.Call));
    }
}
