// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// A kept answer reads back as written whatever it found, and bytes that are not an answer
// of its kind are refused.
public sealed class UnitAnswerCodecEdgeTests
{
    private static readonly EntityKey Initializer = new(new AssemblyIdentity("Program"), 0x06000001);

    private static readonly string[] CallableNames = ["Alpha", "Beta", "Gamma"];

    public static TheoryData<string> Answers => new()
    {
        "object layout absent", "guard absent", "guard direct without function", "guard constructed with function",
        "exception metadata absent", "stack trace locations absent",
    };

    private static (UnitQueryKind Kind, object Value) Answer(string answer) => answer switch
    {
        "object layout absent" => (UnitQueryKind.ObjectLayoutLookup, new UnitLookup<ObjectLayout>(false, default)),
        "guard absent" => (UnitQueryKind.StaticInitializerGuard, new UnitLookup<StaticInitializerGuard>(false, null)),
        "guard direct without function" => (UnitQueryKind.StaticInitializerGuard,
            new UnitLookup<StaticInitializerGuard>(true, new(64, Initializer, null) { FunctionIndex = OptionalFunctionIndex.Missing })),
        "guard constructed with function" => (UnitQueryKind.StaticInitializerGuard,
            new UnitLookup<StaticInitializerGuard>(true, new(64, null, "Box`1<i4>") { FunctionIndex = OptionalFunctionIndex.At(7) })),
        "exception metadata absent" => (UnitQueryKind.ExceptionMetadata, new UnitLookup<ExceptionGroupMetadata>(false, default)),
        _ => (UnitQueryKind.StackTraceLocationSymbols,
            new UnitLookup<ImmutableArray<StackTraceLocationSymbol>>(false, default)),
    };

    [Theory]
    [MemberData(nameof(Answers))]
    public void AnAnswerReadsBackAsItWasWrittenWhateverItFound(string answer)
    {
        var (kind, value) = Answer(answer);

        var bytes = UnitAnswerCodec.Encode(kind, "Program::Run@00000004", value)!;

        Assert.Equal(bytes, UnitAnswerCodec.Encode(kind, "Program::Run@00000004",
            UnitAnswerCodec.Decode(kind, "Program::Run@00000004", bytes, new NoMethods(), new NoFields())));
    }

    // The callable table encodes in name order, as its fingerprint reads it, whatever order the table enumerates in
    // (string hashes, which differ between processes).
    [Fact]
    public void CallableMethodsEncodeAlikeWhateverTheirTableOrder()
    {
        var program = new FakeProgram();
        var definition = program.GetMethod(EmitterTestSupport.EntryKey);
        var methods = CallableNames
            .Select(name => new MethodInstanceModel(
                definition,
                CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", name, isValueType: false),
                [],
                definition.Signature))
            .ToDictionary(method => method.CanonicalName, StringComparer.Ordinal);
        IReadOnlyDictionary<string, MethodInstanceModel> Table(IComparer<string> order) =>
            new SortedDictionary<string, MethodInstanceModel>(methods, order);

        var ascending = UnitAnswerCodec.Encode(UnitQueryKind.CallableMethods, string.Empty, Table(StringComparer.Ordinal));
        var descending = UnitAnswerCodec.Encode(UnitQueryKind.CallableMethods, string.Empty,
            Table(Comparer<string>.Create(static (left, right) => string.CompareOrdinal(right, left))));

        Assert.NotNull(ascending);
        Assert.Equal(ascending, descending);
    }

    [Fact]
    public void BytesThatAreNotAnAnswerOfTheirKindAreRefused()
    {
        var bytes = UnitAnswerCodec.Encode(UnitQueryKind.StringTypeId, "", 7)!;

        Assert.Throws<InvalidDataException>(() =>
            UnitAnswerCodec.Decode(UnitQueryKind.StringTypeId, "", [(byte)(bytes[0] + 1), .. bytes[1..]], new NoMethods(), new NoFields()));
        Assert.Throws<InvalidDataException>(() =>
            UnitAnswerCodec.Decode(UnitQueryKind.StringTypeId, "", [.. bytes, 0], new NoMethods(), new NoFields()));
    }

    // The whole-program plans are kept beside the module, never as an answer.
    [Fact]
    public void AKindThatKeepsNoAnswerIsNotWrittenOrRead()
    {
        Assert.Null(UnitAnswerCodec.Encode(UnitQueryKind.TargetPlans, "", new object()));
        Assert.Null(UnitAnswerCodec.Encode(UnitQueryKind.StringTypeId, "", null));
        Assert.Throws<NotSupportedException>(() =>
            UnitAnswerCodec.Decode(UnitQueryKind.TargetPlans, "", [UnitAnswerCodec.Encode(UnitQueryKind.StringTypeId, "", 7)![0]],
                new NoMethods(), new NoFields()));
    }

    // A structure layout reads back with its constructor, when it has one, and its boxed payload's offset.
    [Fact]
    public void StructureLayoutsReadBackWithTheirConstructors()
    {
        var assembly = new AssemblyIdentity("Program");
        var point = CliTypeIdentity.Named(assembly, "Fixtures", "Point", isValueType: true);
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(assembly, 0x06000009), new(assembly, 0x02000002), ".ctor", false,
            signature, 0);
        ImmutableArray<StructMarshallingLayout> layouts =
        [
            new(point, 7, 160) { Constructor = new(definition, point, [], signature), PayloadOffset = 8 },
            new(point, 8, 200),
        ];

        var bytes = UnitAnswerCodec.Encode(UnitQueryKind.StructMarshalling, "", layouts)!;
        var decoded = (ImmutableArray<StructMarshallingLayout>)UnitAnswerCodec.Decode(
            UnitQueryKind.StructMarshalling, "", bytes, new OneMethod(definition), new NoFields())!;

        Assert.Equal(
            layouts.Select(layout => (layout.TypeId, layout.Address, layout.Constructor?.CanonicalName, layout.PayloadOffset)),
            decoded.Select(layout => (layout.TypeId, layout.Address, layout.Constructor?.CanonicalName, layout.PayloadOffset)));
        Assert.All(decoded, layout => Assert.Equal(point, layout.Type));
    }

    // A dispatch site reads back with the receiver flow audit's receivers, message and failure method, which an audit
    // build's emission checks the receiver with, and an unaudited one reads back unaudited.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADispatchSiteReadsBackWithItsAudit(bool audited)
    {
        var assembly = new AssemblyIdentity("Program");
        var shape = CliTypeIdentity.Named(assembly, "Fixtures", "Shape", isValueType: false);
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(assembly, 0x06000009), new(assembly, 0x02000002), "Fail", true,
            signature, 0);
        MethodInstanceModel method = new(definition, shape, [], signature);
        DispatchCallSiteModel site = new("Program::Run", 4, method, [new(shape, method)]) { PreciseTargets = true, OpenReceivers = audited };
        if (audited) site = site with { AuditedReceivers = [shape], AuditMessage = "outside", AuditFailure = method };

        var bytes = UnitAnswerCodec.Encode(UnitQueryKind.DispatchCallSite, "Program::Run@00000004",
            new UnitLookup<DispatchCallSiteModel>(true, site))!;
        var read = ((UnitLookup<DispatchCallSiteModel>)UnitAnswerCodec.Decode(UnitQueryKind.DispatchCallSite,
            "Program::Run@00000004", bytes, new OneMethod(definition), new NoFields())).Value!;

        Assert.Equal(site.AuditedReceivers.IsDefault, read.AuditedReceivers.IsDefault);
        Assert.Equal(site.AuditedReceivers.IsDefault ? [] : site.AuditedReceivers,
            read.AuditedReceivers.IsDefault ? [] : read.AuditedReceivers);
        Assert.Equal(site.AuditMessage, read.AuditMessage);
        Assert.Equal(site.AuditFailure?.CanonicalName, read.AuditFailure?.CanonicalName);
        Assert.True(read.PreciseTargets);
        Assert.Equal(audited, read.OpenReceivers);
        Assert.Equal(method.CanonicalName, read.Targets.Single().Method.CanonicalName);
    }

    private sealed class OneMethod(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new NotSupportedException();
    }

    private sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }
}
