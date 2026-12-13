// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync;

public sealed class RuntimeAsyncInterruptedDropClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("RuntimeAsyncInterruptedDropClassifierTests");
    private static readonly CliTypeIdentity RuntimeType =
        CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "RuntimeAsync", false);
    private static readonly CliTypeIdentity OtherType = CliTypeIdentity.Named(Assembly, "Fixture", "RuntimeAsync", false);

    // Only the lowering's drop, a call of RuntimeAsync.DropInterrupted, is unwind-only: another RuntimeAsync helper, a
    // method of that name on another type, and a call through a virtual call or a function pointer are not.
    [Theory]
    [InlineData("DropInterrupted", true, CilOperation.Call, true)]
    [InlineData("CallDirect", true, CilOperation.Call, false)]
    [InlineData("DropInterrupted", false, CilOperation.Call, false)]
    [InlineData("DropInterrupted", true, CilOperation.CallVirtual, false)]
    [InlineData("DropInterrupted", true, CilOperation.LoadFunction, false)]
    public void OnlyTheDropOfWhatAThrowInterruptedIsUnwindOnly(string name, bool runtimeAsync, CilOperation operation, bool expected)
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, true,
            MethodSignatureModel.Create(CliValueKind.Void), 0);
        var instruction = new CilInstruction(0, 1, operation,
            new CilOperand.MethodInstance(new(definition, runtimeAsync ? RuntimeType : OtherType, [], definition.Signature)));

        Assert.Equal(expected, new RuntimeAsyncInterruptedDropClassifier().IsUnwindOnly(instruction));
    }

    [Fact]
    public void AnInstructionThatCallsNothingIsNotUnwindOnly() =>
        Assert.False(new RuntimeAsyncInterruptedDropClassifier().IsUnwindOnly(
            new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None())));
}
