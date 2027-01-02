// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// A lambda or a local function an edit took away is left out, as a closure's type is (<see cref="RunningTypeReader"/>): the C#
/// compiler makes and drops those as code around them changes, and a delegate of one still calls its function
/// (<c>KeptDelegateTargetEmitter</c>). Any other method that is gone starts the program again.
/// </summary>
internal sealed class RunningCallableReader(IRunningTypeReader types) : IRunningCallableReader
{
    private readonly IRunningTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));

    public CutoffFinding<MethodInstanceModel[]> Read(UnitProgramFacts program, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var edited = request.Options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal);
        var defined = request.Metadata.Methods.Select(static method => method.Key).Where(key => edited.Contains(key.Assembly.Name)).ToHashSet();
        var gone = program.CallableMethods.Select(static method => method.Definition)
            .Where(key => edited.Contains(key.Assembly.Name) && !defined.Contains(key)).ToHashSet();
        if (gone.Count != 0 && !gone.IsSubsetOf(Generated(request)))
            return CutoffFinding<MethodInstanceModel[]>.Blocked("a method that a delegate may call is gone");
        var methods = program.CallableMethods.Where(method => !gone.Contains(method.Definition))
            .Select(method => UnitMethodInstanceCodec.Decode(method, metadata.Methods, metadata.Fields)).ToArray();
        if (!_types.Read(program with { AllocatedTypes = [.. methods.SelectMany(Types).Distinct()] }, request).Holds(out var present, out var removed))
            return CutoffFinding<MethodInstanceModel[]>.Blocked(removed);
        var known = present.ToHashSet();
        return methods.Where(method => Types(method).All(known.Contains)).ToArray();
    }

    private static IEnumerable<CliTypeIdentity> Types(MethodInstanceModel method) => method.MethodArguments.Prepend(method.DeclaringType);

    // The definitions of the last compile that the C# compiler named.
    private static HashSet<EntityKey> Generated(EarlyCutoffRequest request) =>
        [.. request.Inputs.Previous.Assemblies.Where(static assembly => assembly.Detail is not null)
            .SelectMany(static assembly => assembly.Detail!.Definitions.Values.Where(static definition => definition.GeneratedName is not null)
                .Select(definition => new EntityKey(new(assembly.Name), definition.Token)))];
}
