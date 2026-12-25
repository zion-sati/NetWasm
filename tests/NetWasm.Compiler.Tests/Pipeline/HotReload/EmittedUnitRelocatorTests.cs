// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class EmittedUnitRelocatorTests
{
    private static readonly RuntimeImportSelection Imports = new(WasmModuleProfile.CoreApplication, false);
    private static readonly ImmutableDictionary<int, int> Moves = ImmutableDictionary<int, int>.Empty.Add(0, 5).Add(1, 2);

    [Fact]
    public void TheCompilesIndicesAndPlansBecomeTheRunningPrograms()
    {
        var (before, after) = (Target(Imports), Target(Imports));
        using var units = new CompiledUnitState(null)
        {
            Target = before,
            FunctionIndices = UnitFunctionIndices.Write([KeyValuePair.Create("a", 0), KeyValuePair.Create("b", 1)], 7),
        };

        new EmittedUnitRelocator(EmissionFixtures.Fake<IFunctionIndexRelocator>((_, arguments) =>
        {
            Assert.Same(before, arguments[0]);
            Assert.Same(Moves, arguments[1]);
            return after;
        })).Relocate(units, Moves);

        var written = UnitFunctionIndices.Read(units.FunctionIndices!);
        Assert.Equal((5, 2, 7), (written.Functions["a"], written.Functions["b"], written.ImportedFunctions));
        Assert.Same(after, units.Target);
    }

    [Fact]
    public void NeedsItsCollaboratorAndInputs()
    {
        var relocator = new EmittedUnitRelocator(EmissionFixtures.Fake<IFunctionIndexRelocator>(static (_, _) => null));
        using var units = new CompiledUnitState(null);

        Assert.Throws<ArgumentNullException>("targets", () => new EmittedUnitRelocator(null!));
        Assert.Throws<ArgumentNullException>("units", () => relocator.Relocate(null!, Moves));
        Assert.Throws<ArgumentNullException>("functions", () => relocator.Relocate(units, null!));
    }

    // Plans of a module without functions, in which nothing reads the program's own.
    internal static InstructionModuleTarget Target(RuntimeImportSelection imports) => new(new([], [], [], []), null!, new(new Dictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata>(), [], [], ImmutableDictionary<string, StaticInitializerGuard>.Empty, 0), null!, null!, null!, null!,
        [], ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty, StackTraceMethodPlan.Disabled, imports, null!, null!, [], null!);
}
