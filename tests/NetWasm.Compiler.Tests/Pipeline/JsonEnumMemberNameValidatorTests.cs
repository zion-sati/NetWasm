// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline;

public sealed class JsonEnumMemberNameValidatorTests
{
    private static readonly AssemblyIdentity Assembly = new("App");

    private static readonly CliTypeIdentity Color = CliTypeIdentity.Named(Assembly, "App", "Color", true);

    private static readonly CliTypeIdentity Size = CliTypeIdentity.Named(Assembly, "App", "Size", true);

    private static readonly CliTypeIdentity Converter =
        CliTypeIdentity.Named(Assembly, "System.Text.Json.Serialization.Converters", "EnumConverter`1", false);

    private static readonly CliTypeIdentity OtherConverter =
        CliTypeIdentity.Named(Assembly, "System.Text.Json.Serialization.Converters", "ListConverter`1", false);

    private readonly Enums _enums = new();

    [Fact]
    public void NamesEachRenamedFieldOfEverySerializedEnum()
    {
        var failure = Assert.Throws<CompilerException>(() => Validate(Of(Converter, Size), Of(Converter, Color), Of(Converter, Color)));

        Assert.Equal(DiagnosticCode.UnreadableMemberAttribute, failure.Diagnostic.Code);
        Assert.StartsWith("[JsonStringEnumMemberName] on App.Color.Red, App.Color.Blue, App.Size.Red, App.Size.Blue: " +
            "System.Text.Json reads it through member reflection", failure.Diagnostic.Message);
    }

    // An enum no converter serializes may carry the attribute, and so may a field that is no value of the enum.
    [Fact]
    public void AcceptsAProgramThatSerializesNoRenamedValue()
    {
        Validate(Of(OtherConverter, Color), Color, Converter);
        _enums.Renamed = [];
        Validate(Of(Converter, Color));
        _enums.Renamed = [0x04000001];
        Validate(Of(Converter, Color));
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var validator = new JsonEnumMemberNameValidator();
        var program = ValidationTestData.Program();

        Assert.Throws<ArgumentNullException>(() => validator.Validate(null!, _enums, _enums, _enums));
        Assert.Throws<ArgumentNullException>(() => validator.Validate(program, null!, _enums, _enums));
        Assert.Throws<ArgumentNullException>(() => validator.Validate(program, _enums, null!, _enums));
        Assert.Throws<ArgumentNullException>(() => validator.Validate(program, _enums, _enums, null!));
    }

    // Validates a program that reaches a method of each type.
    private void Validate(params CliTypeIdentity[] declaring)
    {
        var bodies = declaring.Select((type, index) =>
        {
            var method = ValidationTestData.Method() with { Key = new EntityKey(Assembly, 0x06000001 + index) };
            return ValidationTestData.ManagedMethodBody([new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
                method, new MethodInstanceModel(method, type, [], method.Signature));
        }).ToArray();
        new JsonEnumMemberNameValidator().Validate(
            ValidationTestData.Program() with
            {
                Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.ToProgramDictionary(),
                ConstructedMethods = bodies.Select((body, index) => (body, index))
                    .ToImmutableDictionary(entry => $"method{entry.index}", entry => entry.body).ToProgramDictionary(),
            },
            _enums, _enums, _enums);
    }

    private static CliTypeIdentity Of(CliTypeIdentity definition, CliTypeIdentity argument) =>
        CliTypeIdentity.GenericInstantiation(definition, [argument]);

    // Every enum has the instance field value__ and the values Red, Green and Blue, of which Red and Blue are renamed.
    private sealed class Enums : ITypeDefinitionResolver, IFieldRepository, IFieldAttributeDescriptorReader
    {
        public int[] Renamed { get; set; } = [0x04000001, 0x04000002, 0x04000004];

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) =>
            new(new EntityKey(Assembly, 0x02000001), "App", type.FullName!, true,
                [.. Enumerable.Range(1, 4).Select(row => new EntityKey(Assembly, 0x04000000 | row))], []);

        public FieldDefinitionModel GetField(EntityKey key) => new(key, new EntityKey(Assembly, 0x02000001),
            (key.MetadataToken & 0xFF) switch { 1 => "value__", 2 => "Red", 3 => "Green", _ => "Blue" }, CliValueKind.I4,
            (key.MetadataToken & 0xFF) != 1);

        public ImmutableArray<CustomAttributeDescriptor> Read(EntityKey field, string attributeFullName)
        {
            Assert.Equal("System.Text.Json.Serialization.JsonStringEnumMemberNameAttribute", attributeFullName);
            return Renamed.Contains(field.MetadataToken)
                ? [new(Assembly, 1, 2, CliTypeIdentity.Named(Assembly, "", "Attribute", false), new CliGenericContext([], []))]
                : [];
        }
    }
}
