// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

// Finds any exception type by name, with a parameterless constructor, one taking an object, one taking a message and one
// taking a message and an inner exception, and counts the lookups.
internal sealed class ExceptionSource : ITypeFinderFactory, ITypeFinder, IMethodRepository
{
    public const int MessageConstructor = 0x06000003;

    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly MethodDefinitionModel[] _methods =
    [
        Method(".ctor", isStatic: false, token: 0x06000001).Definition,
        Method(".ctor", parameters: [Reference], isStatic: false, token: 0x06000002).Definition,
        Method(".ctor", parameters: [Text], isStatic: false, token: MessageConstructor).Definition,
        Method(".ctor", parameters: [Text, Reference], isStatic: false, token: 0x06000004).Definition,
    ];

    public List<string> Lookups { get; } = [];

    public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => this;

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        Lookups.Add(fullName);
        var separator = fullName.LastIndexOf('.');
        return new(Key(0x02000001), fullName[..separator], fullName[(separator + 1)..], false, [], [.. _methods.Select(method => method.Key)]);
    }

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods.Single(method => method.Key == key);
}
