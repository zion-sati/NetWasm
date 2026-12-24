// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Prefixes, and what may follow them.
public sealed class PrefixStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.Constrained, CilOperation.Call, true)]
    [InlineData(CilOperation.Constrained, CilOperation.CallVirtual, true)]
    [InlineData(CilOperation.Constrained, CilOperation.LoadFunction, true)]
    [InlineData(CilOperation.Constrained, CilOperation.GetObjectType, false)]
    [InlineData(CilOperation.Volatile, CilOperation.LoadField, true)]
    [InlineData(CilOperation.Volatile, CilOperation.StoreField, true)]
    [InlineData(CilOperation.Volatile, CilOperation.LoadStaticField, true)]
    [InlineData(CilOperation.Volatile, CilOperation.StoreStaticField, true)]
    [InlineData(CilOperation.Volatile, CilOperation.LoadObject, true)]
    [InlineData(CilOperation.Volatile, CilOperation.StoreObject, true)]
    [InlineData(CilOperation.Volatile, CilOperation.CopyBlock, true)]
    [InlineData(CilOperation.Volatile, CilOperation.InitializeBlock, true)]
    [InlineData(CilOperation.Volatile, CilOperation.LoadFieldAddress, false)]
    [InlineData(CilOperation.Unaligned, CilOperation.LoadField, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.StoreField, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.LoadStaticField, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.StoreStaticField, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.LoadObject, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.StoreObject, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.CopyBlock, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.InitializeBlock, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.LoadFieldAddress, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.LoadStaticFieldAddress, true)]
    [InlineData(CilOperation.Unaligned, CilOperation.Nop, false)]
    [InlineData(CilOperation.Readonly, CilOperation.LoadArrayElementAddress, true)]
    [InlineData(CilOperation.Readonly, CilOperation.LoadRectangularArrayElementAddress, true)]
    [InlineData(CilOperation.Readonly, CilOperation.LoadArrayElement, false)]
    [InlineData(CilOperation.Readonly, CilOperation.Call, false)]
    public void APrefixStandsRightBeforeWhatItAppliesTo(CilOperation prefix, CilOperation next, bool valid)
    {
        var message = prefix switch
        {
            CilOperation.Constrained => "constrained. must immediately precede call, callvirt or ldftn",
            CilOperation.Volatile => "volatile. must immediately precede a supported memory access",
            CilOperation.Unaligned => "unaligned. must immediately precede a supported memory access",
            _ => "readonly. must immediately precede an array element address load",
        };

        Assert.Equal(valid ? "I4" : "invalid: " + message, Prefix(prefix, I(1, next)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    [InlineData(8, false)]
    public void AnAlignmentIsLessThanEight(int alignment, bool valid) =>
        Assert.Equal(valid ? "I4" : "invalid: unaligned. alignment must be 1, 2, or 4",
            Prefix(CilOperation.Unaligned, I(1, CilOperation.LoadObject), new CilOperand.Index(alignment)));

    // The runtime provides Address on arrays only, and as an instance method.
    [Theory]
    [InlineData(true, "Address", false, true)]
    [InlineData(false, "Address", false, false)]
    [InlineData(true, "Get", false, false)]
    [InlineData(true, "Address", true, false)]
    public void ReadonlyPrecedesAnArraysAddressCall(bool array, string name, bool isStatic, bool valid)
    {
        var method = new FakeProgram().GetMethod(InstanceCallKey) with { Name = name, IsStatic = isStatic };
        var call = new CilOperand.MethodInstance(new(method, array ? CliTypeIdentity.Array(Long, 2) : Long, [], method.Signature));

        Assert.Equal(valid ? "I4" : "invalid: readonly. must immediately precede an array element address load",
            Prefix(CilOperation.Readonly, I(1, CilOperation.Call, call)));
    }

    private static string Prefix(CilOperation prefix, CilInstruction next, CilOperand? operand = null)
    {
        var rule = new PrefixStackRule();
        Assert.Contains(prefix, rule.Operations);
        return Run(rule, "I4", 0, I(0, prefix, operand ?? new CilOperand.Index(1)), next);
    }
}
