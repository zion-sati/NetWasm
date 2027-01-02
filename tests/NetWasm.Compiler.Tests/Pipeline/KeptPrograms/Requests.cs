// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

// A request to edit, and the compile kept before it.
internal static class Requests
{
    public static EarlyCutoffRequest Request { get; } = new(EmissionFixtures.Options, EmissionFixtures.Snapshot, EditedMethodFixtures.Preparation(),
        StageFixtures.Inputs with { Changes = new([new("App", AssemblyInputChange.BodiesChanged, [Edited.Definition.Key.MetadataToken])], 0) });

    public static KeptCompilation Kept(HostInteropManifest? manifest = null, params EntityKey[] editedSince) => new(new([1], [], [], []),
        new("", 96, manifest ?? StageFixtures.Manifest, [], [], null, false, null, null) { EditedSince = [.. editedSince] },
        EditedMethodFixtures.Plans(EditedMethodFixtures.Program(Edited, Other)), new(new(UnitStore.Empty), new(EditedMethodFixtures.Last())),
        UnitFunctionIndices.Empty);

    // A request whose last compile recorded the methods' contributions.
    public static EarlyCutoffRequest After(params (MethodInstanceModel Method, InputFingerprint Contribution)[] methods) => Request with
    {
        Inputs = Request.Inputs with
        {
            Previous = CompilationInputs.Empty with
            {
                Contributions = methods.ToFrozenDictionary(static method => method.Method.CanonicalName, static method =>
                    new MethodContributionRecord("App", method.Method.Definition.Key.MetadataToken, method.Contribution), StringComparer.Ordinal),
            },
        },
    };
}
