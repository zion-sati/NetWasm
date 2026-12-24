// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Constructions.
public sealed class ConstructionStackRuleTests
{
    private readonly FakeProgram _program = new();

    [Fact]
    public void LeavesWhatItConstructs()
    {
        var instance = new MethodInstanceModel(_program.GetMethod(ConstructorKey), Long, [], MethodSignatureModel.Create(CliValueKind.Void));

        Assert.Equal("F4 ManagedReference", Construct(new CilOperand.Entity(ConstructorKey), "F4 I4"));
        Assert.Equal("ValueType", Construct(new CilOperand.Entity(ValueConstructorKey), "I4"));
        Assert.Equal("NativeInt", Construct(new CilOperand.Entity(IntPtrConstructorKey), "I4"));
        Assert.Equal("I8", Construct(new CilOperand.MethodInstance(instance), ""));
    }

    [Fact]
    public void OnlyAnInstanceConstructorConstructs()
    {
        const string Invalid = "invalid: newobj does not target an instance constructor";
        var classConstructor = _program.GetMethod(ConstructorKey) with { IsStatic = true };

        Assert.Equal(Invalid, Construct(new CilOperand.Entity(InstanceCallKey), "I4"));
        Assert.Equal(Invalid, Construct(new CilOperand.MethodInstance(new(classConstructor, Long, [], classConstructor.Signature)), "I4"));
    }

    private string Construct(CilOperand constructor, string entry) =>
        Run(new ConstructionStackRule(_program, new MethodTargetReader(_program), new CountedArguments()), CilOperation.NewObject, entry, constructor);
}
