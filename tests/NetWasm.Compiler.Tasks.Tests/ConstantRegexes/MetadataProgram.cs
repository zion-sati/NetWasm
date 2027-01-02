// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

// Metadata that references one member of one type, which need not exist; a null scope puts the type in the module itself.
internal sealed class MetadataProgram(string? scope, string typeNamespace, string typeName)
{
    public static MetadataProgram Regex(string scope) => new(scope, "System.Text.RegularExpressions", "Regex");

    public MetadataReaderProvider Method(string name, bool isInstance, params string[] parameters)
    {
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature(isInstanceMethod: isInstance).Parameters(parameters.Length, returns => returns.Void(), types =>
        {
            foreach (var parameter in parameters)
            {
                var type = types.AddParameter().Type();
                if (parameter == "string") type.String();
                else type.Int32();
            }
        });
        return Read(name, signature);
    }

    public MetadataReaderProvider Field(string name)
    {
        var signature = new BlobBuilder();
        new BlobEncoder(signature).Field().Type().String();
        return Read(name, signature);
    }

    private MetadataReaderProvider Read(string name, BlobBuilder signature)
    {
        var metadata = new MetadataBuilder();
        var module = metadata.AddModule(0, metadata.GetOrAddString("Program"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default,
            MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        EntityHandle resolution = scope is null ? module : metadata.AddAssemblyReference(
            metadata.GetOrAddString(scope), new Version(4, 0, 0, 0), default, default, default, default);
        var type = metadata.AddTypeReference(resolution, metadata.GetOrAddString(typeNamespace), metadata.GetOrAddString(typeName));
        metadata.AddMemberReference(type, metadata.GetOrAddString(name), metadata.GetOrAddBlob(signature));
        var image = new BlobBuilder();
        new MetadataRootBuilder(metadata).Serialize(image, 0, 0);
        return MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray());
    }
}
