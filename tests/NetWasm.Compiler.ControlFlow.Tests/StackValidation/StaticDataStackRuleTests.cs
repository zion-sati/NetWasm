// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Constant data of the assembly.
public sealed class StaticDataStackRuleTests
{
    private static readonly FieldDefinitionModel Definition = new FakeProgram().GetField(StaticFieldKey) with { InitialData = [1, 2] };
    private static readonly FieldInstanceModel Field = new(Definition, Long, Long);
    private static readonly CilOperand Data = new CilOperand.ReadOnlySpanData(Field, Long, Long, 1);

    [Fact]
    public void AnArrayIsFilledFromData()
    {
        var empty = Field with { Definition = Definition with { InitialData = [] } };

        Assert.Equal("F4", Apply(CilOperation.InitializeArrayData, "F4 ManagedReference", new CilOperand.ArrayInitializerData(Field)));
        Assert.Equal("invalid: I4 is not ManagedReference", Apply(CilOperation.InitializeArrayData, "I4", new CilOperand.ArrayInitializerData(Field)));
        Assert.Equal("invalid: array initializer data is empty", Apply(CilOperation.InitializeArrayData, "ManagedReference", new CilOperand.ArrayInitializerData(empty)));
        Assert.Equal("invalid: array initializer data is empty", Apply(CilOperation.InitializeArrayData, "ManagedReference", null));
    }

    [Fact]
    public void ASpanIsMadeOverDataAndAnElementRead()
    {
        Assert.Equal("ValueType", Apply(CilOperation.CreateReadOnlySpanFromRva, "", Data));
        Assert.Equal("invalid: RVA span creation metadata is missing", Apply(CilOperation.CreateReadOnlySpanFromRva, "", null));
        Assert.Equal("F4 I8", Apply(CilOperation.LoadStaticDataElement, "F4 I4", Data));
        Assert.Equal("invalid: I8 is not I4", Apply(CilOperation.LoadStaticDataElement, "I8", Data));
        Assert.Equal("invalid: static data element metadata is missing", Apply(CilOperation.LoadStaticDataElement, "I4", null));
    }

    private static string Apply(CilOperation operation, string entry, CilOperand? operand) =>
        Run(new StaticDataStackRule(new ExactValues()), operation, entry, operand);
}
