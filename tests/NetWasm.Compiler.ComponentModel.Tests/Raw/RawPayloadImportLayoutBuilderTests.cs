// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class RawPayloadImportLayoutBuilderTests
{
    private static readonly WitFunction Send = new("send", [], null, new("freestanding"));

    // The layout is the target and the declaration, the stream or future type the declaration names, and what the namer and
    // the signature planner say for its operation.
    [Theory]
    [InlineData(RawPayloadOperation.StreamRead, 0, CanonicalAbiTypeKind.Stream)]
    [InlineData(RawPayloadOperation.StreamCancelRead, 0, CanonicalAbiTypeKind.Stream)]
    [InlineData(RawPayloadOperation.StreamCancelWrite, 0, CanonicalAbiTypeKind.Stream)]
    [InlineData(RawPayloadOperation.FutureWrite, 1, CanonicalAbiTypeKind.Future)]
    public void PlansTheLayoutFromTheNameAndTheSignatureItsCollaboratorsGive(
        RawPayloadOperation operation, int index, CanonicalAbiTypeKind kind)
    {
        var declaration = new RawWitImportDeclaration.Payload(
            "sample:io/api@0.3.2", "sample:io/api@0.3.2", Send, index, index, operation);
        var signature = new CanonicalAbiCoreSignature([CliValueKind.I4], CliValueKind.I4, [CliValueKind.I4], [CliValueKind.I4], false, false);
        var signatures = new FixedSignature(signature);

        var layout = Assert.IsType<RawWitImportLayout.Payload>(
            Create(new FixedName("planned-name"), signatures).Build(new(Document(), declaration, WasmTarget.Wasm64)));

        Assert.Equal(new RawCanonicalImportIdentity("sample:io/api@0.3.2", "planned-name"), layout.Identity);
        Assert.Equal(WasmTarget.Wasm64, layout.Target);
        Assert.Same(declaration, layout.Declaration);
        Assert.Equal(kind, layout.Type.Kind);
        Assert.Same(signature, layout.Signature);
        Assert.Equal([operation], signatures.Asked);
    }

    [Fact]
    public void AWorldsOwnFunctionNamesItsBuiltInsByTheRootModule()
    {
        var declaration = new RawWitImportDeclaration.Payload("", "", Send, 0, 0, RawPayloadOperation.StreamNew);

        Assert.Equal(new RawCanonicalImportIdentity("$root", "planned-name"),
            Create().Build(new(Document(), declaration, WasmTarget.Wasm32)).Identity);
    }

    [Theory]
    [InlineData(RawPayloadOperation.FutureNew, 0)]
    [InlineData(RawPayloadOperation.StreamRead, 1)]
    [InlineData(RawPayloadOperation.StreamNew, 2)]
    public void RejectsABuiltInThatDoesNotMatchItsType(RawPayloadOperation operation, int typeId)
    {
        var declaration = new RawWitImportDeclaration.Payload("", "", Send, 0, typeId, operation);

        Assert.Throws<CompilerException>(() => Create().Build(new(Document(), declaration, WasmTarget.Wasm32)));
    }

    [Fact]
    public void RejectsAnotherDeclarationAndMissingDependencies()
    {
        Assert.Throws<CompilerException>(() => Create().Build(new(
            Document(), new RawWitImportDeclaration.Callable("", Send), WasmTarget.Wasm32)));
        Assert.Throws<ArgumentNullException>(() => Create().Build(null!));
        Assert.Throws<ArgumentNullException>(() => new RawPayloadImportLayoutBuilder(
            null!, new FixedName("n"), new FixedSignature(Signature())));
        Assert.Throws<ArgumentNullException>(() => new RawPayloadImportLayoutBuilder(
            new WitCanonicalTypeResolver(), null!, new FixedSignature(Signature())));
        Assert.Throws<ArgumentNullException>(() => new RawPayloadImportLayoutBuilder(
            new WitCanonicalTypeResolver(), new FixedName("n"), null!));
    }

    // A rejected declaration asks neither collaborator.
    [Fact]
    public void ARejectedDeclarationAsksNeitherTheNamerNorThePlanner()
    {
        var names = new FixedName("planned-name");
        var signatures = new FixedSignature(Signature());
        var declaration = new RawWitImportDeclaration.Payload("", "", Send, 0, 0, RawPayloadOperation.FutureNew);

        Assert.Throws<CompilerException>(() => Create(names, signatures).Build(new(Document(), declaration, WasmTarget.Wasm32)));

        Assert.Equal(0, names.Asked);
        Assert.Empty(signatures.Asked);
    }

    private static RawPayloadImportLayoutBuilder Create() => Create(new FixedName("planned-name"), new FixedSignature(Signature()));

    private static RawPayloadImportLayoutBuilder Create(IRawPayloadImportNamer names, IRawPayloadCoreSignaturePlanner signatures) =>
        new(new WitCanonicalTypeResolver(), names, signatures);

    private static CanonicalAbiCoreSignature Signature() =>
        new([CliValueKind.I4], CliValueKind.I4, [CliValueKind.I4], [CliValueKind.I4], false, false);

    private sealed class FixedName(string name) : IRawPayloadImportNamer
    {
        public int Asked { get; private set; }

        public string Name(RawWitImportDeclaration.Payload payload)
        {
            Asked++;
            return name;
        }
    }

    private sealed class FixedSignature(CanonicalAbiCoreSignature signature) : IRawPayloadCoreSignaturePlanner
    {
        public List<RawPayloadOperation> Asked { get; } = [];

        public CanonicalAbiCoreSignature Plan(RawPayloadOperation operation)
        {
            Asked.Add(operation);
            return signature;
        }
    }

    private static WitDocument Document() => new([], [], [],
        [Type(0, """{"stream":"u8"}"""), Type(1, """{"future":null}"""), Type(2, """{"list":"u8"}""")], "{}");

    private static WitTypeDefinition Type(int id, string json)
    {
        using var document = JsonDocument.Parse(json);
        return new(id, null, document.RootElement.Clone(), null);
    }
}
