// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

// One assembly's compiles in turn, each knowing the assembly's definitions as the one before did.
internal sealed class EditedAssembly : IDisposable
{
    private readonly List<ManagedAssembly> _versions = [];

    internal EditedAssembly(string source) => Edit(source);

    internal CompilationInputs Inputs { get; private set; } = CompilationInputs.Empty;
    internal ManagedAssembly Current => _versions[^1];

    internal AssemblyInputDelta Edit(string source)
    {
        using var compiled = CompiledAssembly.Of(source);
        var assembly = compiled.Parse(definitions: KeptDefinitionAssignerFactory.Create(Inputs));
        _versions.Add(assembly);
        var last = Inputs;
        Inputs = CompilationInputReaderFactory.Create().Read(new MetadataCompilationSnapshot([assembly], assembly.Identity, [], [], []),
            last, ImmutableHashSet.Create("Fixture"));
        return new AssemblyInputComparer().Compare(last.Find("Fixture"), Inputs.Assemblies.Single());
    }

    // Each definition by its token: the names of its type and itself, and a member's type or signature.
    internal Dictionary<int, string> Describe() => Current.Types.Values
        .Select(type => (type.Key.MetadataToken, $"{type.Namespace}.{type.Name}"))
        .Concat(Current.Methods.Values.Select(method => (method.Key.MetadataToken,
            $"{Name(method.DeclaringType)}::{method.Name}({string.Join(',', method.Signature.ParameterSignatureTypes)}):{method.Signature.ReturnSignatureType}")))
        .Concat(Current.Fields.Values.Select(field => (field.Key.MetadataToken, $"{Name(field.DeclaringType)}::{field.Name}:{field.SignatureType}")))
        .ToDictionary(definition => definition.MetadataToken, definition => definition.Item2);

    internal int Token(string name) => Describe().Single(definition => definition.Value.Contains(name, StringComparison.Ordinal)).Key;

    private string? Name(NetWasm.Compiler.Core.EntityKey type) => Current.Types[type.MetadataToken].Name;

    public void Dispose()
    {
        foreach (var version in _versions) version.Dispose();
    }
}
