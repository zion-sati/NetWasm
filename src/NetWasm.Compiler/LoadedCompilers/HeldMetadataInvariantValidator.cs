// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Validates the definitions of the assemblies that changed since the last compile. Each definition of an assembly has a key of that
/// assembly, and no two assemblies share an identity, so none of them can be a duplicate of one that was validated before.
/// </summary>
internal sealed class HeldMetadataInvariantValidator(
    IMetadataInvariantValidator definitions, ICompilerInvariantExceptionFactory exceptions, HeldAssemblies last, HeldAssemblies next) : IMetadataInvariantValidator
{
    private readonly IMetadataInvariantValidator _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ICompilerInvariantExceptionFactory _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));
    private readonly HeldAssemblies _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly HeldAssemblies _next = next ?? throw new ArgumentNullException(nameof(next));

    public void Validate(MetadataCompilationSnapshot metadata, ITypeRepository types, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var identities = new HashSet<AssemblyIdentity>();
        foreach (var assembly in metadata.Assemblies)
        {
            if (!identities.Add(assembly.Identity)) throw _exceptions.Create($"duplicate assembly identity '{assembly.Identity.Name}'");
        }
        var changed = metadata.Assemblies.Where(assembly => !_last.Validated.Contains(assembly.Metadata)).ToArray();
        foreach (var assembly in changed)
        {
            var keys = assembly.Types.Values.Select(static type => type.Key).Concat(assembly.Methods.Values.Select(static method => method.Key));
            foreach (var key in keys)
            {
                if (key.Assembly != assembly.Identity) throw _exceptions.Create($"'{assembly.Identity.Name}' defines '{key}', which is another assembly's");
            }
        }
        _definitions.Validate(metadata with
        {
            Types = [.. changed.SelectMany(static assembly => assembly.Types.Values)],
            Methods = [.. changed.SelectMany(static assembly => assembly.Methods.Values)],
        }, types, symbols);
        _next.Validated = metadata.Assemblies.Select(static assembly => (object)assembly.Metadata).ToHashSet(ReferenceEqualityComparer.Instance);
    }
}
