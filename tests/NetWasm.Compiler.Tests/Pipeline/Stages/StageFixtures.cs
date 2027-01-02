// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Emission;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

// What the compile's stages work on.
internal static class StageFixtures
{
    public static ReachableProgram Program { get; } = ValidationTestData.Program();

    public static CompilationPreparation Prepared { get; } = EmissionFixtures.Preparation(Program);

    public static ProgramMetadata Metadata { get; } = new(EmissionFixtures.Snapshot, ValidationTestData.Symbols(), null);

    public static HostInteropManifest Manifest { get; } = new(1, "wasm32", new(0, 1, 8), new(4, 0, 0, 0, 0, 0, 0), [], []);

    public static CompilationInputObservation Inputs { get; } = new("units", CompilationInputs.Empty, CompilationInputs.Empty,
        new CompilationInputComparer(new AssemblyInputComparer()).Compare(CompilationInputs.Empty, CompilationInputs.Empty));

    public static CompilationLayouts Layouts { get; } = new(EmissionFixtures.Layouts());

    public static CompilationEmission Emission { get; } = new(new([], []), new([], [], []), readsTypeNames: false,
        new(new WasmModuleEmissionResult([41, 42], 96, [], [])), NetWasm.Compiler.Core.Numbering.ProgramNumbers.None, NoRuntimeIntrinsics.Instance);

    public static CompilationRun Run(CompilerOptions? options = null) => new(options ?? EmissionFixtures.Options, null);

    public static ICompilerProgressReporter Progress(List<CompilerProgressStage>? stages = null) =>
        EmissionFixtures.Fake<ICompilerProgressReporter>((_, arguments) =>
        {
            stages?.Add((CompilerProgressStage)arguments[0]!);
            return null;
        });

    // Accepts every call.
    public static T Silent<T>() where T : class => EmissionFixtures.Fake<T>((_, _) => null);

    // Keeps each call's arguments.
    public static T Recording<T>(List<object?[]> calls, object? result = null) where T : class =>
        EmissionFixtures.Fake<T>((_, arguments) =>
        {
            calls.Add(arguments);
            return result;
        });
}

// A span cannot be boxed by a dispatch proxy.
internal sealed class WrittenModules : ICompilerEmissionDiagnosticArtifactWriter
{
    public List<byte[]> Modules { get; } = [];

    public void WriteEmission(CompilerOptions options, ReadOnlySpan<byte> bytes) => Modules.Add(bytes.ToArray());
}
