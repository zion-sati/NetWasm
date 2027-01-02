// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class StackTraceFramePlannerTests
{
    private static readonly MethodInstanceModel Method = Instance(0x06000050);
    private static readonly MethodInstanceModel Constructed = Instance(0x06000051, Generic);

    // A copy for known arguments has its method's frame: a definition's after the compiled ones, a constructed method's once.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACopyHasItsMethodsFrame(bool compiled)
    {
        var frames = Plan(true, [0x06000001], [Copy(Method, 0), Copy(Method, 1), Copy(Constructed, 0), Copy(Constructed, 1), .. compiled ? [Constructed] : Array.Empty<MethodInstanceModel>()]);

        Assert.True(frames.Enabled);
        Assert.Equal([EntryKey, Key(0x06000050)], frames.Direct);
        Assert.Equal([new(Constructed.CanonicalName, Key(0x06000051))], frames.Constructed);
    }

    [Fact]
    public void ACompiledDefinitionsCopyAddsNoFrame() =>
        Assert.Equal([Key(0x06000050), EntryKey], Plan(true, [0x06000050, 0x06000001], [Copy(Method, 0)]).Direct);

    [Fact]
    public void WithoutStackTracesOnlyTheDefinitionsAreGiven()
    {
        var frames = Plan(false, [0x06000001], [Copy(Method, 0), Constructed]);

        Assert.False(frames.Enabled);
        Assert.Equal([EntryKey], frames.Direct);
        Assert.Empty(frames.Constructed);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var planner = new StackTraceFramePlanner(new Frames());
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, Definitions([])));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Request(), null!));
    }

    private static MethodInstanceModel Copy(MethodInstanceModel method, int argument) =>
        method with { KnownArguments = KnownArgumentSet.Of([new(argument, KnownNull.Instance)]) };

    private static Frames Plan(bool enabled, int[] methods, MethodInstanceModel[] constructed)
    {
        var frames = new Frames();
        var request = Request() with
        {
            EmitStackTrace = enabled,
            MethodInstances = constructed.ToImmutableDictionary(static method => method.CanonicalName),
        };
        Assert.Same(frames.Result, new StackTraceFramePlanner(frames).Plan(
            request, Definitions(methods, [.. constructed.Select(static method => method.CanonicalName)])));
        Assert.Same(request.SourceLocations, frames.Locations);
        return frames;
    }

    private sealed class Frames : IStackTraceMethodPlanBuilder
    {
        public StackTraceMethodPlan Result { get; } = StackTraceMethodPlan.Disabled with { StringTypeId = 5 };
        public bool Enabled { get; private set; }
        public ImmutableArray<EntityKey> Direct { get; private set; }
        public ImmutableArray<StackTraceConstructedMethod> Constructed { get; private set; }
        public object? Locations { get; private set; }

        public StackTraceMethodPlan Build(bool enabled, ImmutableArray<EntityKey> directMethods,
            ImmutableArray<StackTraceConstructedMethod> constructedMethods,
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sourceLocations, StackTraceNumbers? running)
        {
            (Enabled, Direct, Constructed, Locations) = (enabled, directMethods, constructedMethods, sourceLocations);
            return Result;
        }
    }
}
