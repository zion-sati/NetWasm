// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

// An assembly with one type and one method, whose one custom attribute has the value a test writes.
internal sealed class AttributeImage : IDisposable
{
    private readonly MetadataReaderProvider _metadata;

    // Its constructor takes `parameters` strings, and is a member of this assembly's own type when `local`.
    internal AttributeImage(Action<BlobBuilder> write, int parameters = 0, bool local = false, bool twice = false)
    {
        var builder = new MetadataBuilder();
        builder.AddModule(0, builder.GetOrAddString("Attributed.dll"), builder.GetOrAddGuid(Guid.NewGuid()), default, default);
        builder.AddAssembly(builder.GetOrAddString("Attributed"), new(1, 0), default, default, 0, 0);
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature(isInstanceMethod: true).Parameters(parameters, returns => returns.Void(), types =>
        {
            for (var index = 0; index < parameters; index++) types.AddParameter().Type().String();
        });
        var constructorSignature = builder.GetOrAddBlob(signature);
        var type = builder.AddTypeDefinition(TypeAttributes.Public, builder.GetOrAddString("Fixture"), builder.GetOrAddString("Attributed"),
            default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var method = builder.AddMethodDefinition(MethodAttributes.Public, MethodImplAttributes.IL, builder.GetOrAddString(".ctor"),
            constructorSignature, -1, MetadataTokens.ParameterHandle(1));
        EntityHandle constructor = local
            ? method
            : builder.AddMemberReference(builder.AddTypeReference(default(ModuleDefinitionHandle), builder.GetOrAddString("Fixture"),
                builder.GetOrAddString("Marker")), builder.GetOrAddString(".ctor"), constructorSignature);
        var value = new BlobBuilder();
        write(value);
        var attribute = builder.AddCustomAttribute(type, constructor, builder.GetOrAddBlob(value));
        if (twice) builder.AddCustomAttribute(type, constructor, builder.GetOrAddBlob(value));
        var image = new BlobBuilder();
        new MetadataRootBuilder(builder).Serialize(image, 0, 0);
        _metadata = MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray());
        Reader = _metadata.GetMetadataReader();
        Attribute = Reader.GetCustomAttribute(attribute);
    }

    internal static readonly EntityKey Key = new(new AssemblyIdentity("Attributed"), 0x06000001);

    internal MetadataReader Reader { get; }
    internal CustomAttribute Attribute { get; }

    // The prolog, the strings and the number of named arguments.
    internal static AttributeImage Strings(string?[] strings, ushort prolog = 1, ushort named = 0, bool trailing = false, bool local = false) => new(value =>
    {
        value.WriteUInt16(prolog);
        foreach (var text in strings) value.WriteSerializedString(text);
        value.WriteUInt16(named);
        if (trailing) value.WriteByte(1);
    }, strings.Length, local);

    // A diagnostic about the method, with the message.
    internal static void Rejects(string message, Action read)
    {
        var failure = Assert.Throws<CompilerException>(read);
        Assert.Equal((DiagnosticCode.UnsupportedMetadata, message, Key.ToString()),
            (failure.Diagnostic.Code, failure.Diagnostic.Message, failure.Diagnostic.Method));
    }

    public void Dispose() => _metadata.Dispose();
}
