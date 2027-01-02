// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitFingerprintTests
{
    [Fact]
    public void EqualContentFingerprintsEquallyAndAnyFieldChangesIt()
    {
        var layout = new ObjectLayout(7, 24, [8, 16]) { LastSubtypeId = Numbers.LastSubtype(9) };

        Assert.Equal(Of(layout), Of(layout with { ReferenceOffsets = [8, 16] }));
        Assert.NotEqual(Of(layout), Of(layout with { TypeId = Numbers.Type(8) }));
        Assert.NotEqual(Of(layout), Of(layout with { LastSubtypeId = Numbers.LastSubtype(10) }));
        Assert.NotEqual(Of(layout), Of(layout with { Size = 32 }));
        Assert.NotEqual(Of(layout), Of(layout with { ReferenceOffsets = [8] }));
    }

    [Fact]
    public void LengthPrefixesKeepAdjacentValuesApart()
    {
        var joined = new UnitFingerprintBuilder();
        joined.Add("ab");
        joined.Add("c");
        var split = new UnitFingerprintBuilder();
        split.Add("a");
        split.Add("bc");
        var absent = new UnitFingerprintBuilder();
        absent.Add((string?)null);
        var empty = new UnitFingerprintBuilder();
        empty.Add("");

        Assert.NotEqual(joined.Finish(), split.Finish());
        Assert.NotEqual(absent.Finish(), empty.Finish());
        Assert.Equal(new UnitFingerprintBuilder().Finish(), new UnitFingerprintBuilder().Finish());
    }

    // An instruction fingerprints by its operand's kind and value; every kind has a form, so
    // no two instructions differing only in operand fingerprint alike.
    [Fact]
    public void EveryOperandKindFingerprintsApart()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EmitterTestSupport.EntryKey);
        var type = CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", "Type", isValueType: false);
        var instance = new MethodInstanceModel(method, type, [], method.Signature);
        var definition = new FieldDefinitionModel(new(EmitterTestSupport.Assembly, 0x04000001), method.Key, "Data", type, true)
        {
            InitialData = [1, 2, 3, 4],
        };
        var field = new FieldInstanceModel(definition, type, type);
        CilOperand[] operands =
        [
            new CilOperand.None(), new CilOperand.ConstantI4(1), new CilOperand.ConstantI8(1), new CilOperand.ConstantF4(1),
            new CilOperand.ConstantF8(1), new CilOperand.Index(1), new CilOperand.BranchTarget(1),
            new CilOperand.Entity(method.Key), new CilOperand.MethodInstance(instance),
            new CilOperand.FieldInstance(field), new CilOperand.TypeIdentity(type), new CilOperand.ExactType(type),
            new CilOperand.CallSite(method.Signature), new CilOperand.NumericConversion(32, false, true, false, false),
            new CilOperand.UserString("text"), new CilOperand.ArrayInitializerData(field),
            new CilOperand.ReadOnlySpanData(field, type, type, 4), new CilOperand.NeverRuns(),
            new CilOperand.VectorBytes(0x0706050403020100, 0x0f0e0d0c0b0a0908),
        ];
        // A body holds no switch, so its table is no operand a unit fingerprints.
        var kinds = typeof(CilOperand).GetNestedTypes()
            .Where(nested => nested.IsSubclassOf(typeof(CilOperand)) && nested != typeof(CilOperand.SwitchTargets));

        Assert.Equal(kinds.Order(Comparer<Type>.Create((a, b) => string.CompareOrdinal(a.Name, b.Name))),
            operands.Select(operand => operand.GetType()).Order(Comparer<Type>.Create((a, b) => string.CompareOrdinal(a.Name, b.Name))));
        var fingerprints = operands.Select(operand => Of(new CilInstruction(0, 1, CilOperation.Nop, operand))).ToArray();
        Assert.Equal(fingerprints.Length, fingerprints.Distinct().Count());
        Assert.Equal(fingerprints[3], Of(new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.ConstantF4(1))));
        // An unmanaged calli lowers to a different call than a managed one (issue 226).
        Assert.NotEqual(fingerprints[12], Of(new CilInstruction(0, 1, CilOperation.Nop,
            new CilOperand.CallSite(method.Signature, Unmanaged: true))));
    }

    // Instructions differing only in the call of the program as read they make fingerprint apart: a unit restored for
    // one would name the other's call sites.
    [Fact]
    public void ACallSiteFingerprintsApart() =>
        Assert.NotEqual(Of(new CilInstruction(0, 1, CilOperation.Call, new CilOperand.None()) { CallSite = 7 }),
            Of(new CilInstruction(0, 1, CilOperation.Call, new CilOperand.None()) { CallSite = 8 }));

    // The methods a call was inlined through count, in their order, and none apart from an empty chain.
    [Fact]
    public void AnInlineChainFingerprintsApart()
    {
        static CilInstruction Call(InlineChain? chain) => new(0, 1, CilOperation.Call, new CilOperand.None()) { InlinedFrom = chain };

        Assert.NotEqual(Of(Call(null)), Of(Call(new InlineChain("A", null))));
        Assert.NotEqual(Of(Call(new InlineChain("A", new InlineChain("B", null)))), Of(Call(new InlineChain("B", new InlineChain("A", null)))));
        Assert.NotEqual(Of(Call(new InlineChain("AB", null))), Of(Call(new InlineChain("A", new InlineChain("B", null)))));
        Assert.Equal(Of(Call(new InlineChain("A", new InlineChain("B", null)))), Of(Call(new InlineChain("A", new InlineChain("B", null)))));
    }

    [Fact]
    public void ARootMapFingerprintsByItsSlotsAndAnchors()
    {
        var method = new EntityKey(EmitterTestSupport.Assembly, 0x06000001);
        var map = new MethodRootMap(method, ImmutableDictionary<RootSource, int>.Empty,
            ImmutableDictionary<int, SafepointRootMap>.Empty);
        var rooted = map with
        {
            Slots = ImmutableDictionary<RootSource, int>.Empty.Add(new(RootSourceKind.Local, 0), 0),
        };
        var anchored = map with
        {
            AnchorPlan = new([new(new(StackStorageLocationKind.Local, 0), CliTypeIdentity.Primitive("i4", CliValueKind.I4))],
                ImmutableDictionary<int, ImmutableArray<StackStorageAnchorAssignment>>.Empty.Add(4,
                    [new StackStorageAnchorAssignment.Capture(0, 1)])),
        };

        Assert.Equal(Of(map), Of(map with { }));
        Assert.NotEqual(Of(map), Of(rooted));
        Assert.NotEqual(Of(map), Of(anchored));
    }

    // Each changes the code of the method: a call that leaves its roots to its targets, and a store that no collector is told of.
    [Fact]
    public void ARootMapFingerprintsByItsIdleTargetsAndUnrecordedStores()
    {
        var method = new EntityKey(EmitterTestSupport.Assembly, 0x06000001);
        MethodRootMap Map(params string[] idle) => new(method, ImmutableDictionary<RootSource, int>.Empty,
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(4, new(4, [], []) { IdleTargets = [.. idle] }));

        Assert.Equal(Of(Map("A", "B")), Of(Map("B", "A")));
        Assert.NotEqual(Of(Map()), Of(Map("A")));
        Assert.NotEqual(Of(Map("A")), Of(Map("B")));
        Assert.Equal(Of(Map() with { UnrecordedStores = [3, 9] }), Of(Map() with { UnrecordedStores = [9, 3] }));
        Assert.NotEqual(Of(Map()), Of(Map() with { UnrecordedStores = [3] }));
        Assert.NotEqual(Of(Map() with { UnrecordedStores = [3] }), Of(Map() with { UnrecordedStores = [9] }));
    }

    [Fact]
    public void ADefaultListFingerprintsApartFromAnEmptyOne()
    {
        var absent = new UnitFingerprintBuilder();
        absent.Add(default(ImmutableArray<int>));
        var empty = new UnitFingerprintBuilder();
        empty.Add(ImmutableArray<int>.Empty);

        Assert.NotEqual(absent.Finish(), empty.Finish());
    }

    // The builder hashes its content in blocks once it outgrows what it stages: the fingerprint is still XXH3-128 of
    // the whole content, whatever lengths the values have and wherever they cross a block.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(300)]
    public void TheFingerprintIsTheContentsWhereverItsValuesCrossABlock(int repeat)
    {
        var builder = new UnitFingerprintBuilder();
        var content = new List<byte>();
        for (var index = 0; index < repeat; index++)
        {
            var text = new string((char)('a' + index % 26), index % 300) + (index % 7 == 0 ? "\u00e9" : "");
            var data = Enumerable.Range(0, index * 3 % 400).Select(value => (byte)value).ToArray();
            builder.Add(index);
            builder.Add((long)index << 33);
            builder.Add(index % 2 == 0);
            builder.Add(text);
            builder.Add(index % 5 == 0 ? null : "x");
            builder.Add((ReadOnlySpan<byte>)data);
            content.AddRange(BitConverter.GetBytes(index));
            content.AddRange(BitConverter.GetBytes((long)index << 33));
            content.AddRange(BitConverter.GetBytes(index % 2 == 0 ? 1 : 0));
            content.AddRange(BitConverter.GetBytes(System.Text.Encoding.UTF8.GetByteCount(text)));
            content.AddRange(System.Text.Encoding.UTF8.GetBytes(text));
            content.AddRange(BitConverter.GetBytes(index % 5 == 0 ? -1 : 1));
            if (index % 5 != 0) content.Add((byte)'x');
            content.AddRange(BitConverter.GetBytes(data.Length));
            content.AddRange(data);
        }
        var digest = System.IO.Hashing.XxHash128.HashToUInt128([.. content]);

        Assert.Equal(new UnitFingerprint((ulong)(digest >> 64), (ulong)digest), builder.Finish());
    }

    // Finishing does not end the content: finishing again gives the same fingerprint, and adding after it fingerprints
    // everything added.
    [Theory]
    [InlineData(10)]
    [InlineData(1000)]
    public void FinishingAgainOrAddingAfterFinishingFingerprintsEverythingAdded(int length)
    {
        var text = new string('t', length);
        var finished = new UnitFingerprintBuilder();
        finished.Add(text);
        var first = finished.Finish();
        var again = finished.Finish();
        finished.Add(7);
        var whole = new UnitFingerprintBuilder();
        whole.Add(text);
        whole.Add(7);

        Assert.Equal(first, again);
        Assert.Equal(whole.Finish(), finished.Finish());
    }

    // A body's never-null fields come from the rest of the program, so they count: a body with them fingerprints apart
    // from one without or with others, and one set fingerprints alike in any order.
    [Fact]
    public void ABodysNeverNullFieldsCount()
    {
        var assembly = new AssemblyIdentity("Fields");
        EntityKey first = new(assembly, 0x04000001), second = new(assembly, 0x04000002);
        var managed = WasmMethodLowererTests.CreateManagedMethodBody();

        Assert.NotEqual(Of(managed), Of(WithNeverNull(managed, first)));
        Assert.NotEqual(Of(WithNeverNull(managed, first)), Of(WithNeverNull(managed, first, second)));
        Assert.NotEqual(Of(WithNeverNull(managed, first)), Of(WithNeverNull(managed, second)));
        Assert.Equal(Of(WithNeverNull(managed, first, second)), Of(WithNeverNull(managed, second, first)));
    }

    private static NetWasm.Compiler.ControlFlow.ManagedMethodBody WithNeverNull(
        NetWasm.Compiler.ControlFlow.ManagedMethodBody managed, params EntityKey[] fields)
    {
        var graph = new NetWasm.Compiler.ControlFlow.ControlFlowGraphBuilderFactory().Create()
            .Build(managed.Body with { NonNullFields = [.. fields] });
        return new(managed.Method, managed.ControlFlow with { Graph = graph });
    }

    private static UnitFingerprint Of(NetWasm.Compiler.ControlFlow.ManagedMethodBody managed)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(managed);
        return builder.Finish();
    }

    private static UnitFingerprint Of(CilInstruction instruction)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(instruction);
        return builder.Finish();
    }

    private static UnitFingerprint Of(MethodRootMap map)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(map);
        return builder.Finish();
    }

    private static UnitAnswer Of(ObjectLayout layout)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(layout);
        return builder.Answer();
    }
}
