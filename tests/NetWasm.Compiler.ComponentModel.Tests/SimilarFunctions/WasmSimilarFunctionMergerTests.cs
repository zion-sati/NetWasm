// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSimilarFunctionMergerTests
{
    private static readonly byte[] FirstCallee = Body([], Get(0));
    private static readonly byte[] SecondCallee = Body([], Get(0), Get(0), [Add]);

    // Functions 0 and 1 are the callees; 2 and 3 differ in a constant and a callee; the shared body becomes function 4.
    private static readonly (uint Type, byte[] Body)[] Program =
    [
        (0, FirstCallee), (0, SecondCallee), (0, Body([], Get(0), Const(1), [Add], Call(0))), (0, Body([], Get(0), Const(2), [Add], Call(1))),
    ];

    [Fact]
    public void CopiesCallOneBodyAndKeepTheirIndices()
    {
        var result = Merger(new Choice(_ => true)).Merge(FunctionModule(Program));

        Assert.Equal(2, result.Functions);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("merged", result.Module));
        Assert.Equal([0u, 0u, 0u, 0u, 3u], parsed.Functions);
        Assert.Single(parsed.Tables);
        Assert.Equal(
        [
            Content(FirstCallee), Content(SecondCallee),
            Content(Body([], Get(0), Const(0), Const(1), Call(4))), Content(Body([], Get(0), Const(1), Const(2), Call(4))),
            Content(Body([], Get(0), Get(2), [Add], Get(1), CallIndirect(0, 0))),
        ], Bodies(result.Module));
    }

    // Two sets: the second one's shared body and slots follow the first one's. A set whose copies call the same
    // functions hands over no slot.
    [Fact]
    public void EverySetGetsItsOwnBody()
    {
        var result = Merger(new Choice(_ => true)).Merge(FunctionModule(
            [.. Program, (1, Body([], Const(8), [Drop])), (1, Body([], Const(9), [Drop]))]));

        Assert.Equal(4, result.Functions);
        var bodies = Bodies(result.Module);
        Assert.Equal(Content(Body([], Const(8), Call(7))), bodies[4]);
        Assert.Equal(Content(Body([], Get(0), Get(2), [Add], Get(1), CallIndirect(0, 0))), bodies[6]);
        Assert.Equal(Content(Body([], Get(0), [Drop])), bodies[7]);
    }

    // Function 2 stays as it is; 3 and 4 share the body that becomes function 5. The callees' lengths come by function index.
    [Fact]
    public void ACopyThatIsLeftOutKeepsItsBody()
    {
        var left = Body([], Get(0), Const(3), [Add], Call(1));
        var copies = new Copies(copy => copy.Function != 2);

        var result = Merger(new Choice(_ => true), copies).Merge(FunctionModule([.. Program, (0, left)]));

        Assert.Equal(2, result.Functions);
        var bodies = Bodies(result.Module);
        Assert.Equal(Content(Program[2].Body), bodies[2]);
        Assert.Equal(Content(Body([], Get(0), Const(2), Call(5))), bodies[3]);
        Assert.Equal([FirstCallee.Length - 1, SecondCallee.Length - 1, 9, 9, 9], copies.Lengths);
    }

    [Fact]
    public void OneCopyAloneSharesNothing()
    {
        var module = FunctionModule(Program);

        Assert.Same(module, Merger(new Choice(_ => true), new Copies(copy => copy.Function != 2)).Merge(module).Module);
    }

    [Fact]
    public void ASetThatDoesNotPayKeepsItsFunctions()
    {
        var module = FunctionModule(Program);

        var result = Merger(new Choice(_ => false)).Merge(module);

        Assert.Same(module, result.Module);
        Assert.Equal(0, result.Functions);
    }

    [Fact]
    public void WhatPaysIsAskedWithTheModulesFunctionCount()
    {
        var choice = new Choice(_ => false);

        Merger(choice).Merge(FunctionModule(Program));

        Assert.Equal([4u], choice.FunctionCounts);
    }

    // The module may run on an engine that knows one table only: functions that call different ones stay apart, and
    // functions that differ in constants share a body still.
    [Fact]
    public void WithoutRoomForATableOnlyConstantsMayDiffer()
    {
        var module = Module(
            Section(1, Vec(Types)), Section(3, Vec(U(0), U(0), U(0), U(0), U(1), U(1))), Section(4, Vec(FuncrefTable(1))), Section(7, Vec([.. Name("t"), 1, 0])),
            Section(10, Vec([.. Program.Select(function => function.Body), Body([], Const(8), [Drop]), Body([], Const(9), [Drop])])));

        var result = Merger(new Choice(_ => true)).Merge(module);

        Assert.Equal(2, result.Functions);
        Assert.Equal(Program.Select(function => Content(function.Body)), Bodies(result.Module).Take(4));
        Assert.Single(WasmMergeModule.Parse(new WasmMergeInput("merged", result.Module)).Tables);
    }

    // An import takes an index before the defined functions, and the module's own entries stand before the new ones.
    [Fact]
    public void ImportsAndTableEntriesComeBeforeWhatIsAdded()
    {
        var module = Module(
            Section(1, Vec(Types)), Section(2, Vec(ImportFunction("m", "a", 0), ImportFunction("m", "b", 0))), Section(3, Vec(U(0), U(0))),
            Section(4, Vec(FuncrefTable(1))), Section(13, Vec([0, 1])), Section(10, Vec(Body([], Get(0), Call(0)), Body([], Get(0), Call(1)))));

        var result = Merger(new Choice(_ => true)).Merge(module);

        Assert.Equal(
        [
            Content(Body([], Get(0), Const(1), Call(4))), Content(Body([], Get(0), Const(2), Call(4))),
            Content(Body([], Get(0), Get(1), CallIndirect(0, 0))),
        ], Bodies(result.Module));
    }

    [Fact]
    public void TheEditorMergesTheFileItReadsAndWritesTheResult()
    {
        var module = FunctionModule(Program);
        var files = new MemoryFiles { ["in.wasm"] = module };
        var merger = Merger(new Choice(_ => true));
        var editor = new WasmCoreModuleSimilarFunctionEditor(files, files, merger);

        Assert.Equal(2, editor.Merge("in.wasm", "out.wasm"));

        Assert.Equal(merger.Merge(module).Module, files["out.wasm"]);
        Assert.Throws<ArgumentException>(() => editor.Merge(" ", "out.wasm"));
        Assert.Throws<ArgumentException>(() => editor.Merge("in.wasm", " "));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleSimilarFunctionEditor(null!, files, merger));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleSimilarFunctionEditor(files, null!, merger));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleSimilarFunctionEditor(files, files, null!));
    }

    [Fact]
    public void RejectsAMissingModule() =>
        Assert.Throws<ArgumentNullException>(() => Merger(new Choice(_ => true)).Merge(null!));

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        object[] collaborators =
        [
            new WasmSimilarFunctionFinder(new WasmFunctionShapeReader()), new WasmFunctionTypeReader(), new WasmFunctionLengthReader(),
            new WasmSharedCopySelector(new WasmLoopCallReader()), new WasmSharedFunctionPlanner(),
            new WasmSharedFunctionTablePlacer(new WasmReferenceTypesReader()), new WasmSharedFunctionProfitability(), new WasmSharedFunctionSlotPlanner(),
            new WasmSharedFunctionTypePlanner(), new WasmSharedBodyWriter(), new WasmForwardingBodyWriter(),
            new WasmFunctionAdditionWriter(new WasmOffsetSectionGuard()),
        ];
        var constructor = Assert.Single(typeof(WasmSimilarFunctionMerger).GetConstructors());
        for (var missing = 0; missing < collaborators.Length; missing++)
        {
            object?[] arguments = [.. collaborators];
            arguments[missing] = null;
            var thrown = Assert.Throws<System.Reflection.TargetInvocationException>(() => constructor.Invoke(arguments));
            Assert.Equal(constructor.GetParameters()[missing].Name, Assert.IsType<ArgumentNullException>(thrown.InnerException).ParamName);
        }
    }

    private static WasmSimilarFunctionMerger Merger(IWasmSharedFunctionProfitability profitability, IWasmSharedCopySelector? copies = null) => new(
        new WasmSimilarFunctionFinder(new WasmFunctionShapeReader()), new WasmFunctionTypeReader(), new WasmFunctionLengthReader(),
        copies ?? new WasmSharedCopySelector(new WasmLoopCallReader()), new WasmSharedFunctionPlanner(),
        new WasmSharedFunctionTablePlacer(new WasmReferenceTypesReader()), profitability, new WasmSharedFunctionSlotPlanner(), new WasmSharedFunctionTypePlanner(),
        new WasmSharedBodyWriter(), new WasmForwardingBodyWriter(), new WasmFunctionAdditionWriter(new WasmOffsetSectionGuard()));

    private sealed class Choice(Func<WasmSharedFunction, bool> pays) : IWasmSharedFunctionProfitability
    {
        public List<uint> FunctionCounts { get; } = [];

        public bool Pays(WasmSharedFunction merged, uint functionCount)
        {
            FunctionCounts.Add(functionCount);
            return pays(merged);
        }
    }

    private sealed class Copies(Func<WasmFunctionCopy, bool> keeps) : IWasmSharedCopySelector
    {
        public IReadOnlyList<int?> Lengths { get; private set; } = [];

        public WasmSimilarFunctions Choose(byte[] coreModule, WasmSimilarFunctions functions, IReadOnlyList<int?> lengths)
        {
            Lengths = lengths;
            return functions with { Copies = [.. functions.Copies.Where(keeps)] };
        }
    }

    private sealed class MemoryFiles : Dictionary<string, byte[]>, IByteFileReader, IByteFileWriter
    {
        public byte[] Read(string path) => this[path];

        public void Write(string path, byte[] content) => this[path] = content;
    }
}
