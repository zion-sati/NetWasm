// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DynamicCasts;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// An edited method is analyzed alone, and takes the steps of a full compile that change its body: a build after an edit equals a
// clean one.
public sealed class EditedProgramStepTests
{
    // Every step a full compile takes at this level, each reached by Everything or Validated, and where an edited method has it.
    private static readonly Dictionary<string, string> Taken = new(StringComparer.Ordinal)
    {
        [nameof(RuntimeTypeAttributeQueryReducer)] = Compared,
        [nameof(RuntimeTypeMethodLookupReducer)] = Compared,
        [nameof(VirtualDirectCallProgramReducer)] = Compared,
        [nameof(DynamicInterfaceCastableProgramReducer)] = Compared,
        [nameof(UnmatchedTypeTestProgramReducer)] = Compared,
        [nameof(SoleAllocatedTypeProgramReducer)] = Compared,
        [nameof(UnimplementedVirtualCallProgramReducer)] = nameof(EditedFlowCallPairer),
        [nameof(UnwrittenStaticFieldProgramReducer)] = "FoldedReadObstacleFinder",
        [nameof(UnwrittenInstanceFieldProgramReducer)] = "FoldedReadObstacleFinder",
        // Every method that asks loses its question in a full compile, so one that has it adds what the program did not have.
        [nameof(MonitorOwnershipFactProgramReducer)] = Question,
        [nameof(ContextChangeFactProgramReducer)] = Unasked,
        [nameof(StructChangeFactProgramReducer)] = Question,
        [nameof(ValidatedPropertyTableReducer)] = Question,
    };

    private const string Unasked = "only the lowering of the optimizing levels asks";
    private const string Compared = nameof(EveryMethodAloneIsAsInItsProgram);
    private const string Question = "the contribution names the question";

    private const string Shapes = """
        using System;
        using System.Reflection;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        [AttributeUsage(AttributeTargets.Class)]
        public sealed class MarkAttribute : Attribute;

        [Mark]
        public class Many { public int First; public static int Count(int value) => value + 1; }
        public sealed class More : Many;
        public class Sole;
        public sealed class Absent;

        public interface IGreeter { int Greet(int value); }

        [DynamicInterfaceCastableImplementation]
        public interface IGreeterImplementation : IGreeter { int IGreeter.Greet(int value) => value + 3; }

        public sealed class Proxy : IDynamicInterfaceCastable
        {
            public bool IsInterfaceImplemented(RuntimeTypeHandle interfaceType, bool throwIfNotImplemented) => true;
            public RuntimeTypeHandle GetInterfaceImplementation(RuntimeTypeHandle interfaceType) => typeof(IGreeterImplementation).TypeHandle;
        }

        public static class EntryPoint
        {
            private static readonly object[] s_items = [PROXY, new Many(), new More(), new Sole()];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Same<T>(T value) => value;

            private static int Edited(object[] items, object item, Many many, Sole sole)
            {
                EDITED
            }

            public static int Run(int input) => Edited(s_items, s_items[input & 3], (Many)s_items[1], (Sole)s_items[3]);
        }
        """;

    // What the method adds to the program is the same before and after; each compile's bytes are a clean build's.
    [Theory]
    [InlineData("new Proxy()", "ref var slot = ref items[1]; return slot is null ? 1 : 2;",
        "ref var slot = ref items[1]; items[1] = item; return slot is null ? 1 : 2;")]
    [InlineData("new object()", "return (Absent)Same<object>(null) is null && (Absent)Same<object>(null) is null ? 1 : 2;",
        "return (Absent)Same<object>(null) is null && Same<object>(null) as Absent is null ? 1 : 2;")]
    [InlineData("new object()", "return many.GetType() == Same(many.GetType()) ? 1 : 2;",
        "return sole.GetType() == Same(many.GetType()) ? 1 : 2;")]
    public void AnEditedMethodTakesTheStepsOfAFullCompile(string first, string before, string after)
    {
        using var assets = TestAssets.Create();
        var source = Shapes.Replace("PROXY", first, StringComparison.Ordinal);

        var report = Compiled(assets, [source.Replace("EDITED", before, StringComparison.Ordinal), source.Replace("EDITED", after, StringComparison.Ordinal)]);

        Assert.Contains("early cutoff: ", report, StringComparison.Ordinal);
    }

    // Whether a constructor's object is young when it starts, and which of its stores a collector with generations is told of,
    // depends on everything that calls the constructor.
    [Fact]
    public void AnEditedConstructorOfACollectorWithGenerationsIsAFullCompiles()
    {
        using var assets = TestAssets.Create();

        var report = Compiled(assets, [Held("value", "Held(input)"), Held("value + 1", "Held(input)")], options => options with { Collector = RuntimeCollector.NetWasmGen });

        Assert.True(report.Contains(OnlyAFullCompile, StringComparison.Ordinal), report);
    }

    // The object may be old when a constructor an edit adds calls the one of its base class, and none of a hot-reload build relies
    // on a new one.
    [Theory]
    [InlineData("value")]
    [InlineData("value == 0 ? 1 : value")]
    public void AnAddedConstructorThatPassesOnAnOldObjectIsServed(string passed)
    {
        using var assets = TestAssets.Create();
        var added = Held("value", "Holder(input, 1)").Replace("base(value) { }", $"base(value) {{ }} public Holder(int value, int other) : base({passed}) {{ }}", StringComparison.Ordinal);

        var report = Compiled(assets, [Held("value", "Holder(input)"), added],
            options => options with { Collector = RuntimeCollector.NetWasmGen, HotReloadAssemblies = ["EditedSteps"] }, isClean: false);

        Assert.False(report.Contains(OnlyAFullCompile, StringComparison.Ordinal), report);
    }

    // Whether a type has a method of a name is part of the program that asks: it finds a method an edit adds, and only that one.
    [Theory]
    [InlineData("Added", true)]
    [InlineData("Missing", false)]
    public void AnAddedMethodIsOnlyAFullCompilesWhereItsNameIsLookedUp(string name, bool full)
    {
        using var assets = TestAssets.Create();

        var report = Compiled(assets, [Asks(""), Asks("public static int Added(int value) => value;")],
            options => options with { HotReloadAssemblies = ["EditedSteps"] }, isClean: false);

        Assert.True(full == report.Contains("EntryPoint.Added is new, and the app looks for a member by that name", StringComparison.Ordinal), report);
        Assert.True(full != report.Contains("early cutoff: nothing changed", StringComparison.Ordinal), report);

        string Asks(string added) => $$"""
            using System.Reflection;
            public static class EntryPoint
            {
                {{added}}
                public static int Run(int input) => typeof(EntryPoint).GetMethod("{{name}}",
                    BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(int) }, null) is null ? input : -input;
            }
            """;
    }

    private const string OnlyAFullCompile = "has code only a full compile decides";

    private static string Held(string count, string made) => $$"""
        public class Held
        {
            private static readonly object s_item = new();
            private readonly object _item;
            private readonly int _count;
            public Held(int value) { _item = s_item; _count = {{count}}; }
            public int Read() => _item is null ? 0 : _count;
        }
        public sealed class Holder : Held { public Holder(int value) : base(value) { } }
        public static class EntryPoint
        {
            private static Held Make(int input) => new {{made}};
            public static int Run(int input) => Make(input).Read() + new Holder(input).Read();
        }
        """;

    // An edit elsewhere in a method that names its value's type is served.
    [Fact]
    public void AStepThatChangesTheMethodAsBeforeLeavesTheEditServed()
    {
        using var assets = TestAssets.Create();
        var source = Shapes.Replace("PROXY", "new object()", StringComparison.Ordinal);

        string Edited(int value) => source.Replace("EDITED", $"return sole.GetType() == Same(many.GetType()) ? 1 : {value};", StringComparison.Ordinal);

        var report = Compiled(assets, [Edited(3), Edited(4)]);

        Assert.Contains("early cutoff: patched 1 of", report, StringComparison.Ordinal);
    }

    // A step someone adds for this level fails here until it has its row and a program reaches it.
    [Fact]
    public void EveryStepOfAFullCompileIsReached()
    {
        using var assets = TestAssets.Create();
        var steps = new RecordedSteps();
        using var services = new ServiceCollection().AddNetWasmCompiler().AddSingleton<IAnalysisStepRecorder>(steps).BuildServiceProvider();
        foreach (var source in (string[])[Everything, Validated])
            services.GetRequiredService<INetWasmModuleCompiler>().Compile(Options(assets, assets.CompileOptimizedSource("EditedSteps", source)));

        Assert.Equal(Taken.Keys.Order(StringComparer.Ordinal), steps.Reductions.Order(StringComparer.Ordinal));
        Assert.Equal(Taken.Where(static step => step.Value != Unasked).Select(static step => step.Key).Order(StringComparer.Ordinal),
            steps.Changing.Order(StringComparer.Ordinal));
    }

    // The steps of a build that takes edits, each with what sees that an edit adds a type the step would have counted.
    private static readonly Dictionary<string, string> TakenByOpenPrograms = new(StringComparer.Ordinal)
    {
        [nameof(RuntimeTypeAttributeQueryReducer)] = nameof(AskedAttributeObstacleFinder),
        [nameof(ValidatedPropertyTableReducer)] = nameof(AskedAttributeObstacleFinder),
        [nameof(DynamicInterfaceCastableProgramReducer)] = nameof(SelfAnsweringTypeObstacleFinder),
        [nameof(VirtualDirectCallProgramReducer)] = nameof(UndecidedOverrideDetector),
        [nameof(RuntimeTypeMethodLookupReducer)] = "it answers for a type that the asking method names, and for no other",
    };

    // A step someone adds for such a build fails here until it is known what it does with a type that an edit adds.
    [Fact]
    public void EveryStepOfABuildThatTakesEditsKnowsAddedTypes()
    {
        using var assets = TestAssets.Create();
        var steps = new RecordedSteps();
        using var services = new ServiceCollection().AddNetWasmCompiler().AddSingleton<IAnalysisStepRecorder>(steps).BuildServiceProvider();
        // Without the closed world an expression tree needs the imports of a host, which this program does not declare.
        var validated = Validated.Replace("System.Linq.Expressions.Expression<Func<Order, string>> name", "Func<Order, string> name", StringComparison.Ordinal)
            .Replace("name.Compile()(order)", "name(order)", StringComparison.Ordinal);
        foreach (var source in (string[])[Everything, validated])
            services.GetRequiredService<INetWasmModuleCompiler>().Compile(Options(assets, assets.CompileOptimizedSource("EditedSteps", source)) with { HotReloadAssemblies = ["EditedSteps"] });

        Assert.Equal(TakenByOpenPrograms.Keys.Order(StringComparer.Ordinal), steps.Reductions.Order(StringComparer.Ordinal));
    }

    // Whatever the step: a method analyzed alone has the body the whole program gives it, or its edits compile in full.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public void EveryMethodAloneIsAsInItsProgram(bool hotReload, bool asks, bool generations)
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, assets.CompileOptimizedSource("EditedSteps", asks ? Validated : Everything)) with
        {
            HotReloadAssemblies = hotReload ? ["EditedSteps"] : [],
            Collector = generations ? RuntimeCollector.NetWasmGen : null,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var program = NetWasmCompiler.Compile(services, options).Program;
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var preparation = services.GetRequiredService<ICompilationPreparationBuilder>().Prepare(lease.Snapshot, options);
        var analyzer = services.GetRequiredService<IEditedMethodAnalyzerFactory>().Create(lease.Snapshot, preparation, CompilationInputs.Empty).Methods;
        var kept = new EditedProgram(program.AllocatedTypes, program.Methods.Keys.ToDictionary(static key => key, static key => key.ToString()));
        var fields = services.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot);
        var foldedReads = new FoldedFieldReadFinderFactory().Create(fields, services.GetRequiredService<ITypeRepositoryFactory>().Create(lease.Snapshot),
            services.GetRequiredService<ITypeDefinitionResolverFactory>().Create(lease.Snapshot));
        var needless = new List<string>();
        var missed = new List<string>();
        foreach (var body in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            var name = body.Method.CanonicalName;
            var alone = analyzer.Analyze([new(body.Method.Definition.Key, body.Method)], kept);
            var method = Assert.Single(alone.Methods);
            // The other checks of an edited method: the calls the last compile dispatched, the fields nothing writes and the
            // comparisons with typeof.
            if (!method.TypeSwitchGroups.IsEmpty ||
                !hotReload && alone.Sites.DispatchCallSites.Count != program.MethodContributions[name].FlowSites.Length ||
                program.FieldWrites is { } writes && foldedReads.Find(Assert.Single(alone.Written).Body.Instructions, writes.Written, writes.Instances) is not null)
                continue;
            // An edit may be the first to call a constructor with an older object, so none may rely on a new one.
            Assert.False(hotReload && body.Body.YoungThisAtEntry);
            var differs = Fingerprint(method.Body) != Fingerprint(body);

            Assert.False(Calls(body, IsQuestion) && !hotReload, $"{name} still asks");
            if (!alone.Undecided.IsEmpty)
            {
                // Few constructors change, but only the whole program tells which.
                if (!differs && !(generations && body.Method.Definition.Name == ".ctor")) needless.Add(name);
            }
            // What a method adds to the program tells one that asks about the whole of it, as no method of the program does, and in
            // a plain build an override that declines a direct call.
            else if (differs && !(Calls(method.Body, IsQuestion) || !hotReload && Calls(body, static called => called.Definition.Name == "DeclineDirect") &&
                alone.Contributions[name] != program.MethodContributions[name].Fingerprint)) missed.Add(name);
        }

        Assert.True(missed.Count == 0, $"{missed.Count} missed: {string.Join(", ", missed.Take(8))}");
        // Most of them cast to an interface, which hands the receiver flow other objects once an object is asked for its interfaces.
        Assert.True(needless.Count * 10 <= program.Methods.Count, $"{needless.Count} of {program.Methods.Count} needlessly: {string.Join(", ", needless.Take(8))}");
    }

    // Whatever the step: a compile that starts from the kept program has the body the whole program gave each method.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryKeptMethodIsAsInItsProgram(bool asks)
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, assets.CompileOptimizedSource("EditedSteps", asks ? Validated : Everything));
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var program = NetWasmCompiler.Compile(services, options).Program;
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var preparation = services.GetRequiredService<ICompilationPreparationBuilder>().Prepare(lease.Snapshot, options);
        var methods = services.GetRequiredService<IMethodRepositoryFactory>().Create(lease.Snapshot);
        var callSites = new ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite>();
        var analyzer = new KeptMethodAnalyzer(new(() => services.GetRequiredService<IStandaloneMethodAnalysisFactory>().Create(lease.Snapshot, preparation).Methods), callSites);
        var writer = new UnitModelWriter();
        services.GetRequiredService<IKeptProgramSerializer>().Serialize(program, NoRuntimeIntrinsics.Instance, new(writer, KeptModelComparers.ByReference));
        var kept = services.GetRequiredService<IKeptProgramDeserializerFactory>().Create(analyzer, methods).Deserialize(
            new(new UnitModelReader(writer.ToArray(), methods, services.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot))));

        var differ = program.Methods.Values.Concat(program.ConstructedMethods.Values).Zip(kept.Methods.Values.Concat(kept.ConstructedMethods.Values))
            .Where(static pair => Fingerprint(pair.First) != Fingerprint(pair.Second)).Select(static pair => pair.First.Method.CanonicalName).ToArray();

        Assert.True(differ.Length == 0, $"{differ.Length} differ: {string.Join(", ", differ.Take(8))}");
        Assert.NotEmpty(program.ReducedMethods);
        // The whole program also has the calls of code a comparison with typeof held back, or a reduction took out.
        var code = program.Methods.Values.Concat(program.ConstructedMethods.Values).SelectMany(static body =>
            body.Body.Instructions.Where(static instruction => instruction.Operand is CilOperand.MethodInstance).Select(instruction => new ManagedCallSiteKey(new ManagedMethodIdentity(body.Method.CanonicalName), instruction.Offset))).ToHashSet();
        // The kept one has those of every such comparison, the program's only where it makes the type.
        Assert.Empty(program.ManagedCallSites.Keys.Where(code.Contains).Except(callSites.Keys));
        Assert.All(callSites.Where(site => program.ManagedCallSites.ContainsKey(site.Key)), site => Assert.Equal((site.Value.Operation, site.Value.TargetIdentity),
            (program.ManagedCallSites[site.Key].Operation, program.ManagedCallSites[site.Key].TargetIdentity)));
    }

    private static bool IsQuestion(MethodInstanceModel method) => (method.DeclaringType.FullName, method.Definition.Name) is
        ("System.Threading.Monitor", "OwnershipObserved") or
        ("System.Runtime.CompilerServices.RuntimeMemberExecution", "MembersMayChangeStructs" or "MembersMayChangeNullables") or
        ("System.ComponentModel.DataAnnotations.ValidatedPropertyTable", "Of");

    private static bool Calls(ManagedMethodBody body, Func<MethodInstanceModel, bool> chosen) => body.Body.Instructions.Any(instruction =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var called } } && chosen(called));

    private static UnitFingerprint Fingerprint(ManagedMethodBody body)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(body);
        return builder.Finish();
    }

    // Each step finds something in a method no other step changes.
    internal static readonly string Everything = Shapes.Replace("PROXY", "new Proxy()", StringComparison.Ordinal).Replace("EDITED", """
        // Lowered methods read whether anything changed a context.
        new System.Threading.AsyncLocal<int>().Value = 1;
        Forms.Store(items, item);
        return Forms.Cast(items[0]).Greet(1) + Forms.Bind(Forms.Cast(items[0]))(2) + Forms.Test() + Forms.Name(sole) + Forms.Ask(item) +
            Forms.Look() + (items.Length == 1 ? Forms.Call(null) : 0) + Awaited.Read(new Early()).Result + Awaited.Read(new Late()).Result +
            Awaited.Take(new Given()).Result + Forms.Met((IGreeter)(object)new Proxy(), 4) + Forms.Met<IGreeter>(new Host(), 4) + (new Sent().GetHashCode() == 0 ? Awaited.Send(null).Result : 0);
        """, StringComparison.Ordinal) + """

        public sealed class Host : IGreeter { public int Greet(int value) => value; }

        public static class Forms
        {
            public static void Store(object[] items, object item) => items[1] = item;
            public static IGreeter Cast(object item) => (IGreeter)item;
            public static Func<int, int> Bind(IGreeter greeter) => greeter.Greet;
            public static int Test() => Null() as Absent is null ? 1 : 2;
            public static int Name(Sole sole) => sole.GetType().Name.Length;
            public static int Ask(object item) => Attribute.IsDefined(item.GetType(), typeof(MarkAttribute)) ? 1 : 2;
            public static int Look() => typeof(Many).GetField("First") is null ? 1 : 2;
            public static int Call(Unmade unmade) => unmade.Next(3);

            // An object that is asked for its interfaces reaches the call and has no method for it.
            public static int Met<T>(T greeter, int value) where T : IGreeter => greeter.Greet(value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Null() => null;
        }

        public abstract class Unmade { public abstract int Next(int value); }

        public abstract class Reader { public abstract System.Threading.Tasks.Task<int> Next(int value); }

        public sealed class Early : Reader
        {
            public override System.Threading.Tasks.Task<int> Next(int value) => System.Threading.Tasks.Task.FromResult(value);
        }

        public sealed class Late : Reader
        {
            public override async System.Threading.Tasks.Task<int> Next(int value) { await System.Threading.Tasks.Task.Yield(); return value; }
        }

        public static class Awaited
        {
            public static async System.Threading.Tasks.Task<int> Read(Reader reader) => await reader.Next(2) + 1;
            public static async System.Threading.Tasks.Task<int> Take(Giver giver) => await giver.Next(2) + 1;
            public static async System.Threading.Tasks.Task<int> Send(Sender sender) => await sender.Next(2) + 1;
        }

        // No override is lowered.
        public abstract class Giver { public abstract System.Threading.Tasks.Task<int> Next(int value); }

        public sealed class Given : Giver
        {
            public override System.Threading.Tasks.Task<int> Next(int value) => System.Threading.Tasks.Task.FromResult(value);
        }

        // Every override is, and none reaches the call.
        public abstract class Sender { public abstract System.Threading.Tasks.Task<int> Next(int value); }

        public sealed class Sent : Sender
        {
            public override async System.Threading.Tasks.Task<int> Next(int value) { await System.Threading.Tasks.Task.Yield(); return value; }
        }
        """;

    // Asks the questions: the validation table, whose markers the compiler finds by name, a monitor and an expression tree.
    private const string Validated = """
        using System;
        using System.Runtime.CompilerServices;

        namespace System.ComponentModel.DataAnnotations
        {
            public abstract class ValidationAttribute : Attribute;

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class RequiredAttribute : ValidationAttribute;

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class DisplayAttribute : Attribute;

            internal static class ValidatedPropertyTable
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static ValidatedType Of(Type type) => type is null ? null : throw new PlatformNotSupportedException("table");

                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static object GetValue(Type type, object instance, int index) =>
                    type is null ? null : throw new PlatformNotSupportedException("value");

                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static ValidatedProperty[] UnattributedOf(Type type) =>
                    type is null ? null : throw new PlatformNotSupportedException("unattributed");
            }

            internal sealed class ValidatedType(Attribute[] attributes, ValidatedProperty[] properties)
            {
                public Attribute[] Attributes => attributes;
                public ValidatedProperty[] Properties => properties;
            }

            internal sealed class ValidatedProperty(string name, Type propertyType, Attribute[] attributes)
            {
                public string Name => name;
                public Type PropertyType => propertyType;
                public Attribute[] Attributes => attributes;
            }
        }

        public sealed class Order { [System.ComponentModel.DataAnnotations.Required] public string Name { get; set; } }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var order = new Order { Name = "one" };
                System.Linq.Expressions.Expression<Func<Order, string>> name = value => value.Name;
                lock (order) input += name.Compile()(order).Length;
                return System.ComponentModel.DataAnnotations.ValidatedPropertyTable.Of(order.GetType()).Properties.Length + input;
            }
        }
        """;

    internal static CompilerOptions Options(TestAssets assets, string assembly) =>
        new(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0);

    private static string Compiled(TestAssets assets, string[] sources, Func<CompilerOptions, CompilerOptions>? change = null,
        bool isClean = true)
    {
        var obj = Path.Combine(assets.Directory, "obj");
        foreach (var source in sources)
        {
            var options = Options(assets, assets.CompileOptimizedSource("EditedSteps", source));
            if (change is not null) options = change(options);
            using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
            var module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with { IntermediateOutputPath = obj, CompiledUnits = true });
            // An edited program that runs keeps its numbers, so its module is not a clean build's.
            if (isClean) Assert.True(NetWasmCompiler.Compile(options).ApplicationModule.AsSpan().SequenceEqual(module.ApplicationModule), "the module differs from a clean build's");
        }
        return File.ReadAllText(Path.Combine(obj, "netwasm-units", "last-inputs.txt"));
    }

    private sealed class RecordedSteps : IAnalysisStepRecorder
    {
        private const string Reduction = "reduction ";

        // Some steps run beside each other.
        private readonly ConcurrentDictionary<string, bool> _reductions = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, bool> _changing = new(StringComparer.Ordinal);

        // By the name of the reducer's type; the rounds are numbered, and a reducer that runs others records each of those too.
        public IEnumerable<string> Reductions => Named(_reductions.Keys);

        public IEnumerable<string> Changing => Named(_changing.Keys);

        private static IEnumerable<string> Named(IEnumerable<string> steps) => steps.Where(static name => !char.IsAsciiDigit(name[0]) && name is not
            (nameof(ReceiverFlowRestartingReducer) or nameof(SharedRoundProgramReducer) or nameof(EmptyProgramReducer)));

        public T Record<T>(string step, Func<T> run)
        {
            var result = run();
            if (step.StartsWith(Reduction, StringComparison.Ordinal))
            {
                _reductions.TryAdd(step[Reduction.Length..], true);
                if (result is ImmutableDictionary<string, CilMethodBody> { IsEmpty: false }) _changing.TryAdd(step[Reduction.Length..], true);
            }
            return result;
        }
    }
}
