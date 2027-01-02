// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Wasm.Tests.Planning;

public sealed class ModulePartsReaderTests
{
    private static readonly WasmFunctionType NoArguments = WasmFunctionType.Create(CliValueKind.Void);
    private static readonly EntityKey Method = new(new("App"), 0x06000001);

    // Functions 3 to 5 have symbols (FunctionNumbererTests.Symbols); the others go by their own names, whose order repeats
    // from compile to compile where several share one.
    [Fact]
    public void EveryFunctionHasANameOfItsOwn()
    {
        var data = ModuleDataPlan.Empty with
        {
            DataSegments = [new(16, [1, 2])],
            Placements = [KeyValuePair.Create(new StaticDataKey(StaticDataKind.StringLiteral, "s"), new StaticDataPlacement(16, 2))],
            NextAddress = 18,
        };

        var parts = Reader().Read(Plan(StackTraceMethodPlan.Disabled), data, [new("runtime", "allocate", NoArguments)],
            [Function("filter"), Function("filter"), Function("named"), Function("named"), Function("named"), Function("runtime.initialize")]);

        Assert.Equal(["generated:allocate#1", "generated:filter#1", "generated:filter#2", "a", "b", "c", "generated:runtime.initialize#1"],
            parts.Functions.OrderBy(static function => function.Value).Select(static function => function.Key));
        Assert.Equal([6], parts.StartFunctions);
        // A patch finds it by this name (ServedPatchPlanner).
        Assert.Equal(6, parts.Functions[RuntimeInitializerFunctionAppender.StateInitializerSymbol]);
        Assert.Equal((data.DataSegments, data.Placements, 18), (parts.Data, parts.Placements, parts.NextAddress));
        Assert.Null(parts.StackTraces);
    }

    [Fact]
    public void TheEntrysFunctionsAndTheModuleInitializersAreHowTheProgramStarts()
    {
        var parts = Reader().Read(Plan(StackTraceMethodPlan.Disabled), ModuleDataPlan.Empty, [],
            [Function("runtime.initialize"), Function("runtime.initialize-entry"), Function("own"), Function("netwasm.entry"),
                Function("netwasm.entry.callback"), Function("netwasm.entry.exit_code"), Function("runtime.register-added-type-objects")]);

        Assert.Equal([0], parts.StartFunctions);
        Assert.Equal([1, 3, 4, 5], parts.EntryFunctions.Order());
        Assert.Equal([6], parts.AddedTypeObjectFunctions);
        // An edit that adds Type objects finds it by this name (EditedFunctionEmitter).
        Assert.Equal(6, parts.Functions[RuntimeInitializerFunctionAppender.AddedTypeObjectsSymbol]);
    }

    [Fact]
    public void TheRuntimesDispatchersAndTheFiltersNumbersAreRead()
    {
        var data = ModuleDataPlan.Empty with { Filters = ImmutableDictionary<string, int>.Empty.Add("M@4", 1) };

        var parts = Reader().Read(Plan(StackTraceMethodPlan.Disabled), data, [new("runtime", "allocate", NoArguments)],
            [Function(RuntimeAbi.ManagedFilterDispatcher), Function("filter.1"), Function(RuntimeAbi.ManagedFinalizerDispatcher)]);

        Assert.Equal([1, 3], parts.RuntimeDispatchers.Order());
        Assert.Same(data.Filters, parts.Filters);
    }

    [Fact]
    public void TheSymbolsOfAProgramThatStartsByItselfAreThoseItsPlanGave()
    {
        var plan = StackTraceMethodPlan.Disabled with
        {
            DirectMethodIds = ImmutableDictionary<EntityKey, int>.Empty.Add(Method, 1),
            ConstructedMethodIds = ImmutableDictionary<string, int>.Empty.Add("G<int>", 2),
            Symbols = [new(1, "M"), new(2, "G<int>"), new(3, "M in a.cs:line 1")],
            LocationSymbols = ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty.Add(1, [new(0, 3)]),
        };

        var symbols = Reader().Read(Plan(plan), ModuleDataPlan.Empty, [], []).StackTraces!;

        Assert.Equal("M in a.cs:line 1", symbols.Names[3]);
        Assert.Equal((1, 2), (symbols.Methods[Method], symbols.Instances["G<int>"]));
        var lines = Assert.Single(symbols.Lines).Value;
        Assert.Equal((1, new StackTraceLocationSymbol(0, 3)), (lines.Method, Assert.Single(lines.Locations)));
        Assert.Empty(lines.Retired);
        Assert.Empty(lines.Free);
    }

    // They hold those of methods the program no longer has too.
    [Fact]
    public void TheSymbolsOfAProgramThatTakesARunningOnesPlaceAreItsNumbers()
    {
        var numbers = new StackTraceNumbers([], [], [], []);

        Assert.Same(numbers, Reader().Read(Plan(StackTraceMethodPlan.Disabled with { Symbols = [new(1, "M")], Numbers = numbers }),
            ModuleDataPlan.Empty, [], []).StackTraces);
    }

    [Fact]
    public void NeedsItsCollaboratorAndInputs()
    {
        var plan = Plan(StackTraceMethodPlan.Disabled);

        Assert.Throws<ArgumentNullException>("symbols", () => new ModulePartsReader(null!));
        Assert.Throws<ArgumentNullException>("plan", () => Reader().Read(null!, ModuleDataPlan.Empty, [], []));
        Assert.Throws<ArgumentNullException>("data", () => Reader().Read(plan, null!, [], []));
        Assert.Throws<ArgumentNullException>("imports", () => Reader().Read(plan, ModuleDataPlan.Empty, null!, []));
        Assert.Throws<ArgumentNullException>("functions", () => Reader().Read(plan, ModuleDataPlan.Empty, [], null!));
    }

    internal static WasmModulePlan Plan(StackTraceMethodPlan stackTraces) => new(new(WasmModuleProfile.CoreApplication, false), FinalizationPlan.Empty, [], [],
        [], stackTraces, [], new([], [], [], []), new([], OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing,
        OptionalFunctionIndex.Missing));

    private static ModulePartsReader Reader() => new(new FunctionNumbererTests.Symbols());

    private static WasmFunctionDefinition Function(string name) => new(name, NoArguments, []);
}
