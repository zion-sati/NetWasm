// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

// Images a folder of assemblies can hold that are none.
internal static class ModuleImage
{
    // A module with no assembly manifest that references new Regex(string).
    public static byte[] OfRegexConstructor()
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Module"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default,
            MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var library = metadata.AddAssemblyReference(metadata.GetOrAddString("System.Text.RegularExpressions"), new Version(10, 0, 0, 0),
            default, default, default, default);
        var regex = metadata.AddTypeReference(library, metadata.GetOrAddString("System.Text.RegularExpressions"), metadata.GetOrAddString("Regex"));
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature(isInstanceMethod: true)
            .Parameters(1, returns => returns.Void(), types => types.AddParameter().Type().String());
        metadata.AddMemberReference(regex, metadata.GetOrAddString(".ctor"), metadata.GetOrAddBlob(signature));
        return Image(new MetadataRootBuilder(metadata));
    }

    // The same image with its CLI header's directory entry cleared, which leaves a native library.
    public static byte[] WithoutMetadata()
    {
        var image = OfRegexConstructor();
        using var reader = new PEReader(new MemoryStream(image));
        var directories = reader.PEHeaders.PEHeaderStartOffset + (reader.PEHeaders.PEHeader!.Magic == PEMagic.PE32Plus ? 112 : 96);
        image.AsSpan(directories + 14 * 8, 8).Clear();
        return image;
    }

    private static byte[] Image(MetadataRootBuilder metadata)
    {
        var image = new BlobBuilder();
        new ManagedPEBuilder(PEHeaderBuilder.CreateLibraryHeader(), metadata, new BlobBuilder()).Serialize(image);
        return image.ToArray();
    }
}
