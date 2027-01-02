// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

// The next compile lays out and emits the program as it reads it, so a member the codec forgets gives another module.
public sealed class KeptProgramCodecTests(KeptProgramCodecTests.CompiledProgram compiled) : IClassFixture<KeptProgramCodecTests.CompiledProgram>
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        public interface IShape { int Size(); }
        public sealed class Square(int side) : IShape { public int Size() => side * side; ~Square() => EntryPoint.Total--; }
        public class Line : IShape { public int Size() => 1; public override string ToString() => "line"; }
        public static class EntryPoint
        {
            public static int Total;
            private static readonly int[] Sizes = [1, 2, 3];
            public static int Run(int input)
            {
                List<IShape> shapes = [new Square(2), new Line()];
                Func<IShape, int> size = static shape => shape.Size();
                foreach (var shape in shapes)
                {
                    try { Total += size(shape) + (shape is Square ? 1 : 0) + Sizes[0]; }
                    catch (InvalidOperationException error) when (error.Message == "none") { Total = 0; }
                }
                ReadOnlySpan<int> data = [4, 5, 6, 7];
                return Total + data[Total & 3] + typeof(Line).GetHashCode() + shapes[0].GetType().GetHashCode() + shapes[1].ToString()!.Length;
            }
        }
        """;

    // What the next compile finds itself, or takes from another file.
    private static readonly string[] LeftOut =
    [
        nameof(ReachableProgram.RootMaps), nameof(ReachableProgram.ConstructedRootMaps), nameof(ReachableProgram.ManagedCallSites),
        nameof(ReachableProgram.MethodContributions), nameof(ReachableProgram.Items), nameof(ReachableProgram.Suspensions),
        nameof(ReachableProgram.Numbers), nameof(ReachableProgram.TypeDependencyPaths), nameof(ReachableProgram.ImportDependencyPaths),
        // Reports a compile with diagnostics writes, which is never served.
        nameof(ReachableProgram.ReceiverFlow), nameof(ReachableProgram.ValueSets),
        // Kept beside the program: see WhatTheBodiesNameIsKept.
        nameof(ReachableProgram.KeptIdentities),
        // The facts beside the program say whose units they are.
        nameof(ReachableProgram.KeptUnits),
        // Kept with the interop manifest.
        nameof(ReachableProgram.ModuleImports),
    ];

    private readonly ReachableProgram _program = compiled.Program;

    public static TheoryData<string> Members =>
        [.. Properties().Select(static property => property.Name).Except(LeftOut)];

    [Theory]
    [MemberData(nameof(Members))]
    public void AProgramKeepsEveryMember(string name)
    {
        var member = Properties().Single(property => property.Name == name);
        var program = EveryMemberSet();

        var read = RoundTrip(program);

        var expected = Text(member, program);
        Assert.NotEqual(Text(member, RoundTrip(null)), expected);
        Assert.Equal(expected, Text(member, read));
    }

    [Fact]
    public void WhatIsLeftOutIsAMember() => Assert.Empty(LeftOut.Except(Properties().Select(static property => property.Name)));

    [Fact]
    public void ACompiledProgramReadsAsItWas()
    {
        var read = RoundTrip(_program);

        Assert.True(_program.DispatchCallSites.Count > 0 && _program.TypeTestSites.Count > 0 && _program.DelegateBindings.Length > 0 && _program.Finalizers.Count > 0);
        Assert.All(Properties().Where(static property => !LeftOut.Contains(property.Name)),
            property => Assert.Equal(Text(property, _program), Text(property, read)));
    }

    // Verification compares two programs by what is written of them.
    [Fact]
    public void AReadProgramIsWrittenAsItWas() => Assert.Equal(Written(_program), Written(RoundTrip(_program)));

    // The units' recorded questions name what the bodies do, which the next compile does not read.
    [Fact]
    public void WhatTheBodiesNameIsKept()
    {
        var identities = UnitQueryIdentities.Of(_program.Methods.Values.Concat(_program.ConstructedMethods.Values));
        var writer = new UnitModelWriter();
        new KeptIdentityWriter().Write(identities, new(writer, KeptModelComparers.ByReference));

        var read = new KeptIdentityReader().Read(Reader(writer));

        Assert.NotEmpty(identities.Fields);
        Assert.Equal(identities.Types, read.Types);
        Assert.Equal(identities.Fields.Keys, read.Fields.Keys);
        Assert.Equal(identities.Fields.Values.Select(ModelText.Of), read.Fields.Values.Select(ModelText.Of));
        Assert.Equal(identities.Methods.Keys, read.Methods.Keys);
        Assert.Equal(identities.Methods.Values.Select(ModelText.Of), read.Methods.Values.Select(ModelText.Of));
    }

    // The body of a kept method is read by whoever needs it, once.
    [Fact]
    public void AKeptMethodIsAnalyzedWhenItsBodyIsAskedFor()
    {
        var bodies = new Bodies(_program);
        var read = RoundTrip(_program, bodies);
        var (key, body) = read.Methods.First();

        Assert.False(body.WasRead);
        Assert.Equal(0, bodies.Asked);
        Assert.Same(_program.Methods[key].Body, body.Body);
        Assert.Same(body.ControlFlow, body.ControlFlow);
        Assert.Equal(1, bodies.Asked);
    }

    [Fact]
    public void AnotherVersionsProgramIsNotRead()
    {
        var writer = new UnitModelWriter();
        writer.Int(0);

        Assert.Throws<InvalidDataException>(() => Deserializer(new Bodies(_program)).Deserialize(Reader(writer)));
    }

    // A value more in what a part writes shifts all that follows, so the number is what tells the two apart.
    [Fact]
    public void TheVersionBeforeIsNotReadThoughItsPartsCouldBe()
    {
        var (before, now) = (new UnitModelWriter(), new UnitModelWriter());
        before.Int(KeptProgramSerializer.Version - 1);
        now.Int(KeptProgramSerializer.Version);
        var written = Written(_program);
        byte[] parts = written[now.ToArray().Length..];

        Assert.NotNull(Read([.. now.ToArray(), .. parts]));
        Assert.Throws<InvalidDataException>(() => Read([.. before.ToArray(), .. parts]));

        ReachableProgram Read(byte[] bytes) =>
            Deserializer(new Bodies(_program)).Deserialize(new(new UnitModelReader(bytes, compiled.Methods, compiled.Fields)));
    }

    // The compile then analyzes the program anew; a name, type, member or count made up for it would give a wrong module.
    [Fact]
    public void ADamagedProgramIsRefused()
    {
        Refused(static writer => writer.String(null), static reader => reader.String());
        Refused(static writer => writer.Type(null), static reader => reader.Type());
        Refused(static writer => writer.Int(-1), static reader => reader.Many(reader.Int));
        Refused(static writer => writer.Int(0), static reader => reader.Method());

        void Refused<T>(Action<UnitModelWriter> write, Func<KeptProgramReader, T> read)
        {
            var writer = new UnitModelWriter();
            write(writer);
            var reader = Reader(writer);
            Assert.Throws<InvalidDataException>(() => { read(reader); });
        }
    }

    private static IEnumerable<PropertyInfo> Properties() =>
        typeof(ReachableProgram).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(static property => property.Name != "EqualityContract");

    // A method without its body is what it kept of it.
    private static string Text(PropertyInfo member, ReachableProgram program) => member.GetValue(program) switch
    {
        IEnumerable<KeyValuePair<EntityKey, ManagedMethodBody>> bodies => ModelText.Of(bodies.Select(static pair => (pair.Key, Facts(pair.Value))).ToImmutableArray()),
        IEnumerable<KeyValuePair<string, ManagedMethodBody>> bodies => ModelText.Of(bodies.Select(static pair => (pair.Key, Facts(pair.Value))).ToImmutableArray()),
        var value => ModelText.Of(value),
    };

    private static string Facts(ManagedMethodBody body) => ModelText.Of((body.Method.CanonicalName, body.Facts.LocalTypes, body.Facts.ExceptionRegions,
        body.Facts.StaticTypeObjects.Select(Stated).ToImmutableArray(), body.Facts.ConstantData.Select(Stated).ToImmutableArray(), body.Facts.ReadsObjectType,
        body.Facts.CreatesBoundedArray, body.Facts.HasFilter, (body.Facts.MissingMember, body.Facts.GenericRecursion, body.Facts.UndefinedAccessor, body.Facts.AskedAttributes, body.Facts.AskedMembers),
        body.Facts.Instructions.Select(static instruction => (instruction.Operand as CilOperand.UserString)?.Value).OfType<string>().ToImmutableArray()));

    private static (int, int, CilOperation, CilOperand) Stated(CilInstruction instruction) =>
        (instruction.Offset, instruction.NextOffset, instruction.Operation, instruction.Operand);

    private ReachableProgram RoundTrip(ReachableProgram? program, IKeptMethodAnalyzer? bodies = null)
    {
        var writer = new UnitModelWriter();
        Serializer.Serialize(program ?? new ReachableProgram(null, ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(),
            ProgramCollections.EmptySet<EntityKey>(), ProgramCollections.EmptySet<EntityKey>(), [], [], [], [], [], [], []), NoRuntimeIntrinsics.Instance, new(writer, KeptModelComparers.ByReference));
        return Deserializer(bodies ?? new Bodies(_program)).Deserialize(Reader(writer));
    }

    private static byte[] Written(ReachableProgram program)
    {
        var writer = new UnitModelWriter();
        Serializer.Serialize(program, NoRuntimeIntrinsics.Instance, new(writer, KeptModelComparers.ByReference));
        return writer.ToArray();
    }

    private KeptProgramReader Reader(UnitModelWriter writer) => new(new UnitModelReader(writer.ToArray(), compiled.Methods, compiled.Fields));

    private static KeptProgramSerializer Serializer { get; } = new(new KeptProgramPartWriterFactory());

    private IKeptProgramDeserializer Deserializer(IKeptMethodAnalyzer bodies) => new KeptProgramDeserializerFactory().Create(bodies, compiled.Methods);

    // The compiled program with something in each member it leaves empty.
    private ReachableProgram EveryMemberSet()
    {
        var method = _program.MethodInstances.Values.First();
        var key = method.Definition.Key;
        var field = _program.ConstructedFields.Values.First();
        var type = method.DeclaringType;
        const string text = "text";
        var property = new PropertyInstanceModel(new(key, key, "Count", type, [type], key, null), type, type, [type], method, null);
        return _program with
        {
            Barebones = true,
            BarebonesExceptions = true,
            ConstructedMethods = ProgramCollections.Adopt(new Dictionary<string, ManagedMethodBody>(StringComparer.Ordinal) { [method.CanonicalName] = Warned(method) }),
            UnplannedAttributeQueries = [new("M", 1, "asks", "unknown", "throws", "name it")],
            Exports = [new("run", key)],
            ModuleInitializers = [key],
            StaticInitializers = [key],
            ConstructedStaticInitializers = [text],
            PreinitializedTypes = ImmutableDictionary<EntityKey, PreinitializedType>.Empty.Add(key, new(key, [new(field.Definition.Key, type, new(CliValueKind.F8, 3, 0.5, text))])),
            RemovedObjectTypes = [type],
            RuntimeTypeDefinitions = [key],
            UninitializedObjectTypes = [type],
            EnumMetadataRequirements = [new(null, EnumMetadataPayload.Names), new(key, EnumMetadataPayload.Values)],
            StructMarshallingTypes = [type],
            StructMarshallingFieldNames = true,
            StructMarshallingConstructors = ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty.Add(type, method),
            SharedArrays = new([type], method),
            ArrayStoreTests = [new(type, [type])],
            RequiresTypeFacts = true,
            RequiresGenericArguments = true,
            RequiresDeclaringTypes = true,
            RequiresGenericDefinitions = true,
            RequiresAssemblies = true,
            RequiresElementTypes = true,
            RequiresNullableUnderlyingTypes = true,
            RequiresTypeAttributes = true,
            RequiresInterfaces = true,
            RequiresManifestResources = true,
            RequiresAssemblyNames = true,
            RequiresAssemblyEnumeration = true,
            NamedMemberDescriptors = [text],
            MethodDescriptors = Named(method),
            FieldDescriptors = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field),
            PropertyDescriptors = ImmutableDictionary<string, PropertyInstanceModel>.Empty.Add(property.CanonicalName, property),
            ObjectArrayDelegateAdapters = ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan>.Empty
                .Add("bound", new(method, type, method, method, true)).Add("unbound", new(method, type, null, method, false)),
            MemberExecution = new(
                ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty.Add("called", new(_program.MethodInstances.Values.Last(), method, true, [new(type, method)])),
                ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field), method)
            {
                MethodInvokers = [key],
                DelegateInvocation = new(Named(method), [key], method, method, method, method),
            },
            DispatchCallSites = ProgramCollections.Adopt(new Dictionary<string, DispatchCallSiteModel>(_program.DispatchCallSites, StringComparer.Ordinal)
            {
                ["Caller@00000001"] = new("Caller", 1, method, [new(type, method)]) { AuditedReceivers = [type], AuditMessage = text, AuditFailure = method, OpenReceivers = true },
            }),
            GeneratedCallees = [text],
            SharedObjectDispatch = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("shared", method),
            ManagedByRefEffects = new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty.Add(text, new([0], [1], [2])))
            {
                Callees = ImmutableDictionary<string, ImmutableArray<string>>.Empty.Add(text, [text]),
            },
            AllocatingMethods = [key],
            ConstructedAllocatingMethods = [text],
            ReturnsAfterCollectingMethods = [key],
            ConstructedReturnsAfterCollectingMethods = [text],
            ImplicitExceptions = [ManagedExceptionKind.Overflow],
            ReducedMethods = [text],
            EvaluatedMethods = [key],
            FieldWrites = new([key], new([key], [key], [text])),
            JSImportMethods = [method.Definition],
            WitImportMethods = [method.Definition],
            NativeCallbacks = Named(method),
            HostCallbacks = [new(key, 1, method)],
            JavaScriptAsyncBindings = ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty.Add(key,
                new(key, new(JavaScriptAsyncReturnKind.Task, type), type, method, method, method)
                {
                    ValueTaskTaskField = field,
                    ValueTaskAsTask = method,
                    StatusField = field,
                    ResultField = field,
                    GetVoidResult = method,
                    NotifyCompletion = method,
                    CommandEntry = new(method, method, method),
                }),
            JavaScriptConversions = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("ToDate", method),
            ProducesJavaScriptErrors = true,
        };
    }

    // A body the compiler warns of.
    private ManagedMethodBody Warned(MethodInstanceModel method) => ManagedMethodBody.From(method, new KeptMethodBodySource(method, new([], [], [])
    {
        MissingMember = new(MissingMemberKind.Type, "Gone", "M", 1, "message") { Assembly = "Other" },
        GenericRecursion = new("M", "message"),
        UndefinedAccessor = new("M", "reason"),
        AskedAttributes = [method.DeclaringType],
        AskedMembers = [new(MemberLookupKind.Field, "Old"), new(MemberLookupKind.Property, null)],
    }, null, new Bodies(_program)));

    private static ImmutableDictionary<string, MethodInstanceModel> Named(MethodInstanceModel method) =>
        ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(method.CanonicalName, method);

    private sealed class Bodies(ReachableProgram program) : IKeptMethodAnalyzer
    {
        public int Asked { get; private set; }

        public ValidatedControlFlowGraph Analyze(MethodInstanceModel method, CilMethodBody? rewritten)
        {
            Asked++;
            return program.Methods.Values.Concat(program.ConstructedMethods.Values).First(body => body.Method.CanonicalName == method.CanonicalName).ControlFlow;
        }
    }

    // One compile for all the tests, which only read it.
    public sealed class CompiledProgram : IDisposable
    {
        private readonly TestAssets _assets = TestAssets.Create();
        private readonly ServiceProvider _services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        private readonly IMetadataCompilationLease _lease;

        public CompiledProgram()
        {
            var options = new CompilerOptions(_assets.CompileOptimizedSource("KeptProgram", Source), [_assets.CoreLib], "EntryPoint", "Run", [],
                Optimization: FinalWasmOptimization.O0);
            Program = NetWasmCompiler.Compile(_services, options).Program;
            _lease = _services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
            Methods = _services.GetRequiredService<IMethodRepositoryFactory>().Create(_lease.Snapshot);
            Fields = _services.GetRequiredService<IFieldRepositoryFactory>().Create(_lease.Snapshot);
        }

        public ReachableProgram Program { get; }

        public IMethodRepository Methods { get; }

        public IFieldRepository Fields { get; }

        public void Dispose()
        {
            _lease.Dispose();
            _services.Dispose();
            _assets.Dispose();
        }
    }
}
