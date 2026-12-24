// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncTypesTests
{
    [Theory]
    [InlineData("ValueTask", true, true)]
    [InlineData("ValueTask`1", true, true)]
    [InlineData("ConfiguredValueTaskAwaitable", true, false)]
    [InlineData("ConfiguredValueTaskAwaitable`1", true, false)]
    [InlineData("Task", false, false)]
    public void TellsValueTasksAndTheirConfigurationsApart(string name, bool shape, bool valueTask)
    {
        var space = name.StartsWith("Configured", System.StringComparison.Ordinal)
            ? "System.Runtime.CompilerServices"
            : "System.Threading.Tasks";
        var type = name.EndsWith("`1", System.StringComparison.Ordinal)
            ? CliTypeIdentity.GenericInstantiation(Struct(name, space), [Integer])
            : Struct(name, space);

        Assert.Equal(shape, RuntimeAsyncTypes.IsValueTaskShape(type));
        Assert.Equal(valueTask, RuntimeAsyncTypes.IsValueTask(type));
    }

    [Fact]
    public void GivesAPointerANativeIntegerSlotAndOtherTypesTheirOwn()
    {
        var native = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
        var modified = CliTypeIdentity.Modified(Integer, Class("IsVolatile"), isRequired: true);

        Assert.Equal(Integer, RuntimeAsyncTypes.Slot(modified));
        Assert.Equal(native, RuntimeAsyncTypes.Slot(CliTypeIdentity.UnmanagedPointer(Integer)));
        Assert.Equal(Class("Color"), RuntimeAsyncTypes.Slot(Class("Color")));
    }

    [Theory]
    [InlineData(CliValueKind.I4, false, false)]
    [InlineData(CliValueKind.I8, false, false)]
    [InlineData(CliValueKind.F4, false, false)]
    [InlineData(CliValueKind.F8, false, false)]
    [InlineData(CliValueKind.NativeInt, false, false)]
    [InlineData(CliValueKind.V128, false, false)]
    [InlineData(CliValueKind.ValueType, true, false)]
    [InlineData(CliValueKind.ManagedReference, true, true)]
    public void TellsWhatCanKeepAnObjectAlive(CliValueKind kind, bool holds, bool reference)
    {
        var type = kind == CliValueKind.ValueType ? Struct("Point") : CliTypeIdentity.FromStackKind(kind);

        Assert.Equal(holds, RuntimeAsyncTypes.HoldsReferences(type));
        Assert.Equal(reference, RuntimeAsyncTypes.IsReference(type));
    }

    // A type parameter may be either, so it is cleared as a struct is.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreatsATypeParameterAsHoldingReferencesWithoutBeingOne(bool ofMethod)
    {
        var type = CliTypeIdentity.GenericParameter(ofMethod, 0);

        Assert.True(RuntimeAsyncTypes.HoldsReferences(type));
        Assert.False(RuntimeAsyncTypes.IsReference(type));
    }
}
