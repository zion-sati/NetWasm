// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.Inputs;

internal sealed class ModuleShapeFingerprinter(IExtensionMarkFinder extensions) : IModuleShapeFingerprinter
{
    private readonly IExtensionMarkFinder _extensions = extensions ?? throw new ArgumentNullException(nameof(extensions));

    public InputFingerprint Fingerprint(ManagedAssembly assembly, ShapeHash hash)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(hash);
        var reader = assembly.Reader;
        Identity(reader, hash);
        IdentityRows(reader, hash);
        Files(reader, hash);
        Resources(assembly.PortableExecutableReader, hash);
        return hash.Finish().Shape;
    }

    private void Identity(MetadataReader reader, ShapeHash hash)
    {
        // The MVID and EnC ids change with any edit; the name and generation do not.
        var module = reader.GetModuleDefinition();
        hash.String(module.Name);
        hash.Int(module.Generation);
        hash.Attributes(module.GetCustomAttributes());
        var assembly = reader.GetAssemblyDefinition();
        hash.String(assembly.Name);
        hash.String(assembly.Version.ToString());
        hash.String(assembly.Culture);
        hash.Blob(assembly.PublicKey);
        hash.Int((int)assembly.Flags);
        hash.Int((int)assembly.HashAlgorithm);
        // The first extension method brings the mark and the last takes it along. That is compared by itself (AssemblyInputDetail.HasExtensions).
        hash.Attributes(assembly.GetCustomAttributes(), except: _extensions.Find(reader, assembly.GetCustomAttributes()));
        hash.Security(assembly.GetDeclarativeSecurityAttributes());
    }

    // The references whose rows a compile keeps as identities: a method of a multidimensional array is keyed by its
    // reference and its type's specification (ArrayMethodResolver), and the stub an unmanaged calli calls by its
    // signature (FunctionPointerStubLayer).
    private static void IdentityRows(MetadataReader reader, ShapeHash hash)
    {
        foreach (var handle in reader.MemberReferences)
        {
            var parent = reader.GetMemberReference(handle).Parent;
            if (parent.Kind != HandleKind.TypeSpecification ||
                !IsArray(reader, reader.GetTypeSpecification((TypeSpecificationHandle)parent).Signature))
            {
                continue;
            }
            hash.Int(MetadataTokens.GetToken(handle));
            hash.Int(MetadataTokens.GetToken(parent));
            hash.Token(handle);
        }
        for (var row = 1; row <= reader.GetTableRowCount(TableIndex.StandAloneSig); row++)
        {
            var signature = reader.GetStandaloneSignature(MetadataTokens.StandaloneSignatureHandle(row)).Signature;
            var header = reader.GetBlobReader(signature).ReadSignatureHeader();
            if (header.Kind != SignatureKind.Method ||
                !UnmanagedCallingConventions.IsUnmanagedHeader((byte)header.CallingConvention))
            {
                continue;
            }
            hash.Int(row);
            hash.Signature(signature);
        }
    }

    private static bool IsArray(MetadataReader reader, BlobHandle specification) =>
        reader.GetBlobReader(specification).ReadSignatureTypeCode() == SignatureTypeCode.Array;

    private static void Files(MetadataReader reader, ShapeHash hash)
    {
        hash.Tag(1);
        foreach (var handle in reader.ManifestResources)
        {
            var resource = reader.GetManifestResource(handle);
            hash.String(resource.Name);
            hash.Int((int)resource.Attributes);
            hash.Long(resource.Offset);
            hash.Token(resource.Implementation);
        }
        hash.Tag(2);
        foreach (var handle in reader.ExportedTypes)
        {
            var exported = reader.GetExportedType(handle);
            hash.Int((int)exported.Attributes);
            hash.String(exported.Name);
            hash.String(exported.Namespace);
            hash.Token(exported.Implementation);
        }
        hash.Tag(3);
        foreach (var handle in reader.AssemblyFiles)
        {
            var file = reader.GetAssemblyFile(handle);
            hash.String(file.Name);
            hash.Blob(file.HashValue);
            hash.Int(file.ContainsMetadata ? 1 : 0);
        }
    }

    // Embedded resource data, which code may read.
    private static void Resources(PEReader image, ShapeHash hash)
    {
        hash.Tag(4);
        // A managed assembly always has its CLR header.
        var resources = image.PEHeaders.CorHeader!.ResourcesDirectory;
        if (resources.Size <= 0)
        {
            hash.Int(0);
            return;
        }
        var block = image.GetSectionData(resources.RelativeVirtualAddress);
        hash.Bytes(block.GetContent(0, Math.Min(resources.Size, block.Length)).AsSpan());
    }
}
