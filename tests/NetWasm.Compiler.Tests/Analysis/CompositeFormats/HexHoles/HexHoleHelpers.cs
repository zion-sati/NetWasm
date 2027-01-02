// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

// CoreLib's InterpolatedHexHoles, with a helper of each name.
internal sealed class HexHoleHelpers : ITypeFinder, IMethodRepository, IMethodInstanceResolver, ISymbolFormatter
{
    private static readonly string[] Names = ["AppendDefault", "AppendDefaultAligned", "AppendBuilder", "AppendBuilderAligned"];
    private static readonly EntityKey Owner = new(HandlerCode.Assembly, 0x02000009);

    public int Lookups { get; private set; }

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        Assert.Equal("System.Text.InterpolatedHexHoles", fullName);
        Lookups++;
        return new(Owner, "System.Text", "InterpolatedHexHoles", false, [],
            [.. Enumerable.Range(0, Names.Length).Select(index => new EntityKey(HandlerCode.Assembly, 0x06000000 + index))]);
    }

    public MethodDefinitionModel GetMethod(EntityKey key) => new(key, Owner, Names[key.MetadataToken - 0x06000000], true,
        MethodSignatureModel.Create(CliValueKind.Void), 1)
    { GenericArity = 1 };

    public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
        int ilOffset, CliGenericContext? genericContext = null)
    {
        var method = GetMethod(new(source, metadataToken));
        Assert.Equal(method.Name, methodDisplayName);
        return new(method, HandlerCode.Builder, genericContext!.Value.MethodArguments, method.Signature);
    }

    public string Format(EntityKey key) => key.ToString();

    public string Format(MethodDefinitionModel method) => method.Name;
}
