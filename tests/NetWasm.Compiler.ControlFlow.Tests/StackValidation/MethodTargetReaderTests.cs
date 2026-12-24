// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The method an instruction names.
public sealed class MethodTargetReaderTests
{
    private readonly FakeProgram _program = new();

    [Fact]
    public void ReadsADefinitionOrAnInstanceWithItsOwnSignature()
    {
        var definition = _program.GetMethod(StaticCallKey);
        var signature = MethodSignatureModel.Create(CliValueKind.I8);
        var instance = new CilOperand.MethodInstance(new(definition, Long, [], signature));
        var reader = new MethodTargetReader(_program);

        Assert.Equal(new(definition, definition.Signature), reader.Read(I(0, CilOperation.Call, new CilOperand.Entity(StaticCallKey))));
        Assert.Equal(new(definition, signature), reader.Read(I(0, CilOperation.Call, instance)));
        Assert.Throws<InvalidOperationException>(() => reader.Read(I(0, CilOperation.Call)));
    }
}
