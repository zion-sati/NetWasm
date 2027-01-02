// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.CalleeFacts;

public sealed class LastingMethodBodyReaderTests
{
    private static readonly MethodInstanceModel Callee = ConstantComparisonEvaluatorTests.StringMethod("Callee", isStatic: true);

    private static readonly CilMethodBody Body = new(Callee.Definition, 1, [], [new(0, 1, CilOperation.Return, new CilOperand.None())]);

    [Fact]
    public void AMethodThatNoPatchReplacesIsRead()
    {
        var reader = new LastingMethodBodyReader(new Bodies(), new AssemblyMethodClassifier(new HashSet<string> { "Another" }));

        Assert.True(reader.TryReadMethodBody(Callee, out var instance));
        Assert.True(reader.TryReadMethodBody(Callee.Definition, out var definition));
        Assert.Same(Body, instance);
        Assert.Same(Body, definition);
    }

    [Fact]
    public void OneThatAPatchMayReplaceIsNot()
    {
        var bodies = new Bodies();
        var reader = new LastingMethodBodyReader(bodies, new AssemblyMethodClassifier(new HashSet<string> { Callee.Definition.Key.Assembly.Name }));

        Assert.False(reader.TryReadMethodBody(Callee, out var instance));
        Assert.False(reader.TryReadMethodBody(Callee.Definition, out var definition));
        Assert.Null(instance);
        Assert.Null(definition);
        Assert.Equal(0, bodies.Reads);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new LastingMethodBodyReader(new Bodies(), new NoReplaceableMethods());

        Assert.Throws<ArgumentNullException>("bodies", () => new LastingMethodBodyReader(null!, new NoReplaceableMethods()));
        Assert.Throws<ArgumentNullException>("replaceable", () => new LastingMethodBodyReader(new Bodies(), null!));
        Assert.Throws<ArgumentNullException>("method", () => reader.TryReadMethodBody((MethodInstanceModel)null!, out _));
        Assert.Throws<ArgumentNullException>("method", () => reader.TryReadMethodBody((MethodDefinitionModel)null!, out _));
    }

    private sealed class Bodies : ICalleeMethodBodyReader
    {
        public int Reads { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) => Read(out body);

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) => Read(out body);

        private bool Read([NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            body = Body;
            return true;
        }
    }
}
