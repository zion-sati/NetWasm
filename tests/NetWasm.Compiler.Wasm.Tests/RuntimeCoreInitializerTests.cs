// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Support;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class RuntimeCoreInitializerTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, WasmOpcodes.I32Constant)]
    [InlineData(WasmTarget.Wasm64, WasmOpcodes.I64Constant)]
    public void InitializesRuntimeCoreAtTargetAddressWidth(
        WasmTarget target,
        byte addressOpcode)
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        IRuntimeCoreInitializer initializer =
            EmitterTestSupport.CreateRuntimeCoreInitializer(layouts, imports);
        var code = new GeneratedFunctionWriterFactory().Create();

        initializer.Initialize(code, 512, PatchReserve.None);

        var bytes = code.Snapshots.Read();
        Assert.Equal(addressOpcode, bytes[0]);
        Assert.Contains(
            (byte)imports.Resolve(RuntimeImportSymbol.Initialize),
            bytes);
    }

    [Fact]
    public void CapacityIncludesConstructedValueAndMetadataTypeDescriptors()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var layouts = new RecordingLayoutProvider();
        var initializer = new RuntimeCoreInitializer(
            new FixedDescriptorSource(),
            imports,
            new AddressInstructionEmitter(layouts));
        var code = new GeneratedFunctionWriterFactory().Create();

        ((IRuntimeCoreInitializer)initializer).Initialize(code, 512, PatchReserve.None);

        Assert.Contains((byte)12, code.Snapshots.Read());
    }

    // The caller tests it (IRuntimeCoreInitializer), so nothing follows the call.
    [Fact]
    public void TheRuntimesAnswerStaysOnTheStack()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var code = new GeneratedFunctionWriterFactory().Create();

        EmitterTestSupport.CreateRuntimeCoreInitializer(new RecordingLayoutProvider(), imports).Initialize(code, 512, PatchReserve.None);

        Assert.Equal(
            [WasmOpcodes.Call, (byte)imports.Resolve(RuntimeImportSymbol.Initialize)],
            code.Snapshots.Read()[^2..]);
    }

    // The runtime's type table holds the type IDs patches add besides the module's own.
    [Fact]
    public void TheTypeCapacityIncludesWhatPatchesMayAdd()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var layouts = new RecordingLayoutProvider();
        var initializer = new RuntimeCoreInitializer(new FixedDescriptorSource(), imports, new AddressInstructionEmitter(layouts));
        var code = new GeneratedFunctionWriterFactory().Create();

        initializer.Initialize(code, 512, new PatchReserve(0, TypeIds: 20));

        Assert.Contains((byte)32, code.Snapshots.Read());
        Assert.Throws<ArgumentNullException>("reserve", () => initializer.Initialize(code, 512, null!));
    }

    private sealed class FixedDescriptorSource : ITypeDescriptorSource
    {
        private static readonly CliTypeIdentity ValueType = CliTypeIdentity.Named(
            new AssemblyIdentity("Test"),
            "Test",
            "Value",
            isValueType: true);

        public ImmutableArray<TypeDescriptorLayout> TypeDescriptors => [];

        public ImmutableArray<ConstructedTypeDescriptorLayout>
            ConstructedTypeDescriptors => [new(ValueType, 7, 0, 4, [], null)];

        public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors =>
            [new(ValueType, 9, 4, 4, [])];

        public ImmutableArray<MetadataTypeDescriptorLayout> MetadataTypeDescriptors =>
            [new(CliTypeIdentity.ScopedGenericParameter("owner", false, 0), 11)];
    }
}
