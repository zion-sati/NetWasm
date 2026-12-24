// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.RectangularAddresses.RectangularAddressFixtures;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// The local that holds an evaluation stack slot is the one the local layout planner assigns it on the target.
public sealed class EvaluationStackLocalReaderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsTheLocalThePlannerAssignsOnTheTarget(bool memory64)
    {
        var layouts = new RecordingLayoutProvider(memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32);
        var context = CreateMethodEmissionContext(4);
        var reader = new EvaluationStackLocalReader(layouts);

        foreach (var slot in new[] { 0, 1, 2 })
        {
            foreach (var kind in new[] { CliValueKind.ManagedReference, CliValueKind.I4 })
            {
                Assert.Equal(
                    WasmLocalLayoutPlanner.GetEvaluationStackLocal(context.StackLocals, slot, kind, layouts.Target),
                    reader.Read(context, slot, kind));
            }
        }
    }

    [Fact]
    public void RequiresTheTargetLayout() =>
        Assert.Throws<ArgumentNullException>(() => new EvaluationStackLocalReader(null!));
}
