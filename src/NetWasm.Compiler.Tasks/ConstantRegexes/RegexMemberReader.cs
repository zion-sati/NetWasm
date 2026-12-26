// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class RegexMemberReader(ISignatureTypeProvider<string, object?> types, IRegexOverloadValidator overloads) : IRegexMemberReader
{
    // The assemblies a program names Regex through: its own, .NET Standard's, and .NET Framework's.
    private static readonly ImmutableHashSet<string> Scopes =
        ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, "System.Text.RegularExpressions", "netstandard", "System", "mscorlib");

    private static readonly ImmutableHashSet<string> Methods = ImmutableHashSet.Create(StringComparer.Ordinal,
        "IsMatch", "Match", "Matches", "Replace", "Split", "Count", "EnumerateMatches", "EnumerateSplits");

    private readonly ISignatureTypeProvider<string, object?> _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IRegexOverloadValidator _overloads = overloads ?? throw new ArgumentNullException(nameof(overloads));

    public IReadOnlyDictionary<int, RegexMember> Read(MetadataReader metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var members = new Dictionary<int, RegexMember>();
        var regex = metadata.TypeReferences.Where(handle => IsRegex(metadata, metadata.GetTypeReference(handle)))
            .Select(handle => (EntityHandle)handle).ToHashSet();
        if (regex.Count == 0)
            return members;
        foreach (var handle in metadata.MemberReferences)
        {
            var reference = metadata.GetMemberReference(handle);
            if (regex.Contains(reference.Parent) && reference.GetKind() == MemberReferenceKind.Method && Member(metadata, reference) is { } member)
                members.Add(MetadataTokens.GetToken(handle), member);
        }
        return members;
    }

    private static bool IsRegex(MetadataReader metadata, TypeReference type) =>
        type.ResolutionScope.Kind == HandleKind.AssemblyReference &&
        metadata.StringComparer.Equals(type.Name, "Regex") &&
        metadata.StringComparer.Equals(type.Namespace, "System.Text.RegularExpressions") &&
        Scopes.Contains(metadata.GetString(metadata.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).Name));

    private RegexMember? Member(MetadataReader metadata, MemberReference reference)
    {
        var name = metadata.GetString(reference.Name);
        var constructs = name == RegexMember.Constructor;
        if (!constructs && !Methods.Contains(name))
            return null;
        var signature = reference.DecodeMethodSignature(_types, null);
        if (signature.Header.IsInstance != constructs)
            return null;
        var member = new RegexMember(name, signature.ParameterTypes, signature.ReturnType);
        return _overloads.Accepts(member) ? member : null;
    }
}
