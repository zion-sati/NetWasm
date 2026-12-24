// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

public sealed class NamedParameterReaderTests
{
    private static CliTypeIdentity TypeParameter(int index) => CliTypeIdentity.GenericParameter(method: false, index);

    private static CliTypeIdentity MethodParameter(int index) => CliTypeIdentity.GenericParameter(method: true, index);

    // Box<int, long>.Run<Exception>: two type parameters, then one of its own.
    private static readonly MethodInstanceModel Method = Instance(Definition(1, "Run"), Pair(Int, Long), Fault);

    private static bool[]? Read(params CilOperand[] operands) => Read(Method, operands);

    private static bool[]? Read(MethodInstanceModel method, params CilOperand[]? operands) =>
        new NamedParameterReader(new Bodies(operands)).Read(method) is { } named ? [.. named] : null;

    [Fact]
    public void MarksWhatTheInstructionsName()
    {
        var callee = Instance(Definition(2, "Callee"), Box(TypeParameter(0)), MethodParameter(0));
        var field = new FieldInstanceModel(
            new FieldDefinitionModel(new(Assembly, 3), new(Assembly, 4), "Value", CliValueKind.I4, false),
            Box(TypeParameter(1)), Int);

        Assert.Equal([true, false, true], Read(new CilOperand.MethodInstance(callee))!);
        Assert.Equal([false, true, false], Read(new CilOperand.FieldInstance(field))!);
        Assert.Equal([false, true, false], Read(new CilOperand.TypeIdentity(CliTypeIdentity.SzArray(TypeParameter(1))))!);
        Assert.Equal([false, false, true], Read(new CilOperand.ExactType(MethodParameter(0)))!);
        Assert.Equal([false, false, false], Read(new CilOperand.ConstantI4(1), new CilOperand.TypeIdentity(TypeParameter(7)))!);
    }

    [Fact]
    public void WithoutItsOwnCodeEveryParameterCounts()
    {
        Assert.Null(Read(Method, null));
        Assert.Null(Read(Instance(Definition(1, "Run") with { IsIntrinsic = true }, Int)));
        Assert.Null(Read(Instance(Definition(1, "Run") with { RelativeVirtualAddress = 0 }, Int)));
    }

    [Fact]
    public void ABodyReaderIsRequired() => Assert.Equal("bodies",
        Assert.Throws<ArgumentNullException>(() => new NamedParameterReader(null!)).ParamName);

    private sealed class Bodies(CilOperand[]? operands) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = operands is null
                ? null
                : new CilMethodBody(method, 1, [],
                [
                    .. operands.Select((operand, index) => new CilInstruction(index, index + 1, CilOperation.LoadTypeToken, operand)),
                ]);
            return body is not null;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new InvalidOperationException(method.CanonicalName);
    }
}
