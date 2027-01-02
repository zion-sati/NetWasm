// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

public sealed class BarebonesModuleEmitterTests
{
    private static readonly byte[] KeepsAFrame = [0, WasmOpcodes.GlobalGet, 0, 0x1a, WasmOpcodes.End];
    private static readonly byte[] KeepsNothing = [0, WasmOpcodes.End];

    // The module imports what the program declares, and exports its memory and the program's own functions.
    [Fact]
    public void TheModuleHoldsWhatTheProgramDeclares()
    {
        var fixture = new Fixture();
        var data = ModuleDataPlan.Empty with
        {
            StaticDataEnd = BarebonesMemory.StackSize + 20,
            DataSegments = [new(BarebonesMemory.StackSize, [0, 7]), new(BarebonesMemory.StackSize + 16, [0, 0, 0, 0])],
        };

        Assert.Equal(fixture.Result with { FunctionTableSize = 2 }, fixture.Emit(data));

        Assert.Equal(["imports", "pointers", "managed", "constructed", "dispatches", "static", "exported", "table", "start", "memory", "result"], fixture.Order);
        var built = fixture.Built;
        Assert.Equal(fixture.Imports, built.Module.FunctionImports);
        Assert.Equal([new("memory", 0, WasmExportKind.Memory), new("add", 9), new("sum", 8)], built.Module.Exports);
        Assert.Equal([0, 7], Assert.Single(built.Module.DataSegments).Data);
        Assert.Equal(new WasmModuleMemory(17), built.Module.DefinedMemory);
        Assert.Equal(42, built.Module.StartFunction);
        Assert.False(built.Module.IncludeManagedExceptionTag);
        Assert.Empty(built.RuntimeFeatures);
        Assert.Equal(data.StaticDataEnd, built.StaticDataEnd);
        Assert.Equal(fixture.Target.Plan.NativeImports.Methods, built.NativeImports.Methods);
        Assert.Same(fixture.Table, built.Module.Table);
        Assert.Null(built.Module.SharedStorage);
    }

    // A module that calls a linked library takes the memory, the stack and the table the library is linked with.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALinkedLibraryBringsTheMemory(bool hasTable)
    {
        var fixture = new Fixture(linksLibrary: true) { HasTable = hasTable };

        var emitted = fixture.Emit(ModuleDataPlan.Empty);

        Assert.DoesNotContain("memory", fixture.Order);
        var module = fixture.Built.Module;
        Assert.Null(module.DefinedMemory);
        Assert.Equal(("netwasm.runtime.v1", "memory"), (module.MemoryImportModule, module.MemoryImportName));
        Assert.Equal(new WasmSharedStorage("netwasm.runtime.v1", "__stack_pointer", "__indirect_function_table"), module.SharedStorage);
        Assert.Equal(hasTable ? 2 : 1, emitted.FunctionTableSize);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyAModuleWithExceptionsHasTheirTag(bool exceptions)
    {
        var fixture = new Fixture();

        var emitted = fixture.Emitter.Emit(fixture.Target with { Request = fixture.Target.Request with { BarebonesExceptions = exceptions } });

        Assert.Equal(exceptions, fixture.Built.Module.IncludeManagedExceptionTag);
        Assert.Equal(exceptions, emitted.BarebonesExceptions);
    }

    // The module defines the functions behind its pointers, so it neither imports them nor asks for the object a linker would add.
    [Fact]
    public void PointersNeedNoImport()
    {
        var fixture = new Fixture();

        fixture.Emit(ModuleDataPlan.Empty);

        var trampoline = Assert.Single(fixture.Target.Plan.NativeImports.CallSites.Trampolines);
        Assert.Empty(fixture.Collected.NativeCallbacks.Methods);
        Assert.Empty(fixture.Collected.NativeImports.CallSites.Trampolines);
        Assert.Empty(fixture.Built.NativeImports.CallSites.Trampolines);
        Assert.Empty(fixture.Built.NativeCallbacks.Methods);
        Assert.Equal([fixture.Target.Plan.NativeCallbacks, ImmutableArray.Create(trampoline)], fixture.Appended[1..]);
        Assert.Equal([fixture.Target.Plan.NativeCallbacks, ImmutableArray.Create(trampoline)], fixture.Planned[..2]);
        Assert.Equal(["add", "hidden", "sum"], Assert.IsAssignableFrom<IReadOnlyDictionary<string, int>>(fixture.Planned[2]).Keys);
    }

    [Fact]
    public void TheStackAndTheMemoryAreAsLargeAsTheModuleNeeds()
    {
        var planner = new BarebonesMemoryPlanner(new WasmIndexOperandScanner());
        WasmFunctionDefinition Function(byte[] body) => new("run", WasmFunctionType.Create(CliValueKind.Void), body);

        Assert.Equal(new WasmModuleMemory(1), planner.Plan([Function(KeepsNothing)], BarebonesMemory.StackSize));
        Assert.Equal(new WasmModuleMemory(16, BarebonesMemory.StackSize),
            planner.Plan([Function(KeepsNothing), Function(KeepsAFrame)], BarebonesMemory.StackSize));
        Assert.Equal(new WasmModuleMemory(17), planner.Plan([Function(KeepsNothing)], BarebonesMemory.StackSize + 1));
        Assert.Equal(new WasmModuleMemory(18, BarebonesMemory.StackSize),
            planner.Plan([Function(KeepsAFrame)], BarebonesMemory.StackSize + BarebonesMemory.PageSize + 1));
        Assert.Throws<ArgumentNullException>("functions", () => planner.Plan(null!, 0));
        Assert.Throws<ArgumentNullException>("operands", () => new BarebonesMemoryPlanner(null!));
    }

    [Fact]
    public void TheStartFunctionRunsTheModuleInitializersInOrder()
    {
        var writers = new StaticInitializerRecordingWriters();
        var start = new StartFunctionAppender(writers);
        var functions = new List<WasmFunctionDefinition> { new("run", WasmFunctionType.Create(CliValueKind.Void), KeepsNothing) };
        EntityKey[] initializers = [EmitterTestSupport.Key(0x06000021), EmitterTestSupport.Key(0x06000022), EmitterTestSupport.Key(0x06000023)];
        var guards = new Dictionary<string, StaticInitializerGuard>
        {
            [StaticInitializerGuard.KeyFor(initializers[0])] = new(80, initializers[0], null) { FunctionIndex = OptionalFunctionIndex.At(12) },
            // The second one's values are in the static data.
            [StaticInitializerGuard.KeyFor(initializers[2])] = new(84, initializers[2], null) { FunctionIndex = OptionalFunctionIndex.At(11) },
        };

        Assert.Equal(6, start.Append(functions, importCount: 5, initializers, guards));

        Assert.Equal([12u, 11u], writers.Instructions.ToInstructions()
            .Where(static instruction => instruction.Opcode == WasmOpcodes.Call).Select(static call => call.Operand.UnsignedValue));
        Assert.Equal(WasmFunctionType.Create(CliValueKind.Void), functions[1].Type);
        Assert.Null(start.Append(functions, 5, [], guards));
        Assert.Equal(2, functions.Count);
        Assert.Throws<ArgumentNullException>("writers", () => new StartFunctionAppender(null!));
        Assert.Throws<ArgumentNullException>("functions", () => start.Append(null!, 0, [], guards));
        Assert.Throws<ArgumentNullException>("moduleInitializers", () => start.Append(functions, 0, null!, guards));
        Assert.Throws<ArgumentNullException>("guards", () => start.Append(functions, 0, [], null!));
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("target", () => new Fixture().Emitter.Emit(null!));
        var constructor = Assert.Single(typeof(BarebonesModuleEmitter).GetConstructors());
        var parts = new Fixture().Parts;
        for (var index = 0; index < parts.Length; index++)
        {
            var missing = (object?[])parts.Clone();
            missing[index] = null;
            var failure = Assert.Throws<TargetInvocationException>(() => constructor.Invoke(missing));
            Assert.Equal(constructor.GetParameters()[index].Name, Assert.IsType<ArgumentNullException>(failure.InnerException).ParamName);
        }
    }

    // A method the program names, takes the address of, or both.
    internal static NativeCallbackMethodPlan Callback(string name, bool addressed, bool named = true)
    {
        var program = new FakeProgram();
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = program.GetMethod(EmitterTestSupport.EntryKey) with
        {
            Name = name,
            Signature = signature,
            NativeCallback = new([], named ? name : null, false, false),
        };
        return new(new(definition, CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", name, false), [], signature), null!, name, name, name,
            addressed ? "address_" + name : null, addressed ? new(1) : null);
    }

    private sealed class Fixture
    {
        public Fixture(bool linksLibrary = false)
        {
            var (request, plan) = WasmModulePlanInvariantValidatorTests.CreateNativePlan();
            plan = plan with
            {
                NativeCallbacks = new([Callback("add", true), Callback("sum", false), Callback("hidden", true, named: false)]),
                NativeImports = plan.NativeImports with
                {
                    Methods = [.. plan.NativeImports.Methods.Select(method => method with
                    {
                        Abi = method.Abi with { Import = method.Abi.Import with { HasWasmImportLinkage = !linksLibrary } },
                    })],
                    CallSites = new([new("call_i", WasmFunctionType.Create(CliValueKind.I4, CliValueKind.NativeInt), new(1))],
                        ImmutableDictionary<string, NativeCallSiteLowering>.Empty),
                },
            };
            Target = new(request with { Barebones = true }, plan, ModuleDataPlan.Empty, []);
            var program = new FakeProgram();
            Parts =
            [
                program, program, new RecordingLayoutProvider(),
                Part<IFunctionIndexResolverFactory>(null, _ => Part<IFunctionIndexResolver>(null, null)),
                Part<IModuleImportCollector>("imports", arguments =>
                {
                    Collected = Assert.IsType<ModuleImportCollectionRequest>(arguments[0]);
                    return Imports.ToImmutableArray();
                }),
                Part<INativePointerFunctionAppender>("pointers", arguments =>
                {
                    Appended = arguments;
                    return null;
                }),
                Part<IManagedDefinitionSetAppender>("managed", null),
                Part<IConstructedMethodSetAppender>("constructed", null),
                Part<ISharedVirtualDispatchFunctionAppender>("dispatches", null),
                Part<IStaticInitializerFunctionAppender>("static", null),
                Part<INativeCallbackFunctionAppender>("exported", arguments =>
                {
                    var exports = Assert.IsAssignableFrom<IDictionary<string, int>>(arguments[2]);
                    exports.Add("sum", 8);
                    exports.Add("add", 9);
                    exports.Add("hidden", 10);
                    return null;
                }),
                Part<IFunctionTablePlanner>("table", arguments =>
                {
                    Planned = arguments;
                    return HasTable ? Table : null;
                }),
                Part<IStartFunctionAppender>("start", _ => 42),
                Part<IBarebonesMemoryPlanner>("memory", _ => new WasmModuleMemory(17)),
                Part<IWasmModuleEmissionResultBuilder>("result", arguments =>
                {
                    Built = Assert.IsType<WasmModuleEmissionBuildRequest>(arguments[0]);
                    return Result;
                }),
            ];
            Emitter = (IWasmModuleEmitter)Assert.Single(typeof(BarebonesModuleEmitter).GetConstructors()).Invoke(Parts);
        }

        public object?[] Parts { get; }
        public IWasmModuleEmitter Emitter { get; }
        public WasmModuleTarget Target { get; }
        public List<string> Order { get; } = [];
        public WasmFunctionImport[] Imports { get; } = [new("env", "now", WasmFunctionType.Create(CliValueKind.I4))];
        public bool HasTable { get; init; } = true;
        public WasmModuleTable Table { get; } = new([], [10]);
        public ModuleImportCollectionRequest Collected { get; private set; } = null!;
        public object?[] Appended { get; private set; } = [];
        public object?[] Planned { get; private set; } = [];
        public WasmModuleEmissionResult Result { get; } = new([1], 96);
        public WasmModuleEmissionBuildRequest Built { get; private set; } = null!;

        public WasmModuleEmissionResult Emit(ModuleDataPlan data) => Emitter.Emit(Target with { ModuleData = data });

        private T Part<T>(string? name, Func<object?[], object?>? answer) where T : class
        {
            var part = DispatchProxy.Create<T, RecordingPart>();
            ((RecordingPart)(object)part).Called = arguments =>
            {
                if (name is not null) Order.Add(name);
                return answer?.Invoke(arguments);
            };
            return part;
        }
    }

    public class RecordingPart : DispatchProxy
    {
        public Func<object?[], object?> Called { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Called(args ?? []);
    }
}
