// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A definition keeps its token over the edits that take it away, so one that is back is no added one: only its body is new.
internal sealed class FirstStaticConstructorReader(IAddedDefinitionReader definitions) : IFirstStaticConstructorReader
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public ImmutableArray<MethodDefinitionModel> Read(CompilationInputObservation inputs, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(metadata);
        var types = _definitions.Read(inputs.Changes, HandleKind.TypeDefinition).ToHashSet();
        return [.. inputs.Changes.Assemblies.Where(static assembly => assembly.Change != AssemblyInputChange.Joined)
            .SelectMany(assembly => Bodies(inputs.Current, assembly.Name).Except(Bodies(inputs.Previous, assembly.Name)).Order()
                .Select(token => metadata.Methods.GetMethod(new(new(assembly.Name), token))))
            .Where(method => method.Name == ".cctor" && !types.Contains(method.DeclaringType))];
    }

    private static ImmutableArray<int> Bodies(CompilationInputs inputs, string assembly) => inputs.Find(assembly)?.Detail?.Bodies.Keys ?? [];
}
