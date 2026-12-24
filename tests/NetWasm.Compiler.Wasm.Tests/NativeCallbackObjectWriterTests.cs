// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.NativeInterop;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class NativeCallbackObjectWriterTests
{
    [Fact]
    public void EmptyPlanProducesNoSupportObject()
    {
        var writer = CreateWriter();

        Assert.Empty(writer.Write(NativeCallbackPlan.Empty, [], WasmTarget.Wasm32));
        Assert.Empty(writer.Write(NativeCallbackPlan.Empty, [], WasmTarget.Wasm64));
        Assert.Empty(writer.Write(NativeCallbackPlan.Empty, default, WasmTarget.Wasm32));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, 0x7f)]
    [InlineData(WasmTarget.Wasm64, 0x7e)]
    public void WritesVoidCallbackWithNoResultValue(
        WasmTarget target,
        byte addressType)
    {
        var callback = Callback(
            token: 1,
            name: "VoidCallback",
            MethodSignatureModel.Create(CliValueKind.Void));
        var callbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty
            .Add(callback.CanonicalName, callback);
        var plan = NativeAbiTestSupport.CallbackPlanner().Build(
            callbacks,
            callbacks.Keys.ToHashSet(StringComparer.Ordinal),
            17);

        var types = new ObjectReader(
            ObjectFile.Parse(CreateWriter().Write(plan, [], target))[0].Payload);

        Assert.Equal(2u, types.ReadUnsigned());
        Assert.Equal((byte)0x60, types.ReadByte());
        Assert.Equal(0u, types.ReadUnsigned());
        Assert.Equal(0u, types.ReadUnsigned());
        Assert.Equal((byte)0x60, types.ReadByte());
        Assert.Equal(0u, types.ReadUnsigned());
        Assert.Equal(1u, types.ReadUnsigned());
        Assert.Equal(addressType, types.ReadByte());
        types.AssertEnd();
    }

    // Issue 226: a trampoline calls its last argument through the linked function table with
    // the call's C ABI type, both operands relocated by the linker.
    [Theory]
    [InlineData(WasmTarget.Wasm32, 0x7f)]
    [InlineData(WasmTarget.Wasm64, 0x7e)]
    public void WritesTrampolinesThatCallThroughTheLinkedTable(WasmTarget target, byte pointerType)
    {
        var trampoline = new NativeCallTrampoline(
            "netwasm_calli_di",
            WasmFunctionType.Create(CliValueKind.F8, CliValueKind.I4, CliValueKind.NativeInt),
            new(30));

        var sections = ObjectFile.Parse(CreateWriter().Write(NativeCallbackPlan.Empty, [trampoline], target));

        Assert.Equal([1, 2, 3, 10, 0, 0], sections.Take(6).Select(section => section.Id));
        var types = new ObjectReader(sections[0].Payload);
        Assert.Equal(2u, types.ReadUnsigned());
        Assert.Equal(new byte[] { 0x60, 2, 0x7f, pointerType, 1, 0x7c }, types.ReadBytes(6));
        Assert.Equal(new byte[] { 0x60, 1, 0x7f, 1, 0x7c }, types.ReadBytes(5));
        types.AssertEnd();
        var imports = new ObjectReader(sections[1].Payload);
        Assert.Equal(2u, imports.ReadUnsigned());
        Assert.Equal(("env", "__linear_memory"), (imports.ReadString(), imports.ReadString()));
        imports.ReadBytes(3);
        Assert.Equal(("env", "__indirect_function_table"), (imports.ReadString(), imports.ReadString()));
        Assert.Equal((byte)1, imports.ReadByte());
        Assert.Equal(new byte[] { 0x70, target == WasmTarget.Wasm64 ? (byte)4 : (byte)0, 1 }, imports.ReadBytes(3));
        imports.AssertEnd();
        Assert.Equal(new byte[] { 1, 0 }, sections[2].Payload);
        var code = new ObjectReader(sections[3].Payload);
        Assert.Equal(1u, code.ReadUnsigned());
        Assert.Equal(17u, code.ReadUnsigned());
        var body = code.Position;
        Assert.Equal(new byte[] { 0, 0x20, 0, 0x20, 1, 0x11 }, code.ReadBytes(6));
        Assert.Equal(new byte[] { 0x80, 0x80, 0x80, 0x80, 0, 0x80, 0x80, 0x80, 0x80, 0, 0x0b }, code.ReadBytes(11));
        code.AssertEnd();
        var linking = new ObjectReader(sections[4].Payload);
        Assert.Equal(2u, linking.ReadUnsigned());
        Assert.Equal((byte)8, linking.ReadByte());
        linking.ReadUnsigned();
        Assert.Equal(2u, linking.ReadUnsigned());
        Assert.Equal(new byte[] { 0, 0, 0 }, linking.ReadBytes(3));
        Assert.Equal("netwasm_calli_di", linking.ReadString());
        Assert.Equal(new byte[] { 5, 0x10, 0 }, linking.ReadBytes(3));
        linking.AssertEnd();
        var relocations = new ObjectReader(sections[5].Payload);
        Assert.Equal(3u, relocations.ReadUnsigned());
        Assert.Equal(2u, relocations.ReadUnsigned());
        // The call's type is type 1; the table is symbol 1.
        Assert.Equal((6, body + 6, 1u), (relocations.ReadByte(), (int)relocations.ReadUnsigned(), relocations.ReadUnsigned()));
        Assert.Equal((20, body + 11, 1u), (relocations.ReadByte(), (int)relocations.ReadUnsigned(), relocations.ReadUnsigned()));
        relocations.AssertEnd();
    }

    // An asking trampoline gets the function a negative pointer stands for from its finder, one of the object's callback imports,
    // and calls it with every argument, the pointer too, as its own type. It calls any other pointer without it.
    [Theory]
    [InlineData(WasmTarget.Wasm32, CliValueKind.Void, 0x40, 0x41, 0x48)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.F8, 0x7c, 0x42, 0x53)]
    public void AnAskingTrampolineCallsTheFunctionADelegatesPointerStandsFor(
        WasmTarget target, CliValueKind result, byte blockType, byte constant, byte lessThan)
    {
        var plan = CreatePlan();
        var trampoline = new NativeCallTrampoline(
            "netwasm_calli_i",
            WasmFunctionType.Create(result, CliValueKind.I4, CliValueKind.NativeInt),
            new(40))
        { DelegateStubFinder = plan.Methods[1].RuntimeImportSymbol };

        var sections = ObjectFile.Parse(CreateWriter().Write(plan, [trampoline], target));

        var code = sections.Single(section => section.Id == 10).Payload;
        byte[] padding = [0x80, 0x80, 0x80, 0x80, 0];
        byte[] arguments = [0x20, 0, 0x20, 1];
        byte[] body = [0, 0x20, 1, constant, 0, lessThan, 0x04, blockType, .. arguments, 0x20, 1, 0x10, .. padding,
            0x11, .. padding, .. padding, 0x05,
            .. arguments, 0x11, .. padding, .. padding, 0x0b, 0x0b];
        Assert.Equal([(byte)body.Length, .. body], code[^(body.Length + 1)..]);
        var relocations = new ObjectReader(sections.Single(section => section.Name == "reloc.CODE").Payload);
        relocations.ReadUnsigned();
        var entries = Enumerable.Range(0, (int)relocations.ReadUnsigned())
            .Select(_ => (Kind: relocations.ReadByte(), Offset: (int)relocations.ReadUnsigned(), Symbol: relocations.ReadUnsigned()))
            .ToArray();
        var start = code.Length - body.Length;
        var ownType = (uint)plan.Methods.Length + 1;
        var table = entries[^1].Symbol;
        Assert.Equal([(0, start + 15, 1u), (6, start + 21, ownType), (20, start + 26, table), (6, start + 37, ownType + 1), (20, start + 42, table)],
            entries[^5..]);
    }

    [Fact]
    public void AFinderThatIsNoCallbackIsRejected()
    {
        var trampoline = new NativeCallTrampoline(
            "netwasm_calli_v", WasmFunctionType.Create(CliValueKind.Void, CliValueKind.NativeInt), new(40))
        { DelegateStubFinder = "missing" };

        Assert.Throws<CompilerException>(() => CreateWriter().Write(CreatePlan(), [trampoline], WasmTarget.Wasm32));
    }

    // Trampolines follow the getters: their types after the getter's, their functions and symbols
    // after the getters', and the one table import serves both.
    [Fact]
    public void PlacesTrampolinesAfterTheCallbackGetters()
    {
        var plan = CreatePlan();
        var trampoline = new NativeCallTrampoline(
            "netwasm_calli_v",
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.NativeInt),
            new(40));

        var sections = ObjectFile.Parse(CreateWriter().Write(plan, [trampoline], WasmTarget.Wasm32));

        var types = new ObjectReader(sections[0].Payload);
        Assert.Equal((uint)(plan.Methods.Length + 1 + 2), types.ReadUnsigned());
        var imports = new ObjectReader(sections[1].Payload);
        Assert.Equal((uint)(plan.Methods.Length + 2), imports.ReadUnsigned());
        var functions = new ObjectReader(sections[2].Payload);
        var named = plan.Methods.Count(callback => callback.IsNamed);
        Assert.Equal((uint)(named + plan.AddressedMethods.Length + 1), functions.ReadUnsigned());
        for (var index = 0; index < named + plan.AddressedMethods.Length; index++)
        {
            functions.ReadUnsigned();
        }
        Assert.Equal((uint)(plan.Methods.Length + 1), functions.ReadUnsigned());
        functions.AssertEnd();
        var linking = System.Text.Encoding.UTF8.GetString(sections[5].Payload);
        Assert.True(linking.IndexOf("netwasm_calli_v", StringComparison.Ordinal) >
            linking.IndexOf(plan.AddressedMethods[^1].GetterName!, StringComparison.Ordinal));
    }

    [Fact]
    public void RejectsInvalidInputs()
    {
        var writer = CreateWriter();

        Assert.Throws<ArgumentNullException>(() =>
            writer.Write(null!, [], WasmTarget.Wasm32));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            writer.Write(NativeCallbackPlan.Empty, [], (WasmTarget)42));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, 1, 5, false)]
    [InlineData(WasmTarget.Wasm64, 18, 10, true)]
    public void WritesDeterministicLinkerOwnedCallbackObject(
        WasmTarget target,
        byte relocationKind,
        int paddedAddressWidth,
        bool expectsMemory64Feature)
    {
        var callbacks = CreatePlan();
        var writer = CreateWriter();

        var first = writer.Write(callbacks, [], target);
        var second = writer.Write(callbacks, [], target);

        Assert.Equal(first, second);
        var sections = ObjectFile.Parse(first);
        Assert.Equal([1, 2, 3, 9, 10, 0, 0],
            sections.Take(7).Select(section => section.Id));
        Assert.Equal(expectsMemory64Feature ? 8 : 7, sections.Count);
        Assert.Equal("linking", sections[5].Name);
        Assert.Equal("reloc.CODE", sections[6].Name);
        Assert.Equal(
            expectsMemory64Feature ? "target_features" : null,
            sections.ElementAtOrDefault(7)?.Name);

        AssertTypes(sections[0].Payload, target);
        AssertImports(sections[1].Payload, callbacks, target);
        AssertFunctionTypes(sections[2].Payload);
        AssertElements(sections[3].Payload, target);
        var relocationOffsets = AssertCode(
            sections[4].Payload,
            target,
            paddedAddressWidth);
        AssertSymbols(sections[5].Payload, callbacks);
        AssertRelocations(
            sections[6].Payload,
            relocationKind,
            relocationOffsets);
        if (expectsMemory64Feature)
        {
            AssertTargetFeatures(sections[7].Payload);
        }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void WritesNamedOnlyObjectWithoutGetterTableOrElement(
        WasmTarget target,
        bool expectsMemory64Feature)
    {
        var callback = Callback(
            token: 1,
            name: "NamedCallback",
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4),
            entryPoint: "named_entry");
        var callbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty
            .Add(callback.CanonicalName, callback);
        var plan = NativeAbiTestSupport.CallbackPlanner().Build(
            callbacks,
            ImmutableHashSet<string>.Empty,
            17);

        var sections = ObjectFile.Parse(CreateWriter().Write(plan, [], target));

        Assert.Equal(expectsMemory64Feature
                ? [1, 2, 3, 10, 0, 0, 0]
                : [1, 2, 3, 10, 0, 0],
            sections.Select(section => (int)section.Id).ToArray());
        Assert.Equal("linking", sections[4].Name);
        Assert.Equal("reloc.CODE", sections[5].Name);
        Assert.Equal(
            expectsMemory64Feature ? "target_features" : null,
            sections.ElementAtOrDefault(6)?.Name);

        var types = new ObjectReader(sections[0].Payload);
        Assert.Equal(1u, types.ReadUnsigned());
        Assert.Equal((byte)0x60, types.ReadByte());
        Assert.Equal(1u, types.ReadUnsigned());
        Assert.Equal((byte)0x7f, types.ReadByte());
        Assert.Equal(1u, types.ReadUnsigned());
        Assert.Equal((byte)0x7f, types.ReadByte());
        types.AssertEnd();

        var imports = new ObjectReader(sections[1].Payload);
        Assert.Equal(2u, imports.ReadUnsigned());
        Assert.Equal(RuntimeAbi.ApplicationModule, imports.ReadString());
        Assert.Equal("named_entry", imports.ReadString());
        Assert.Equal((byte)0, imports.ReadByte());
        Assert.Equal(0u, imports.ReadUnsigned());
        Assert.Equal("env", imports.ReadString());
        Assert.Equal("__linear_memory", imports.ReadString());
        Assert.Equal((byte)2, imports.ReadByte());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)4 : (byte)0,
            imports.ReadByte());
        Assert.Equal(0u, imports.ReadUnsigned());
        imports.AssertEnd();

        var functions = new ObjectReader(sections[2].Payload);
        Assert.Equal(1u, functions.ReadUnsigned());
        Assert.Equal(0u, functions.ReadUnsigned());
        functions.AssertEnd();

        var code = new ObjectReader(sections[3].Payload);
        Assert.Equal(1u, code.ReadUnsigned());
        Assert.Equal(10u, code.ReadUnsigned());
        Assert.Equal((byte)0, code.ReadByte());
        Assert.Equal((byte)0x20, code.ReadByte());
        Assert.Equal((byte)0, code.ReadByte());
        Assert.Equal((byte)0x10, code.ReadByte());
        var relocationOffset = code.Position;
        Assert.Equal([0x80, 0x80, 0x80, 0x80, 0x00], code.ReadBytes(5));
        Assert.Equal((byte)0x0b, code.ReadByte());
        code.AssertEnd();

        var symbols = new ObjectReader(sections[4].Payload);
        Assert.Equal(2u, symbols.ReadUnsigned());
        Assert.Equal((byte)8, symbols.ReadByte());
        var symbolSubsectionLength = symbols.ReadUnsigned();
        var symbolSubsectionEnd = symbols.Position + checked((int)symbolSubsectionLength);
        Assert.Equal(2u, symbols.ReadUnsigned());
        Assert.Equal((byte)0, symbols.ReadByte());
        Assert.Equal((byte)0x50, symbols.ReadByte());
        Assert.Equal(0u, symbols.ReadUnsigned());
        Assert.Equal(plan.Methods[0].RuntimeImportSymbol, symbols.ReadString());
        Assert.Equal((byte)0, symbols.ReadByte());
        Assert.Equal((byte)0, symbols.ReadByte());
        Assert.Equal(1u, symbols.ReadUnsigned());
        Assert.Equal("named_entry", symbols.ReadString());
        Assert.Equal(symbolSubsectionEnd, symbols.Position);
        symbols.AssertEnd();

        var relocations = new ObjectReader(sections[5].Payload);
        Assert.Equal(3u, relocations.ReadUnsigned());
        Assert.Equal(1u, relocations.ReadUnsigned());
        Assert.Equal((byte)0, relocations.ReadByte());
        Assert.Equal((uint)relocationOffset, relocations.ReadUnsigned());
        Assert.Equal(0u, relocations.ReadUnsigned());
        relocations.AssertEnd();
        if (expectsMemory64Feature)
        {
            AssertTargetFeatures(sections[6].Payload);
        }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, 1, 5)]
    [InlineData(WasmTarget.Wasm64, 18, 10)]
    public void NamedAddressTargetsDefinedBridgeFromTableAndGetter(
        WasmTarget target,
        byte tableRelocationKind,
        int paddedAddressWidth)
    {
        var callback = Callback(
            token: 1,
            name: "NamedCallback",
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4),
            entryPoint: "named_entry");
        var callbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty
            .Add(callback.CanonicalName, callback);
        var plan = NativeAbiTestSupport.CallbackPlanner().Build(
            callbacks,
            ImmutableHashSet.Create(StringComparer.Ordinal, callback.CanonicalName),
            17);

        var sections = ObjectFile.Parse(CreateWriter().Write(plan, [], target));

        Assert.Equal([1, 2, 3, 9, 10, 0, 0],
            sections.Take(7).Select(section => (int)section.Id));
        var functions = new ObjectReader(sections[2].Payload);
        Assert.Equal(2u, functions.ReadUnsigned());
        Assert.Equal(0u, functions.ReadUnsigned());
        Assert.Equal(1u, functions.ReadUnsigned());
        functions.AssertEnd();

        var elements = new ObjectReader(sections[3].Payload);
        Assert.Equal(1u, elements.ReadUnsigned());
        Assert.Equal((byte)0, elements.ReadByte());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)0x42 : (byte)0x41,
            elements.ReadByte());
        Assert.Equal((byte)0, elements.ReadByte());
        Assert.Equal((byte)0x0b, elements.ReadByte());
        Assert.Equal(1u, elements.ReadUnsigned());
        Assert.Equal(1u, elements.ReadUnsigned());
        elements.AssertEnd();

        var code = new ObjectReader(sections[4].Payload);
        Assert.Equal(2u, code.ReadUnsigned());
        Assert.Equal(10u, code.ReadUnsigned());
        Assert.Equal((byte)0, code.ReadByte());
        Assert.Equal((byte)0x20, code.ReadByte());
        Assert.Equal((byte)0, code.ReadByte());
        Assert.Equal((byte)0x10, code.ReadByte());
        var bridgeRelocationOffset = code.Position;
        AssertPaddedZero(code, 5);
        Assert.Equal((byte)0x0b, code.ReadByte());
        Assert.Equal((uint)(3 + paddedAddressWidth), code.ReadUnsigned());
        Assert.Equal((byte)0, code.ReadByte());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)0x42 : (byte)0x41,
            code.ReadByte());
        var getterRelocationOffset = code.Position;
        AssertPaddedZero(code, paddedAddressWidth);
        Assert.Equal((byte)0x0b, code.ReadByte());
        code.AssertEnd();

        var symbols = new ObjectReader(sections[5].Payload);
        Assert.Equal(2u, symbols.ReadUnsigned());
        Assert.Equal((byte)8, symbols.ReadByte());
        var symbolSubsectionLength = symbols.ReadUnsigned();
        var symbolSubsectionEnd = symbols.Position + checked((int)symbolSubsectionLength);
        Assert.Equal(4u, symbols.ReadUnsigned());
        AssertFunctionSymbol(symbols, 0x50, 0, plan.Methods[0].RuntimeImportSymbol);
        AssertFunctionSymbol(symbols, 0x00, 1, "named_entry");
        AssertFunctionSymbol(symbols, 0x00, 2, "__netwasm_callback_address_0");
        Assert.Equal((byte)5, symbols.ReadByte());
        Assert.Equal((byte)0x10, symbols.ReadByte());
        Assert.Equal(0u, symbols.ReadUnsigned());
        Assert.Equal(symbolSubsectionEnd, symbols.Position);
        symbols.AssertEnd();

        var relocations = new ObjectReader(sections[6].Payload);
        Assert.Equal(4u, relocations.ReadUnsigned());
        Assert.Equal(2u, relocations.ReadUnsigned());
        Assert.Equal((byte)0, relocations.ReadByte());
        Assert.Equal((uint)bridgeRelocationOffset, relocations.ReadUnsigned());
        Assert.Equal(0u, relocations.ReadUnsigned());
        Assert.Equal(tableRelocationKind, relocations.ReadByte());
        Assert.Equal((uint)getterRelocationOffset, relocations.ReadUnsigned());
        Assert.Equal(1u, relocations.ReadUnsigned());
        relocations.AssertEnd();
    }

    private static NativeCallbackObjectWriter CreateWriter()
    {
        var unsigned = new UnsignedLeb128Encoder();
        return new(
            unsigned,
            new Utf8StringEncoder(unsigned),
            new WasmSectionWriter(unsigned),
            static buffer => new WasmBinaryWriter(buffer));
    }

    private static NativeCallbackPlan CreatePlan()
    {
        var integer = Callback(
            token: 1,
            name: "IntegerCallback",
            MethodSignatureModel.Create(
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.NativeInt));
        var floating = Callback(
            token: 2,
            name: "FloatingCallback",
            MethodSignatureModel.Create(CliValueKind.F8, CliValueKind.F8));
        var callbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty
            .Add(floating.CanonicalName, floating)
            .Add(integer.CanonicalName, integer);
        return NativeAbiTestSupport.CallbackPlanner().Build(
            callbacks,
            callbacks.Keys.ToHashSet(StringComparer.Ordinal),
            17);
    }

    private static MethodInstanceModel Callback(
        int token,
        string name,
        MethodSignatureModel signature,
        string? entryPoint = null)
    {
        var assembly = new AssemblyIdentity("Callbacks");
        var definition = new MethodDefinitionModel(
            new(assembly, token),
            new(assembly, 100),
            name,
            true,
            signature,
            token)
        {
            NativeCallback = new([], entryPoint, false, false),
        };
        return new(
            definition,
            CliTypeIdentity.Named(assembly, "Tests", "Callbacks", false),
            [],
            signature);
    }

    private static void AssertTypes(byte[] payload, WasmTarget target)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(3u, reader.ReadUnsigned());
        Assert.Equal((byte)0x60, reader.ReadByte());
        Assert.Equal(2u, reader.ReadUnsigned());
        Assert.Equal((byte)0x7f, reader.ReadByte());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)0x7e : (byte)0x7f,
            reader.ReadByte());
        Assert.Equal(1u, reader.ReadUnsigned());
        Assert.Equal((byte)0x7f, reader.ReadByte());

        Assert.Equal((byte)0x60, reader.ReadByte());
        Assert.Equal(1u, reader.ReadUnsigned());
        Assert.Equal((byte)0x7c, reader.ReadByte());
        Assert.Equal(1u, reader.ReadUnsigned());
        Assert.Equal((byte)0x7c, reader.ReadByte());

        Assert.Equal((byte)0x60, reader.ReadByte());
        Assert.Equal(0u, reader.ReadUnsigned());
        Assert.Equal(1u, reader.ReadUnsigned());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)0x7e : (byte)0x7f,
            reader.ReadByte());
        reader.AssertEnd();
    }

    private static void AssertImports(
        byte[] payload,
        NativeCallbackPlan callbacks,
        WasmTarget target)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(4u, reader.ReadUnsigned());
        for (var index = 0; index < callbacks.Methods.Length; index++)
        {
            Assert.Equal(RuntimeAbi.ApplicationModule, reader.ReadString());
            Assert.Equal(callbacks.Methods[index].ThunkExportName, reader.ReadString());
            Assert.Equal((byte)0, reader.ReadByte());
            Assert.Equal((uint)index, reader.ReadUnsigned());
        }

        Assert.Equal("env", reader.ReadString());
        Assert.Equal("__linear_memory", reader.ReadString());
        Assert.Equal((byte)2, reader.ReadByte());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)4 : (byte)0,
            reader.ReadByte());
        Assert.Equal(0u, reader.ReadUnsigned());

        Assert.Equal("env", reader.ReadString());
        Assert.Equal("__indirect_function_table", reader.ReadString());
        Assert.Equal((byte)1, reader.ReadByte());
        Assert.Equal((byte)0x70, reader.ReadByte());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)4 : (byte)0,
            reader.ReadByte());
        Assert.Equal(1u, reader.ReadUnsigned());
        reader.AssertEnd();
    }

    private static void AssertFunctionTypes(byte[] payload)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(2u, reader.ReadUnsigned());
        Assert.Equal(2u, reader.ReadUnsigned());
        Assert.Equal(2u, reader.ReadUnsigned());
        reader.AssertEnd();
    }

    private static void AssertElements(byte[] payload, WasmTarget target)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(1u, reader.ReadUnsigned());
        Assert.Equal((byte)0, reader.ReadByte());
        Assert.Equal(target == WasmTarget.Wasm64 ? (byte)0x42 : (byte)0x41,
            reader.ReadByte());
        Assert.Equal((byte)0, reader.ReadByte());
        Assert.Equal((byte)0x0b, reader.ReadByte());
        Assert.Equal(2u, reader.ReadUnsigned());
        Assert.Equal(0u, reader.ReadUnsigned());
        Assert.Equal(1u, reader.ReadUnsigned());
        reader.AssertEnd();
    }

    private static int[] AssertCode(
        byte[] payload,
        WasmTarget target,
        int paddedAddressWidth)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(2u, reader.ReadUnsigned());
        var offsets = new int[2];
        for (var index = 0; index < offsets.Length; index++)
        {
            Assert.Equal((uint)(3 + paddedAddressWidth), reader.ReadUnsigned());
            Assert.Equal((byte)0, reader.ReadByte());
            Assert.Equal(target == WasmTarget.Wasm64 ? (byte)0x42 : (byte)0x41,
                reader.ReadByte());
            offsets[index] = reader.Position;
            for (var byteIndex = 1; byteIndex < paddedAddressWidth; byteIndex++)
            {
                Assert.Equal((byte)0x80, reader.ReadByte());
            }
            Assert.Equal((byte)0, reader.ReadByte());
            Assert.Equal((byte)0x0b, reader.ReadByte());
        }
        reader.AssertEnd();
        return offsets;
    }

    private static void AssertSymbols(byte[] payload, NativeCallbackPlan callbacks)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(2u, reader.ReadUnsigned());
        Assert.Equal((byte)8, reader.ReadByte());
        var subsectionLength = reader.ReadUnsigned();
        var subsectionEnd = reader.Position + checked((int)subsectionLength);
        Assert.Equal(5u, reader.ReadUnsigned());
        for (var index = 0; index < callbacks.Methods.Length; index++)
        {
            Assert.Equal((byte)0, reader.ReadByte());
            Assert.Equal((byte)0x50, reader.ReadByte());
            Assert.Equal((uint)index, reader.ReadUnsigned());
            Assert.Equal(callbacks.Methods[index].NativeSymbol, reader.ReadString());
        }
        for (var index = 0; index < callbacks.Methods.Length; index++)
        {
            Assert.Equal((byte)0, reader.ReadByte());
            Assert.Equal((byte)0, reader.ReadByte());
            Assert.Equal((uint)(callbacks.Methods.Length + index), reader.ReadUnsigned());
            Assert.Equal(callbacks.Methods[index].GetterName, reader.ReadString());
        }
        Assert.Equal((byte)5, reader.ReadByte());
        Assert.Equal((byte)0x10, reader.ReadByte());
        Assert.Equal(0u, reader.ReadUnsigned());
        Assert.Equal(subsectionEnd, reader.Position);
        reader.AssertEnd();
    }

    private static void AssertRelocations(
        byte[] payload,
        byte expectedKind,
        int[] expectedOffsets)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(4u, reader.ReadUnsigned());
        Assert.Equal(2u, reader.ReadUnsigned());
        for (var index = 0; index < expectedOffsets.Length; index++)
        {
            Assert.Equal(expectedKind, reader.ReadByte());
            Assert.Equal((uint)expectedOffsets[index], reader.ReadUnsigned());
            Assert.Equal((uint)index, reader.ReadUnsigned());
        }
        reader.AssertEnd();
    }

    private static void AssertTargetFeatures(byte[] payload)
    {
        var reader = new ObjectReader(payload);
        Assert.Equal(1u, reader.ReadUnsigned());
        Assert.Equal((byte)0x2b, reader.ReadByte());
        Assert.Equal("memory64", reader.ReadString());
        reader.AssertEnd();
    }

    private static void AssertFunctionSymbol(
        ObjectReader reader,
        byte flags,
        uint index,
        string name)
    {
        Assert.Equal((byte)0, reader.ReadByte());
        Assert.Equal(flags, reader.ReadByte());
        Assert.Equal(index, reader.ReadUnsigned());
        Assert.Equal(name, reader.ReadString());
    }

    private static void AssertPaddedZero(ObjectReader reader, int width)
    {
        for (var index = 1; index < width; index++)
        {
            Assert.Equal((byte)0x80, reader.ReadByte());
        }
        Assert.Equal((byte)0, reader.ReadByte());
    }

    private sealed record ObjectSection(byte Id, string? Name, byte[] Payload);

    private static class ObjectFile
    {
        public static List<ObjectSection> Parse(byte[] bytes)
        {
            var reader = new ObjectReader(bytes);
            Assert.Equal(
                new byte[] { 0, 97, 115, 109, 1, 0, 0, 0 },
                reader.ReadBytes(8));
            var sections = new List<ObjectSection>();
            while (!reader.End)
            {
                var id = reader.ReadByte();
                var size = reader.ReadUnsigned();
                var payload = reader.ReadBytes(checked((int)size));
                if (id != 0)
                {
                    sections.Add(new(id, null, payload));
                    continue;
                }
                var custom = new ObjectReader(payload);
                var name = custom.ReadString();
                sections.Add(new(id, name, custom.ReadRemaining()));
            }
            return sections;
        }
    }

    private sealed class ObjectReader(byte[] bytes)
    {
        public int Position { get; private set; }
        public bool End => Position == bytes.Length;

        public byte ReadByte()
        {
            Assert.True(Position < bytes.Length);
            return bytes[Position++];
        }

        public uint ReadUnsigned()
        {
            uint value = 0;
            var shift = 0;
            while (true)
            {
                var current = ReadByte();
                value |= (uint)(current & 0x7f) << shift;
                if ((current & 0x80) == 0)
                {
                    return value;
                }
                shift += 7;
                Assert.True(shift < 35);
            }
        }

        public string ReadString() =>
            System.Text.Encoding.UTF8.GetString(
                ReadBytes(checked((int)ReadUnsigned())));

        public byte[] ReadBytes(int length)
        {
            Assert.InRange(length, 0, bytes.Length - Position);
            var result = bytes.AsSpan(Position, length).ToArray();
            Position += length;
            return result;
        }

        public byte[] ReadRemaining() => ReadBytes(bytes.Length - Position);

        public void AssertEnd() => Assert.Equal(bytes.Length, Position);
    }
}
