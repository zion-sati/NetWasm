// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

public sealed class GenericRecursionBodyWriterTests
{
    private readonly Words _words = new();

    [Fact]
    public void TheBodyThrowsNamingTheMethodAndTheBounds()
    {
        var writer = new GenericRecursionBodyWriter(_words, _words, 4, 16);
        var method = Instance(Definition(1, "Grow"), Box(Int));

        var body = writer.Write(method);
        writer.Write(method);

        Assert.Equal([CilOperation.LoadString, CilOperation.NewObject, CilOperation.Throw],
            body.Instructions.Select(instruction => instruction.Operation));
        var message = ((CilOperand.UserString)body.Instructions[0].Operand).Value;
        Assert.Contains("'the method'", message, StringComparison.Ordinal);
        Assert.Contains("past 4 levels or 16 instances", message, StringComparison.Ordinal);
        Assert.Equal(new GenericRecursionCut("the method", message), body.GenericRecursion);
        Assert.Same(method, body.MethodInstance);
        Assert.Equal(1, _words.Resolved);
    }

    [Theory]
    [InlineData("namer")]
    [InlineData("exceptions")]
    public void CollaboratorsAreRequired(string missing) => Assert.Equal(missing, Assert.Throws<ArgumentNullException>(
        () => new GenericRecursionBodyWriter(
            missing == "namer" ? null! : _words, missing == "exceptions" ? null! : _words, 1, 1)).ParamName);

    private sealed class Words : IMethodDisplayNamer, IRecursionExceptionResolver
    {
        public int Resolved { get; private set; }

        public string Name(MethodInstanceModel method) => "the method";

        public MethodInstanceModel Resolve()
        {
            Resolved++;
            return Instance(Definition(9, ".ctor"), Fault);
        }
    }
}
