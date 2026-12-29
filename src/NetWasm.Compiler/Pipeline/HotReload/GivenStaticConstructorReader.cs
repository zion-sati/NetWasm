// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A constructor that was taken away is forgotten: if a later edit gives the class one again, that is its first.
internal sealed class GivenStaticConstructorReader(IFirstStaticConstructorReader first, IAddedDefinitionReader definitions) : IGivenStaticConstructorReader
{
    private readonly IFirstStaticConstructorReader _first = first ?? throw new ArgumentNullException(nameof(first));
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public ImmutableArray<GivenStaticConstructor> Read(CompilationInputObservation inputs, ImmutableArray<GivenStaticConstructor> last, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(metadata);
        // A field that an edit took away and this one brings back was none of the class's just before.
        var added = _definitions.Read(inputs.Changes, HandleKind.FieldDefinition)
            .Concat(inputs.Changes.Assemblies.SelectMany(static assembly => assembly.Returned.Select(token => new EntityKey(new(assembly.Name), token)))).ToHashSet();
        ImmutableArray<GivenStaticConstructor> given =
        [
            .. _first.Read(inputs, metadata).Select(constructor => new GivenStaticConstructor(constructor.Key,
                [.. metadata.Types.GetTypeDefinition(constructor.DeclaringType).Fields.Where(field => !added.Contains(field) && metadata.Fields.GetField(field).IsStatic)])),
        ];
        return [.. last.Where(earlier => given.All(now => now.Constructor != earlier.Constructor) &&
            inputs.Current.Find(earlier.Constructor.Assembly.Name)?.Detail?.Bodies.ContainsKey(earlier.Constructor.MetadataToken) == true), .. given];
    }
}
