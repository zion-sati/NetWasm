// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ManagedThrowFunctionAppenderTests
{
    private static readonly AssemblyIdentity Assembly = EmitterTestSupport.EntryKey.Assembly;

    [Fact]
    public void MissingPlanAppendsNothing()
    {
        var functions = new List<WasmFunctionDefinition>();
        var finder = new Finder(ImmutableDictionary<int, int>.Empty);

        CreateAppender(finder: finder).Append(
            functions,
            OptionalFunctionIndex.Missing,
            OptionalFunctionIndex.Missing,
            [],
            new ThrowFunctionIndices());

        Assert.Empty(functions);
        Assert.Equal(0, finder.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PresentPlansAppendNonInlineableThrowFunctionsInIndexOrder(bool rethrow)
    {
        var functions = new List<WasmFunctionDefinition>();
        var imports = WasmRuntimeImports.CreateCatalog();

        CreateAppender(imports).Append(
            functions,
            OptionalFunctionIndex.At(37),
            rethrow ? OptionalFunctionIndex.At(38) : OptionalFunctionIndex.Missing,
            [],
            new ThrowFunctionIndices());

        Assert.Equal(
            rethrow ? ["managed.throw", "managed.rethrow"] : ["managed.throw"],
            functions.Select(static function => function.Name));
        AssertThrowFunction(functions[0], imports.Resolve(RuntimeImportSymbol.BeginThrow), []);
        if (rethrow)
        {
            AssertThrowFunction(functions[1], imports.Resolve(RuntimeImportSymbol.BeginRethrow), []);
        }
    }

    // The getters are found among the emitted methods for managed.throw, which dispatches on them first; managed.rethrow
    // is thrown without a tag and neither finds nor dispatches.
    [Fact]
    public void TheThrowFunctionDispatchesOnTheGettersItIsHandedAndTheRethrowFunctionDoesNot()
    {
        var getters = new Dictionary<int, int> { [3] = 50 };
        var finder = new Finder(getters);
        var emitter = new Emitter();
        var functions = new List<WasmFunctionDefinition>();
        var imports = WasmRuntimeImports.CreateCatalog();
        var methods = ImmutableArray.Create(new ManagedDefinitionEmission(default!, new(Assembly, 0x06000010)));
        var indices = new ThrowFunctionIndices();

        CreateAppender(imports, finder, emitter).Append(
            functions, OptionalFunctionIndex.At(37), OptionalFunctionIndex.At(38), methods, indices);

        Assert.Equal(1, finder.Calls);
        Assert.Equal(methods, finder.Methods);
        Assert.Same(indices, finder.Indices);
        Assert.Same(getters, Assert.Single(emitter.Calls));
        AssertThrowFunction(functions[0], imports.Resolve(RuntimeImportSymbol.BeginThrow), [WasmOpcodes.Unreachable]);
        AssertThrowFunction(functions[1], imports.Resolve(RuntimeImportSymbol.BeginRethrow), []);
    }

    [Fact]
    public void ConstructorAndAppenderRejectMissingDependencies()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var writers = new GeneratedFunctionWriterFactory();
        var finder = new Finder(ImmutableDictionary<int, int>.Empty);
        var emitter = new Emitter();

        Assert.Throws<ArgumentNullException>(() => new ManagedThrowFunctionAppender(null!, imports, finder, emitter));
        Assert.Throws<ArgumentNullException>(() => new ManagedThrowFunctionAppender(writers, null!, finder, emitter));
        Assert.Throws<ArgumentNullException>(() => new ManagedThrowFunctionAppender(writers, imports, null!, emitter));
        Assert.Throws<ArgumentNullException>(() => new ManagedThrowFunctionAppender(writers, imports, finder, null!));
        Assert.Throws<ArgumentNullException>(() =>
            CreateAppender(imports).Append(
                null!,
                OptionalFunctionIndex.At(0),
                OptionalFunctionIndex.Missing,
                [],
                new ThrowFunctionIndices()));
        Assert.Throws<ArgumentNullException>(() =>
            CreateAppender(imports).Append(
                [],
                OptionalFunctionIndex.At(0),
                OptionalFunctionIndex.Missing,
                [],
                null!));
    }

    // The appender composed of its real actors: a check passes its kind's tag; managed.throw calls the CoreLib getter
    // for it and throws the exception the getter returns, and throws any other argument as it is.
    [Fact]
    public void ComposedOfItsActorsTheThrowFunctionReplacesATagWithItsGettersException()
    {
        var helpers = new EntityKey(Assembly, 0x02000010);
        var method = new MethodDefinitionModel(
            new(Assembly, 0x06000010), helpers, "GetIndexOutOfRangeException", true, new(CliValueKind.Void, []), 1);
        var program = new ThrowProgram([method])
        {
            Types = { [helpers] = new(helpers, "System", "RuntimeExceptionHelpers", false, [], []) },
        };
        var imports = WasmRuntimeImports.CreateCatalog();
        var functions = new List<WasmFunctionDefinition>();

        new ManagedThrowFunctionAppender(
            new GeneratedFunctionWriterFactory(),
            imports,
            new ExceptionGetterFinder(program, program),
            new ExceptionGetterDispatchEmitter(new RecordingLayoutProvider())).Append(
                functions,
                OptionalFunctionIndex.At(37),
                OptionalFunctionIndex.At(38),
                [new ManagedDefinitionEmission(default!, method.Key)],
                new ThrowFunctionIndices { [method.Key] = 51 });

        Assert.Equal(
            [
                0,
                WasmOpcodes.LocalGet, 0, WasmOpcodes.I32Constant, 1, WasmOpcodes.I32Subtract,
                WasmOpcodes.I32Constant, RuntimeExceptionGetters.TagLimit - 1, WasmOpcodes.I32LessThanUnsigned,
                WasmOpcodes.If, WasmOpcodes.EmptyBlockType,
                WasmOpcodes.LocalGet, 0, WasmOpcodes.I32Constant, (byte)RuntimeExceptionGetters.Tag(ManagedExceptionKind.IndexOutOfRange),
                WasmOpcodes.I32Equal, WasmOpcodes.If, WasmOpcodes.EmptyBlockType,
                WasmOpcodes.Call, 51, WasmOpcodes.LocalSet, 0, WasmOpcodes.Branch, 1, WasmOpcodes.End,
                WasmOpcodes.Unreachable, WasmOpcodes.End,
                WasmOpcodes.LocalGet, 0,
                WasmOpcodes.Call, (byte)imports.Resolve(RuntimeImportSymbol.BeginThrow),
                WasmOpcodes.LocalGet, 0,
                WasmOpcodes.Throw, 0,
                WasmOpcodes.End,
            ],
            functions[0].Body);
        AssertThrowFunction(functions[1], imports.Resolve(RuntimeImportSymbol.BeginRethrow), []);
    }

    private static void AssertThrowFunction(WasmFunctionDefinition function, int beginImport, byte[] dispatch)
    {
        Assert.Equal(CliValueKind.Void, function.Type.Result);
        Assert.Equal(
            [CliValueKind.ManagedReference],
            function.Type.Parameters.ToArray());
        Assert.True(function.IsNoInlining);
        Assert.False(function.IsAggressiveInlining);
        Assert.Equal(
            [
                0,
                .. dispatch,
                WasmOpcodes.LocalGet, 0,
                WasmOpcodes.Call, (byte)beginImport,
                WasmOpcodes.LocalGet, 0,
                WasmOpcodes.Throw, 0,
                WasmOpcodes.End,
            ],
            function.Body);
    }

    private static ManagedThrowFunctionAppender CreateAppender(
        IRuntimeImportResolver? imports = null,
        IExceptionGetterFinder? finder = null,
        IExceptionGetterDispatchEmitter? emitter = null) => new(
            new GeneratedFunctionWriterFactory(),
            imports ?? WasmRuntimeImports.CreateCatalog(),
            finder ?? new Finder(ImmutableDictionary<int, int>.Empty),
            emitter ?? new Emitter());

    private sealed class Finder(IReadOnlyDictionary<int, int> getters) : IExceptionGetterFinder
    {
        public int Calls { get; private set; }

        public ImmutableArray<ManagedDefinitionEmission> Methods { get; private set; }

        public IFunctionIndexResolver? Indices { get; private set; }

        public IReadOnlyDictionary<int, int> Find(
            ImmutableArray<ManagedDefinitionEmission> methods,
            IFunctionIndexResolver functionIndices)
        {
            Calls++;
            Methods = methods;
            Indices = functionIndices;
            return getters;
        }
    }

    private sealed class Emitter : IExceptionGetterDispatchEmitter
    {
        public List<IReadOnlyDictionary<int, int>> Calls { get; } = [];

        public void Emit(IWasmInstructionWriter code, IReadOnlyDictionary<int, int> getters)
        {
            Calls.Add(getters);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        }
    }
}
