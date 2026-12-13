// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests;

// [LazyLoadForwarder(pieceParameter, bodyParameter)] marks a library method that hands its piece name and body on to
// LoadAsync. The reader finds the attribute by name, defined in the module or referenced from another assembly, and
// says how many parameters follow the body, or why the attribute cannot be used. Each test reads hand-built metadata.
public sealed class CodeSplittingForwarderReaderTests
{
    private static readonly LazyLoadForwarderReader Reader = new();

    [Fact]
    public void CountsTheParametersAfterTheBody()
    {
        using var module = new ForwarderModule();
        var defined = module.Method(["piece", "body", "first", "second"], module.Forwarder("piece", "body"));
        var referenced = module.Method(["name", "work"], module.ReferencedForwarder("name", "work"));
        // A return parameter's row (sequence 0) is not a parameter, whatever its name.
        var named = module.Method(["piece", "body"], module.Forwarder("piece", "body"), returnName: "body");

        var reader = module.Read();

        Assert.Equal((2, (string?)null), Reader.Read(reader, defined, 4));
        Assert.Equal((0, (string?)null), Reader.Read(reader, referenced, 2));
        Assert.Equal((0, (string?)null), Reader.Read(reader, named, 2));
    }

    // Another attribute of the same name in another namespace, one of another name in the same namespace, and one
    // whose constructor's parent is neither a type definition nor a reference are not the forwarder attribute.
    [Fact]
    public void AMethodWithoutTheAttributeIsNotAForwarder()
    {
        using var module = new ForwarderModule();
        var none = module.Method(["piece", "body"]);
        var others = module.Method(["piece", "body"], module.OtherNamespace("piece", "body"), module.OtherName("piece", "body"),
            module.SpecificationParent("piece", "body"));
        // The other attributes come first; the forwarder attribute after them is still found.
        var last = module.Method(["piece", "body"], module.OtherNamespace("piece", "body"), module.Forwarder("piece", "body"));

        var reader = module.Read();

        Assert.Equal((null, (string?)null), Reader.Read(reader, none, 2));
        Assert.Equal((null, (string?)null), Reader.Read(reader, others, 2));
        Assert.Equal((0, (string?)null), Reader.Read(reader, last, 2));
    }

    // A token that names no method definition: a type's, and a method row past the table.
    [Fact]
    public void ATokenThatIsNotAMethodDefinitionIsNotAForwarder()
    {
        using var module = new ForwarderModule();
        module.Method(["piece", "body"], module.Forwarder("piece", "body"));

        var reader = module.Read();

        Assert.Equal((null, (string?)null), Reader.Read(reader, 0x02000001, 2));
        Assert.Equal((null, (string?)null), Reader.Read(reader, 0x06000000 + reader.GetTableRowCount(TableIndex.MethodDef) + 1, 2));
    }

    [Fact]
    public void AParameterTheAttributeNamesMustExist()
    {
        using var module = new ForwarderModule();
        var noPiece = module.Method(["name", "body"], module.Forwarder("piece", "body"));
        var noBody = module.Method(["piece", "work"], module.Forwarder("piece", "body"));

        var reader = module.Read();

        Assert.Equal((null, "it has no parameter named 'piece'."), Reader.Read(reader, noPiece, 2));
        Assert.Equal((null, "it has no parameter named 'body'."), Reader.Read(reader, noBody, 2));
    }

    [Theory]
    [InlineData("piece", "other", "body")]
    [InlineData("body", "piece")]
    public void TheBodyParameterMustFollowThePieceParameter(params string[] parameters)
    {
        using var module = new ForwarderModule();
        var method = module.Method(parameters, module.Forwarder("piece", "body"));

        var result = Reader.Read(module.Read(), method, parameters.Length);

        Assert.Equal((null, "its body parameter 'body' does not come right after its piece parameter 'piece'."), result);
    }

    // A value blob without the custom attribute prolog, and one that ends inside a string.
    [Fact]
    public void AnAttributeValueThatCannotBeReadIsReported()
    {
        using var module = new ForwarderModule();
        var prolog = module.Method(["piece", "body"], module.Forwarder([0x02, 0x00, 0x05, .. "piece"u8, 0x04, .. "body"u8, 0x00, 0x00]));
        var truncated = module.Method(["piece", "body"], module.Forwarder([0x01, 0x00, 0x05, .. "pie"u8]));

        var reader = module.Read();

        Assert.Equal((null, "its attribute could not be read."), Reader.Read(reader, prolog, 2));
        Assert.Equal((null, "its attribute could not be read."), Reader.Read(reader, truncated, 2));
    }

    [Fact]
    public void RejectsANullReader()
    {
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, 0x06000001, 0));
    }

    // A module whose attribute constructors are defined first and whose forwarders are methods of one type after
    // them, added in order; Read serializes it and reads it back.
    private sealed class ForwarderModule : IDisposable
    {
        private readonly MetadataBuilder _builder = new();
        private readonly List<(string[] Parameters, string? ReturnName, AttributeRow[] Attributes)> _methods = [];
        private readonly MethodDefinitionHandle _forwarder;
        private readonly MethodDefinitionHandle _otherNamespace;
        private readonly MethodDefinitionHandle _otherName;
        private readonly MemberReferenceHandle _referenced;
        private readonly MemberReferenceHandle _specification;
        private MetadataReaderProvider? _provider;

        public ForwarderModule()
        {
            _builder.AddModule(0, _builder.GetOrAddString("Forwarders.dll"), _builder.GetOrAddGuid(Guid.Empty), default, default);
            var constructor = Signature(2, instance: true);
            _builder.AddTypeDefinition(0, default, _builder.GetOrAddString("<Module>"), default,
                MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
            (string Namespace, string Name)[] attributes =
                [("NetWasm.Splitting", "LazyLoadForwarderAttribute"), ("Other", "LazyLoadForwarderAttribute"),
                    ("NetWasm.Splitting", "ForwarderAttribute")];
            var constructors = new MethodDefinitionHandle[attributes.Length];
            for (var index = 0; index < attributes.Length; index++)
            {
                _builder.AddTypeDefinition(TypeAttributes.Public, _builder.GetOrAddString(attributes[index].Namespace),
                    _builder.GetOrAddString(attributes[index].Name), default, MetadataTokens.FieldDefinitionHandle(1),
                    MetadataTokens.MethodDefinitionHandle(index + 1));
                constructors[index] = _builder.AddMethodDefinition(
                    MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, default,
                    _builder.GetOrAddString(".ctor"), constructor, -1, MetadataTokens.ParameterHandle(1));
            }
            (_forwarder, _otherNamespace, _otherName) = (constructors[0], constructors[1], constructors[2]);
            var library = _builder.AddAssemblyReference(_builder.GetOrAddString("Library"), new Version(1, 0), default, default,
                default, default);
            var type = _builder.AddTypeReference(library, _builder.GetOrAddString("NetWasm.Splitting"),
                _builder.GetOrAddString("LazyLoadForwarderAttribute"));
            _referenced = _builder.AddMemberReference(type, _builder.GetOrAddString(".ctor"), constructor);
            var specification = _builder.AddTypeSpecification(_builder.GetOrAddBlob(new byte[] { 0x12, CodedIndex(type) }));
            _specification = _builder.AddMemberReference(specification, _builder.GetOrAddString(".ctor"), constructor);
        }

        public AttributeRow Forwarder(string piece, string body) => new(_forwarder, Value(piece, body));

        public AttributeRow Forwarder(byte[] value) => new(_forwarder, value);

        public AttributeRow ReferencedForwarder(string piece, string body) => new(_referenced, Value(piece, body));

        public AttributeRow OtherNamespace(string piece, string body) => new(_otherNamespace, Value(piece, body));

        public AttributeRow OtherName(string piece, string body) => new(_otherName, Value(piece, body));

        public AttributeRow SpecificationParent(string piece, string body) => new(_specification, Value(piece, body));

        // The token the method will have: methods are numbered after the attribute constructors.
        public int Method(string[] parameters, params AttributeRow[] attributes) => Add(parameters, null, attributes);

        public int Method(string[] parameters, AttributeRow attribute, string? returnName) => Add(parameters, returnName, [attribute]);

        public MetadataReader Read()
        {
            var parameter = 1;
            _builder.AddTypeDefinition(TypeAttributes.Public, _builder.GetOrAddString("Library"), _builder.GetOrAddString("C"),
                default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(4));
            foreach (var (parameters, returnName, attributes) in _methods)
            {
                var method = _builder.AddMethodDefinition(MethodAttributes.Public | MethodAttributes.Static, default,
                    _builder.GetOrAddString("Forward"), Signature(parameters.Length, instance: false), -1,
                    MetadataTokens.ParameterHandle(parameter));
                if (returnName is not null)
                {
                    _builder.AddParameter(default, _builder.GetOrAddString(returnName), 0);
                    parameter++;
                }
                for (var index = 0; index < parameters.Length; index++)
                    _builder.AddParameter(default, _builder.GetOrAddString(parameters[index]), index + 1);
                parameter += parameters.Length;
                foreach (var attribute in attributes)
                    _builder.AddCustomAttribute(method, attribute.Constructor, _builder.GetOrAddBlob(attribute.Value));
            }
            var image = new BlobBuilder();
            new MetadataRootBuilder(_builder).Serialize(image, 0, 0);
            _provider = MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray());
            return _provider.GetMetadataReader();
        }

        public void Dispose() => _provider?.Dispose();

        private int Add(string[] parameters, string? returnName, AttributeRow[] attributes)
        {
            _methods.Add((parameters, returnName, attributes));
            return 0x06000000 + 3 + _methods.Count;
        }

        // A void method's signature with `count` string parameters.
        private BlobHandle Signature(int count, bool instance)
        {
            var blob = new BlobBuilder();
            new BlobEncoder(blob).MethodSignature(isInstanceMethod: instance).Parameters(count,
                returnType => returnType.Void(),
                parameters =>
                {
                    for (var index = 0; index < count; index++) parameters.AddParameter().Type().String();
                });
            return _builder.GetOrAddBlob(blob);
        }

        // A TypeDefOrRef coded index, compressed, as a signature names a type.
        private static byte CodedIndex(TypeReferenceHandle type) => (byte)(MetadataTokens.GetRowNumber(type) << 2 | 1);

        // The attribute's value: prolog, the two strings and no named arguments.
        private static byte[] Value(string piece, string body) =>
            [0x01, 0x00, (byte)piece.Length, .. System.Text.Encoding.UTF8.GetBytes(piece), (byte)body.Length,
                .. System.Text.Encoding.UTF8.GetBytes(body), 0x00, 0x00];
    }

    private sealed record AttributeRow(EntityHandle Constructor, byte[] Value);
}
