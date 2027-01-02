// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// A compile's whole-program plans: its instruction target and runtime object layout, and
/// the program facts an edited method's own facts are derived from.
/// </summary>
internal sealed record UnitPlans(InstructionModuleTarget Target, IRuntimeObjectLayout RuntimeObjects, UnitProgramFacts Program)
{
    // The stack-trace numbering the compile used, when it wrote stack traces.
    public UnitStackTraces? StackTraces { get; init; }

    public UnitKeptLayouts Layouts { get; init; } = UnitKeptLayouts.None;

    // The numbers a hot-reload build's program knows its parts by; none in another build's.
    public ProgramNumbers Numbers { get; init; } = ProgramNumbers.None;

    // The methods and fields that reading them asked the metadata for: with one of them gone they are of another program.
    public IReadOnlySet<EntityKey> NamedDefinitions { get; init; } = FrozenSet<EntityKey>.Empty;
}

/// <summary>
/// A compile's stack-trace numbering, for a later compile to renumber against its sources:
/// each shown method's id, each shown constructed method's definition, and the fingerprint
/// of the symbol table (<see cref="StackTraceSymbolTable.Fingerprint"/>).
/// </summary>
internal sealed record UnitStackTraces(
    IReadOnlyDictionary<EntityKey, int> DirectMethodIds,
    IReadOnlyDictionary<string, int> ConstructedMethodIds,
    IReadOnlyDictionary<string, EntityKey> ConstructedDefinitions,
    UnitFingerprint Table);

/// <summary>
/// What a compile's whole-program analysis found that a method analyzed alone needs: the
/// allocated types its dispatch and type tests resolve against, every method's identity,
/// and the by-ref effects of methods that have any, with the methods each by-ref analysis
/// read effects from; and, where the unwritten-field folds ran, the fields reachable code writes
/// and the instance fields' writes by instantiation, outside which a method analyzed alone would
/// read a field a full compile folds.
/// </summary>
internal sealed record UnitProgramFacts(
    ImmutableArray<CliTypeIdentity> AllocatedTypes,
    IReadOnlyDictionary<EntityKey, string> DirectMethods,
    IReadOnlySet<string> ConstructedMethods,
    IReadOnlyDictionary<string, ManagedByRefMethodEffects> ByRefEffects,
    IReadOnlyDictionary<string, ImmutableArray<string>> ByRefCallees,
    UnitFieldWrites? FieldWrites = null)
{
    // The instantiations of the methods an edit of a running program may change; none in a build that takes no edits.
    public ImmutableArray<UnitMethodInstance> PatchableInstances { get; init; } = [];

    // The types a program that takes edits may make Type objects of; none in another build.
    public ImmutableArray<CliTypeIdentity> RuntimeTypes { get; init; } = [];

    // The methods the delegates of a program that takes edits may call; none in another build.
    public ImmutableArray<UnitMethodInstance> CallableMethods { get; init; } = [];

    // The methods an added type may change, since their code has cases for types; none in a build that takes no edits.
    public ImmutableArray<UnitTypeCases> TypeCases { get; init; } = [];

    // The instantiations of interfaces with variance that a program that takes edits has registered, by name;
    // none in another build. Their numbers are with those of the other types.
    public ImmutableArray<CliTypeIdentity> VariantInterfaces { get; init; } = [];

    // The attribute types a program that takes edits asks for of types known only as it runs, by name; none in another
    // build. Its code has a case for each of its types that carry one.
    public ImmutableArray<CliTypeIdentity> AskedAttributes { get; init; } = [];

    // The members a program that takes edits looks up by name and whose answers its code has, by kind and name; none in another build.
    public ImmutableArray<AskedMember> AskedMembers { get; init; } = [];

    // The types edits have added since; none in the plans of a compile, which are kept as they were.
    public ImmutableHashSet<CliTypeIdentity> AppendedTypes { get; init; } = [];

    // The definitions of those of which the program had no type at all, whose fields are new to it too.
    public ImmutableHashSet<EntityKey> AppendedDefinitions { get; init; } = [];

    // What of those types belongs in the lists that code of the program has.
    public UnitAddedLists AddedLists { get; init; } = UnitAddedLists.None;

    // Whether the method has a function: the instance, or without one the definition itself.
    public bool Has(EntityKey definition, MethodInstanceModel? constructed) => constructed is null
        ? DirectMethods.ContainsKey(definition)
        : ConstructedMethods.Contains(constructed.CanonicalName);

    public bool HasCodeOf(AssemblyIdentity assembly) => DirectMethods.Keys.Any(method => method.Assembly.Name == assembly.Name);

    // The methods whose code the compile read for a caller and which have no function: an edit of any other one without a function
    // changes nothing of the program. Null in a build that takes no edits, which does not say.
    public ImmutableHashSet<EntityKey>? ReadMethods { get; init; }

    // The methods the compile ran for a caller, which holds what they returned.
    public ImmutableHashSet<EntityKey> EvaluatedMethods { get; init; } = [];
}

/// <summary>
/// The writes the unwritten-field folds folded by: every field written (<see cref="Written"/>), and
/// the instance fields written in every instantiation, in some, and in the closed instantiations
/// named by canonical name.
/// </summary>
internal sealed record UnitFieldWrites(
    ImmutableHashSet<EntityKey> Written,
    ImmutableHashSet<EntityKey> InstanceEverywhere,
    ImmutableHashSet<EntityKey> InstanceSomeInstantiation,
    ImmutableHashSet<string> InstanceInstantiations);

/// <summary>The runtime object offsets a compile laid out, as its plans keep them.</summary>
internal sealed record UnitRuntimeObjectLayout(
    int StringLengthOffset,
    int StringDataOffset,
    int ArrayLengthOffset,
    int ArrayDataPointerOffset,
    int ArrayElementTypeIdOffset,
    int DelegateTargetOffset,
    int DelegateMethodIdOffset,
    int DelegateInvocationListOffset,
    int DelegateInvocationCountOffset) : IRuntimeObjectLayout;

/// <summary>
/// A compile's whole-program plans as its instruction target holds them: the function
/// index map, interop imports, the module data a method's emission reads, host callbacks,
/// asynchronous bindings, delegate adapters, member execution, the runtime import selection,
/// finalization and the emission policy. The maps units record per key (call, dispatch and
/// type-test sites, root maps, by-ref effects, callable methods, delegate types, finalizable
/// types, static initializer guards and exception metadata) are left empty for a replay to
/// fill from the units' answers.
/// </summary>
internal static class UnitPlanCodec
{
    private const uint Magic = 0x4C504E4E; // "NNPL"
    // 64: which numeric locals are kept off the stack across a later call.
    private const int Version = 64;

    // The plans in pieces, of which none is longer than UnitPlanRoom.PieceLength unless one value of the plans is.
    public static ImmutableArray<ReadOnlyMemory<byte>> Encode(InstructionModuleTarget target, IRuntimeObjectLayout runtimeObjects,
        UnitProgramFacts program, UnitKeptLayouts layouts, ProgramNumbers numbers, IUnitPlanSizePolicy sizes)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(runtimeObjects);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(layouts);
        var room = new UnitPlanRoom(sizes);
        var writer = new UnitModelWriter(new UnitNumberedStringWriter(), room, UnitPlanRoom.PieceLength);
        writer.Int(unchecked((int)Magic));
        writer.Int(Version);
        var stackTraces = target.StackTraceMethods;

        Functions(writer, target.FunctionIndices);
        Interop(writer, target.InteropImports);
        Data(writer, target.ModuleData);
        Callbacks(writer, target.Plans.HostCallbacks);
        Async(writer, target.Plans.JavaScriptAsyncBindings);
        writer.Bool(!stackTraces.Symbols.IsEmpty);
        if (!stackTraces.Symbols.IsEmpty)
        {
            writer.Int(stackTraces.DirectMethodIds.Count);
            foreach (var (method, id) in stackTraces.DirectMethodIds.OrderBy(pair => pair.Value))
            {
                writer.Entity(method);
                writer.Int(id);
            }
            writer.Int(stackTraces.ConstructedMethodIds.Count);
            foreach (var (name, id) in stackTraces.ConstructedMethodIds.OrderBy(pair => pair.Value))
            {
                writer.String(name);
                writer.Int(id);
                writer.Entity(stackTraces.ConstructedDefinitions[name]);
            }
            var table = StackTraceSymbolTable.Fingerprint(stackTraces.Symbols, stackTraces.LocationSymbols);
            writer.Long((long)table.First);
            writer.Long((long)table.Second);
        }
        writer.Int(stackTraces.ExceptionTraceOffset);
        writer.Int(stackTraces.StringTypeId);
        Runtime(writer, target.RuntimeImportSelection);
        writer.Bool(target.Finalization.UsesExplicitFinalizationApi);
        Adapters(writer, target.Plans.ObjectArrayDelegateAdapters);
        Members(writer, target.Plans.MemberExecution);
        writer.Bool(target.CollectManagedMethodMemoryMetrics);
        writer.Bool(target.EnableAddressTakenAggregatePromotion);
        writer.Int((int)target.BranchPrefixDuplication);
        writer.Bool(target.EnableAggregateReferenceLanes);
        writer.Bool(target.EnableArrayMetadataCaching);
        writer.Bool(target.HoistArrayNullChecks);
        writer.Int((int)target.LoopRotation);
        writer.Bool(target.EliminateArrayStoreChecks);
        writer.Int((int)target.ScalarCallPreservation);
        writer.Bool(target.InlineSmallBlockOperations);
        writer.Bool(target.RelaxedSimd);
        writer.Bool(target.InlineArrayData);
        writer.Bool(target.InlineObjectAllocation);
        writer.Bool(target.ReachesFilters);
        writer.Bool(target.CreatesBoundedArrays);
        // The shared object dispatch bodies a sharing call site calls, by the declaration it dispatches.
        writer.Int(target.SharedObjectDispatch.Count);
        foreach (var (declaration, body) in target.SharedObjectDispatch.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(declaration);
            writer.Method(body);
        }
        // The shared arrays and their GetType.
        writer.Bool(target.SharedArrays is not null);
        if (target.SharedArrays is { } shared)
        {
            writer.Int(shared.Types.Length);
            foreach (var type in shared.Types) writer.Type(type);
            writer.Method(shared.TypeOf);
        }
        Optional(writer, target.LibraryAllocations.Object);
        Optional(writer, target.LibraryAllocations.Array);
        Optional(writer, target.LibraryAllocations.ThrownExceptionRelease);
        writer.Int(target.ArrayStores.Length);
        foreach (var (elementTypeId, stored) in target.ArrayStores)
        {
            writer.Number(elementTypeId);
            UnitTypeRunCodec.Write(writer, stored);
        }
        UnitNativePlanCodec.Write(writer, target.Plans.NativeImports, target.Plans.NativeCallbacks);
        writer.Int(runtimeObjects.StringLengthOffset);
        writer.Int(runtimeObjects.StringDataOffset);
        writer.Int(runtimeObjects.ArrayLengthOffset);
        writer.Int(runtimeObjects.ArrayDataPointerOffset);
        writer.Int(runtimeObjects.ArrayElementTypeIdOffset);
        writer.Int(runtimeObjects.DelegateTargetOffset);
        writer.Int(runtimeObjects.DelegateMethodIdOffset);
        writer.Int(runtimeObjects.DelegateInvocationListOffset);
        writer.Int(runtimeObjects.DelegateInvocationCountOffset);
        Program(writer, program);
        writer.Int(layouts.Answers.Count);
        foreach (var ((kind, key), answer) in layouts.Answers.OrderBy(static pair => pair.Key.Kind)
            .ThenBy(static pair => pair.Key.Key, StringComparer.Ordinal))
        {
            writer.Byte((byte)kind);
            writer.String(key);
            writer.Bytes(answer.Span);
        }
        UnitProgramNumbersCodec.Write(writer, numbers);
        writer.Finish();
        return [.. room.Pieces];
    }

    // The plans written, with the per-key maps empty; null for bytes of another format. The numbers are those decoded from the same
    // bytes before, or none to decode them, which takes longer than the rest.
    public static UnitPlans? Decode(ImmutableArray<ReadOnlyMemory<byte>> plans, IMethodRepository methods, IFieldRepository fields,
        ProgramNumbers? numbers = null)
    {
        if (plans.Sum(static piece => (long)piece.Length) < sizeof(int) * 2) return null;
        var reader = new UnitModelReader(default, new UnitPieceByteSource(plans), new UnitNumberedStringReader(), methods, fields);
        if (reader.Int() != unchecked((int)Magic) || reader.Int() != Version) return null;

        var functions = Functions(reader);
        var interop = Interop(reader);
        var data = Data(reader);
        var callbacks = Callbacks(reader);
        var async = Async(reader);
        UnitStackTraces? numbering = null;
        if (reader.Bool())
        {
            var count = reader.Int();
            var direct = new Dictionary<EntityKey, int>(count);
            for (var index = 0; index < count; index++)
            {
                var method = reader.Entity();
                direct.Add(method, reader.Int());
            }
            count = reader.Int();
            var constructed = new Dictionary<string, int>(count, StringComparer.Ordinal);
            var definitions = new Dictionary<string, EntityKey>(count, StringComparer.Ordinal);
            for (var index = 0; index < count; index++)
            {
                var name = reader.String()!;
                constructed.Add(name, reader.Int());
                definitions.Add(name, reader.Entity());
            }
            numbering = new(direct, constructed, definitions, new((ulong)reader.Long(), (ulong)reader.Long()));
        }
        var stackTraces = new StackTraceMethodPlan(
            ImmutableDictionary<EntityKey, int>.Empty, ImmutableDictionary<string, int>.Empty, [],
            ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty, reader.Int(), reader.Int());
        var runtime = Runtime(reader);
        var finalization = new FinalizationPlan(ImmutableHashSet<ProgramNumber>.Empty, reader.Bool());
        var adapters = Adapters(reader);
        var members = Members(reader);
        var metrics = reader.Bool();
        var promotion = reader.Bool();
        var target = new InstructionModuleTarget(
            functions, interop, data,
            Lookups.NoEntries<string, DispatchCallSiteModel>(),
            Lookups.NoEntries<string, TypeTestSiteModel>(),
            Lookups.Whole<IReadOnlyDictionary<string, MethodInstanceModel>>(ImmutableDictionary<string, MethodInstanceModel>.Empty),
            Lookups.Whole<IReadOnlyList<CliTypeIdentity>>([]),
            stackTraces, runtime, finalization,
            Lookups.NoEntries<Core.IntermediateRepresentation.Calls.ManagedCallSiteKey, Core.IntermediateRepresentation.Calls.ManagedCallSite>(),
            InstructionModulePlans.None, metrics, promotion)
        {
            BranchPrefixDuplication = (BranchPrefixDuplicationPolicy)reader.Int(),
            EnableAggregateReferenceLanes = reader.Bool(),
            EnableArrayMetadataCaching = reader.Bool(),
            HoistArrayNullChecks = reader.Bool(),
            LoopRotation = (LoopRotationPolicy)reader.Int(),
            EliminateArrayStoreChecks = reader.Bool(),
            ScalarCallPreservation = (ScalarCallPreservationPolicy)reader.Int(),
            InlineSmallBlockOperations = reader.Bool(),
            RelaxedSimd = reader.Bool(),
            InlineArrayData = reader.Bool(),
            InlineObjectAllocation = reader.Bool(),
            ReachesFilters = reader.Bool(),
            CreatesBoundedArrays = reader.Bool(),
            SharedObjectDispatch = SharedObjectDispatch(reader),
            SharedArrays = SharedArrays(reader),
            LibraryAllocations = new(Optional(reader), Optional(reader)) { ThrownExceptionRelease = Optional(reader) },
            ArrayStores = ArrayStores(reader),
        };
        var native = UnitNativePlanCodec.Read(reader);
        target = target.With(new InstructionModulePlans
        {
            HostCallbacks = callbacks,
            JavaScriptAsyncBindings = async,
            ObjectArrayDelegateAdapters = adapters,
            MemberExecution = members,
            NativeImports = native.Imports,
            NativeCallbacks = native.Callbacks,
        });
        var runtimeObjects = new UnitRuntimeObjectLayout(reader.Int(), reader.Int(), reader.Int(), reader.Int(), reader.Int(),
            reader.Int(), reader.Int(), reader.Int(), reader.Int());
        var program = Program(reader);
        var layouts = Layouts(reader);
        // They are the last.
        if (numbers is null)
        {
            numbers = UnitProgramNumbersCodec.Read(reader);
            if (!reader.AtEnd) throw new InvalidDataException("A compile's kept plans are longer than they read.");
        }
        return new(target, runtimeObjects, program) { StackTraces = numbering, Layouts = layouts, Numbers = numbers };
    }

    private static UnitKeptLayouts Layouts(UnitModelReader reader)
    {
        var count = reader.Int();
        if (count == 0) return UnitKeptLayouts.None;
        var answers = new Dictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>(count);
        for (; count > 0; count--) answers.Add(((UnitQueryKind)reader.Byte(), reader.String()!), reader.Section());
        return new(answers);
    }

    private static ImmutableArray<ArrayStoreRuns> ArrayStores(UnitModelReader reader)
    {
        var stores = ImmutableArray.CreateBuilder<ArrayStoreRuns>();
        for (var left = reader.Int(); left > 0; left--) stores.Add(new(reader.Number(ProgramNumberKind.Type), UnitTypeRunCodec.Read(reader)));
        return stores.ToImmutable();
    }

    private static SharedArrayPlan? SharedArrays(UnitModelReader reader)
    {
        if (!reader.Bool()) return null;
        var types = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        for (var count = reader.Int(); count > 0; count--) types.Add(reader.Type()!);
        return new(types.ToImmutable(), reader.Method());
    }

    private static ImmutableDictionary<string, MethodInstanceModel> SharedObjectDispatch(UnitModelReader reader)
    {
        var count = reader.Int();
        var bodies = ImmutableDictionary.CreateBuilder<string, MethodInstanceModel>(StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var declaration = reader.String()!;
            bodies.Add(declaration, reader.Method());
        }
        return bodies.ToImmutable();
    }

    private static void Program(UnitModelWriter writer, UnitProgramFacts program)
    {
        writer.Int(program.AllocatedTypes.Length);
        foreach (var type in program.AllocatedTypes) writer.Type(type);
        writer.Int(program.DirectMethods.Count);
        foreach (var (key, identity) in program.DirectMethods.OrderBy(pair => pair.Value, StringComparer.Ordinal))
        {
            writer.Entity(key);
            writer.String(identity);
        }
        writer.Int(program.ConstructedMethods.Count);
        foreach (var identity in program.ConstructedMethods.Order(StringComparer.Ordinal)) writer.String(identity);
        writer.Int(program.ByRefEffects.Count);
        foreach (var (identity, effects) in program.ByRefEffects.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(identity);
            Arguments(writer, effects.WrittenArguments);
            Arguments(writer, effects.EscapedArguments);
            Arguments(writer, effects.ReturnedArgumentAliases);
        }
        writer.Int(program.ByRefCallees.Count);
        foreach (var (identity, callees) in program.ByRefCallees.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(identity);
            writer.Int(callees.Length);
            foreach (var callee in callees) writer.String(callee);
        }
        writer.Bool(program.FieldWrites is not null);
        if (program.FieldWrites is { } writes)
        {
            Entities(writer, writes.Written);
            Entities(writer, writes.InstanceEverywhere);
            Entities(writer, writes.InstanceSomeInstantiation);
            writer.Int(writes.InstanceInstantiations.Count);
            foreach (var instantiation in writes.InstanceInstantiations.Order(StringComparer.Ordinal)) writer.String(instantiation);
        }
        Instances(writer, program.PatchableInstances);
        writer.Int(program.RuntimeTypes.Length);
        foreach (var type in program.RuntimeTypes) writer.Type(type);
        Entities(writer, program.EvaluatedMethods);
        Instances(writer, program.CallableMethods);
        writer.Bool(program.ReadMethods is not null);
        if (program.ReadMethods is { } read) Entities(writer, read);
        writer.Int(program.TypeCases.Length);
        foreach (var cases in program.TypeCases)
        {
            writer.Int((int)cases.Reason);
            writer.Bool(cases.Declaration is not null);
            if (cases.Declaration is { } declaration) UnitDeclarationCodec.Write(writer, declaration);
            Instances(writer, cases.Methods);
            writer.Bool(cases.Enum is not null);
            if (cases.Enum is { } named) writer.Entity(named);
        }
        writer.Types(program.VariantInterfaces);
        writer.Types(program.AskedAttributes);
        writer.Int(program.AskedMembers.Length);
        foreach (var member in program.AskedMembers)
        {
            writer.Int((int)member.Kind);
            writer.String(member.Name);
        }
    }

    private static ImmutableArray<UnitTypeCases> TypeCases(UnitModelReader reader)
    {
        var count = reader.Int();
        var cases = ImmutableArray.CreateBuilder<UnitTypeCases>(count);
        for (var index = 0; index < count; index++) cases.Add(new((UnitTypeCaseReason)reader.Int(), reader.Bool() ? UnitDeclarationCodec.Read(reader) : null, Instances(reader)) { Enum = reader.Bool() ? reader.Entity() : null });
        return cases.MoveToImmutable();
    }

    private static ImmutableArray<AskedMember> AskedMembers(UnitModelReader reader)
    {
        var members = ImmutableArray.CreateBuilder<AskedMember>(reader.Int());
        while (members.Count < members.Capacity) members.Add(new((MemberLookupKind)reader.Int(), reader.String()));
        return members.MoveToImmutable();
    }

    private static void Instances(UnitModelWriter writer, ImmutableArray<UnitMethodInstance> instances)
    {
        writer.Int(instances.Length);
        foreach (var instance in instances)
        {
            writer.Entity(instance.Definition);
            writer.Bytes(instance.Encoding);
        }
    }

    private static ImmutableArray<UnitMethodInstance> Instances(UnitModelReader reader)
    {
        var count = reader.Int();
        var instances = ImmutableArray.CreateBuilder<UnitMethodInstance>(count);
        for (var index = 0; index < count; index++) instances.Add(new(reader.Entity(), reader.Bytes().ToArray()));
        return instances.MoveToImmutable();
    }

    private static UnitProgramFacts Program(UnitModelReader reader)
    {
        var count = reader.Int();
        var allocated = ImmutableArray.CreateBuilder<CliTypeIdentity>(count);
        for (var index = 0; index < count; index++) allocated.Add(reader.Type()!);
        count = reader.Int();
        var direct = new Dictionary<EntityKey, string>(count);
        for (var index = 0; index < count; index++)
        {
            var key = reader.Entity();
            direct.Add(key, reader.String()!);
        }
        count = reader.Int();
        var constructed = new HashSet<string>(count, StringComparer.Ordinal);
        for (var index = 0; index < count; index++) constructed.Add(reader.String()!);
        count = reader.Int();
        var effects = new Dictionary<string, ManagedByRefMethodEffects>(count, StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var identity = reader.String()!;
            var written = Arguments(reader);
            var escaped = Arguments(reader);
            effects.Add(identity, new(written, escaped, Arguments(reader)));
        }
        count = reader.Int();
        var callees = new Dictionary<string, ImmutableArray<string>>(count, StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var identity = reader.String()!;
            var calleeCount = reader.Int();
            var list = ImmutableArray.CreateBuilder<string>(calleeCount);
            for (var callee = 0; callee < calleeCount; callee++) list.Add(reader.String()!);
            callees.Add(identity, list.MoveToImmutable());
        }
        UnitFieldWrites? fieldWrites = null;
        if (reader.Bool())
        {
            var written = Entities(reader);
            var everywhere = Entities(reader);
            var some = Entities(reader);
            count = reader.Int();
            var instantiations = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
            for (var index = 0; index < count; index++) instantiations.Add(reader.String()!);
            fieldWrites = new(written, everywhere, some, instantiations.ToImmutable());
        }
        var instances = Instances(reader);
        var runtimeTypes = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        for (count = reader.Int(); count > 0; count--) runtimeTypes.Add(reader.Type()!);
        return new(allocated.MoveToImmutable(), direct, constructed, effects, callees, fieldWrites)
        {
            PatchableInstances = instances,
            RuntimeTypes = runtimeTypes.ToImmutable(),
            EvaluatedMethods = Entities(reader),
            CallableMethods = Instances(reader),
            ReadMethods = reader.Bool() ? Entities(reader) : null,
            TypeCases = TypeCases(reader),
            VariantInterfaces = reader.Types(),
            AskedAttributes = reader.Types(),
            AskedMembers = AskedMembers(reader),
        };
    }

    private static void Arguments(UnitModelWriter writer, ImmutableHashSet<int> arguments)
    {
        writer.Int(arguments.Count);
        foreach (var argument in arguments.Order()) writer.Int(argument);
    }

    private static ImmutableHashSet<int> Arguments(UnitModelReader reader)
    {
        var count = reader.Int();
        var arguments = ImmutableHashSet.CreateBuilder<int>();
        for (var index = 0; index < count; index++) arguments.Add(reader.Int());
        return arguments.ToImmutable();
    }

    private static void Functions(UnitModelWriter writer, FunctionIndexMap map)
    {
        Keyed(writer, map.DirectMethods);
        Named(writer, map.ConstructedMethods.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.Value)));
        Named(writer, map.DelegateInvokeHelpers.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.Value)));
        Keyed(writer, map.ImportedMethods);
        Optional(writer, map.ManagedThrowFunctionIndex);
        Optional(writer, map.ManagedRethrowFunctionIndex);
        Optional(writer, map.FirstRuledOutThrow);
        Keyed(writer, map.JSImportForwarders);
        Named(writer, map.DelegateMulticastHelpers.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.Value)));
        Keyed(writer, map.DelegateInvokeMethods);
        Named(writer, map.ConstructedDelegateInvokeMethods.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.Value)));
        Named(writer, map.SharedVirtualDispatches.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.Value)));
    }

    private static FunctionIndexMap Functions(UnitModelReader reader)
    {
        var direct = Keyed(reader);
        var constructed = Named(reader).ToImmutableDictionary(pair => pair.Key, pair => new WasmFunctionIndex(pair.Value), StringComparer.Ordinal);
        var helpers = Named(reader).ToImmutableDictionary(pair => pair.Key, pair => new WasmFunctionIndex(pair.Value), StringComparer.Ordinal);
        var imported = Keyed(reader);
        return new FunctionIndexMap(direct, constructed, helpers, imported)
        {
            ManagedThrowFunctionIndex = Optional(reader),
            ManagedRethrowFunctionIndex = Optional(reader),
            FirstRuledOutThrow = Optional(reader),
            JSImportForwarders = Keyed(reader),
            DelegateMulticastHelpers = Named(reader).ToImmutableDictionary(
                pair => pair.Key, pair => new WasmFunctionIndex(pair.Value), StringComparer.Ordinal),
            DelegateInvokeMethods = Keyed(reader),
            ConstructedDelegateInvokeMethods = Named(reader).ToImmutableDictionary(
                pair => pair.Key, pair => new WasmFunctionIndex(pair.Value), StringComparer.Ordinal),
            SharedVirtualDispatches = Named(reader).ToImmutableDictionary(
                pair => pair.Key, pair => new WasmFunctionIndex(pair.Value), StringComparer.Ordinal),
        };
    }

    // Entries in key order, so equal maps encode alike.
    private static void Keyed(UnitModelWriter writer, ImmutableDictionary<EntityKey, WasmFunctionIndex> map)
    {
        writer.Int(map.Count);
        foreach (var (key, index) in map.OrderBy(pair => pair.Key.Assembly.Name, StringComparer.Ordinal)
                     .ThenBy(pair => pair.Key.MetadataToken))
        {
            writer.Entity(key);
            writer.Int(index.Value);
        }
    }

    private static ImmutableDictionary<EntityKey, WasmFunctionIndex> Keyed(UnitModelReader reader)
    {
        var count = reader.Int();
        var map = ImmutableDictionary.CreateBuilder<EntityKey, WasmFunctionIndex>();
        for (var index = 0; index < count; index++)
        {
            var key = reader.Entity();
            map.Add(key, new(reader.Int()));
        }
        return map.ToImmutable();
    }

    private static void Named(UnitModelWriter writer, IEnumerable<KeyValuePair<string, int>> entries)
    {
        var sorted = entries.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
        writer.Int(sorted.Length);
        foreach (var (key, value) in sorted)
        {
            writer.String(key);
            writer.Int(value);
        }
    }

    private static List<KeyValuePair<string, int>> Named(UnitModelReader reader)
    {
        var count = reader.Int();
        var entries = new List<KeyValuePair<string, int>>(count);
        for (var index = 0; index < count; index++)
        {
            var key = reader.String()!;
            entries.Add(KeyValuePair.Create(key, reader.Int()));
        }
        return entries;
    }

    private static void Optional(UnitModelWriter writer, OptionalFunctionIndex index) =>
        writer.Int(index.IsPresent ? index.Value : -1);

    private static OptionalFunctionIndex Optional(UnitModelReader reader) =>
        reader.Int() is var value and >= 0 ? OptionalFunctionIndex.At(value) : OptionalFunctionIndex.Missing;

    private static void Interop(UnitModelWriter writer, InteropImportPlan plan)
    {
        writer.Int(plan.Imports.Length);
        foreach (var import in plan.Imports) writer.Import(import);
        Optional(writer, plan.StringLength);
        Optional(writer, plan.CopyStringUtf16);
        Optional(writer, plan.ReleaseHandle);
        Optional(writer, plan.ReleaseSubscription);
        writer.Bool(plan.UseJavaScriptExportBoundary);
        Named(writer, plan.Conversions);
        writer.Bool(plan.RequiresExportFailure);
    }

    private static InteropImportPlan Interop(UnitModelReader reader)
    {
        var count = reader.Int();
        var imports = ImmutableArray.CreateBuilder<WasmFunctionImport>(count);
        for (var index = 0; index < count; index++) imports.Add(reader.Import());
        return new InteropImportPlan(imports.MoveToImmutable(), Optional(reader), Optional(reader), Optional(reader),
            Optional(reader), reader.Bool())
        {
            Conversions = Named(reader).ToImmutableDictionary(StringComparer.Ordinal),
            RequiresExportFailure = reader.Bool(),
        };
    }

    // What a method's emission reads of the module data that units do not record per key.
    private static void Data(UnitModelWriter writer, ModuleDataPlan data)
    {
        writer.Int(data.StaticDataEnd);
        writer.Bool(data.StaticInitializerFunctions is not null);
        if (data.StaticInitializerFunctions is { } functions)
        {
            writer.Int(functions.Initializers.Length);
            foreach (var initializer in functions.Initializers)
            {
                writer.String(initializer.Key);
                writer.Int(initializer.FunctionIndex);
                writer.Int(initializer.InitializerIndex);
                writer.Int(initializer.GuardAddress);
            }
            var failure = functions.Failure ??
                throw new InvalidOperationException("A program whose failed checks trap keeps no units.");
            writer.Int(failure.CatchMetadataAddress);
            writer.Int(failure.FunctionIndex);
            writer.Bool(failure.KeepsStackTrace);
        }
        Address(writer, data.NativeCallbackReadinessAddress);
        Address(writer, data.SidecarDescriptorAddress);
        Address(writer, data.SidecarSlotAddress);
    }

    private static ModuleDataPlan Data(UnitModelReader reader)
    {
        var end = reader.Int();
        StaticInitializerFunctionPlan? functions = null;
        if (reader.Bool())
        {
            var count = reader.Int();
            var initializers = ImmutableArray.CreateBuilder<StaticInitializerFunction>(count);
            for (var index = 0; index < count; index++)
                initializers.Add(new(reader.String()!, reader.Int(), reader.Int(), reader.Int()));
            functions = new(initializers.MoveToImmutable(), new(reader.Int(), reader.Int(), reader.Bool()));
        }
        return new ModuleDataPlan(
            ImmutableDictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata>.Empty, [], [],
            ImmutableDictionary<string, StaticInitializerGuard>.Empty, end)
        {
            StaticInitializerFunctions = functions,
            NativeCallbackReadinessAddress = Address(reader),
            SidecarDescriptorAddress = Address(reader),
            SidecarSlotAddress = Address(reader),
        };
    }

    private static void Address(UnitModelWriter writer, int? address)
    {
        writer.Bool(address is not null);
        writer.Int(address ?? 0);
    }

    private static int? Address(UnitModelReader reader)
    {
        var present = reader.Bool();
        var value = reader.Int();
        return present ? value : null;
    }

    private static void Callbacks(UnitModelWriter writer,
        ImmutableDictionary<(EntityKey Method, int ParameterIndex), HostCallbackDeclaration> callbacks)
    {
        writer.Int(callbacks.Count);
        foreach (var (key, callback) in callbacks.OrderBy(pair => pair.Key.Method.Assembly.Name, StringComparer.Ordinal)
                     .ThenBy(pair => pair.Key.Method.MetadataToken).ThenBy(pair => pair.Key.ParameterIndex))
        {
            writer.Entity(key.Method);
            writer.Int(key.ParameterIndex);
            writer.Entity(callback.ImportMethod);
            writer.Int(callback.ParameterIndex);
            writer.Method(callback.Invoke);
        }
    }

    private static ImmutableDictionary<(EntityKey Method, int ParameterIndex), HostCallbackDeclaration> Callbacks(
        UnitModelReader reader)
    {
        var count = reader.Int();
        var callbacks = ImmutableDictionary.CreateBuilder<(EntityKey Method, int ParameterIndex), HostCallbackDeclaration>();
        for (var index = 0; index < count; index++)
        {
            var method = reader.Entity();
            var parameter = reader.Int();
            var import = reader.Entity();
            var importParameter = reader.Int();
            callbacks.Add((method, parameter), new(import, importParameter, reader.Method()));
        }
        return callbacks.ToImmutable();
    }

    private static void Async(UnitModelWriter writer, IReadOnlyDictionary<EntityKey, JavaScriptAsyncMethodBinding> bindings)
    {
        writer.Int(bindings.Count);
        foreach (var (key, binding) in bindings.OrderBy(pair => pair.Key.Assembly.Name, StringComparer.Ordinal)
                     .ThenBy(pair => pair.Key.MetadataToken))
        {
            writer.Entity(key);
            writer.Entity(binding.Method);
            writer.Byte((byte)binding.Return.Kind);
            writer.Type(binding.Return.ResultType);
            writer.Type(binding.TaskType);
            writer.Method(binding.SetResult);
            writer.Method(binding.SetException);
            writer.Method(binding.SetCanceled);
            OptionalField(writer, binding.ValueTaskTaskField);
            OptionalMethod(writer, binding.ValueTaskAsTask);
            OptionalField(writer, binding.StatusField);
            OptionalField(writer, binding.ResultField);
            OptionalMethod(writer, binding.GetVoidResult);
            OptionalMethod(writer, binding.NotifyCompletion);
            writer.Bool(binding.CommandEntry is not null);
            if (binding.CommandEntry is { } commandEntry)
            {
                writer.Method(commandEntry.Start);
                writer.Method(commandEntry.Callback);
                writer.Method(commandEntry.ExitCode);
            }
        }
    }

    private static ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding> Async(UnitModelReader reader)
    {
        var count = reader.Int();
        var bindings = ImmutableDictionary.CreateBuilder<EntityKey, JavaScriptAsyncMethodBinding>();
        for (var index = 0; index < count; index++)
        {
            var key = reader.Entity();
            var method = reader.Entity();
            var kind = (JavaScriptAsyncReturnKind)reader.Byte();
            var result = reader.Type();
            var task = reader.Type()!;
            var setResult = reader.Method();
            var setException = reader.Method();
            var setCanceled = reader.Method();
            bindings.Add(key, new JavaScriptAsyncMethodBinding(method, new(kind, result), task, setResult, setException, setCanceled)
            {
                ValueTaskTaskField = OptionalField(reader),
                ValueTaskAsTask = OptionalMethod(reader),
                StatusField = OptionalField(reader)!,
                ResultField = OptionalField(reader),
                GetVoidResult = OptionalMethod(reader),
                NotifyCompletion = OptionalMethod(reader),
                CommandEntry = reader.Bool()
                    ? new(reader.Method(), reader.Method(), reader.Method())
                    : null,
            });
        }
        return bindings.ToImmutable();
    }

    private static void Runtime(UnitModelWriter writer, RuntimeImportSelection selection)
    {
        writer.Byte((byte)selection.ModuleProfile);
        writer.Bool(selection.IncludeTerminalExceptionReporter);
        writer.Bool(selection.IncludeStackTrace);
        writer.Bool(selection.IncludeExceptionCapture);
        writer.Bool(selection.IncludeEphemeronHandles);
        writer.Bool(selection.IncludeTerminalExceptionRaise);
        writer.Bool(selection.IncludeFinalization);
        writer.Bool(selection.IncludeWeakHandles);
        writer.Bool(selection.IncludeRandomSeed);
        writer.Bool(selection.IncludeArraySetValue);
        writer.Bool(selection.IncludeUnhandledExceptionHint);
        writer.Bool(selection.IncludeObjectClone);
        writer.Bool(selection.IncludeUninitializedArrays);
        writer.Bool(selection.IncludeReferenceWriteBarrier);
        writer.Bool(selection.IncludeObjectGeneration);
        writer.Bool(selection.IncludeEventLoopCollection);
        writer.Bool(selection.IncludeYoungCollection);
        writer.Bool(selection.IncludeSharedArrays);
        writer.Bool(selection.IncludeDispatchMissReport);
        writer.Bool(selection.IncludeStartupSnapshot);
        writer.Bool(selection.IncludeCheckedAccess);
        writer.Bool(selection.IncludeStackTraceRenaming);
        writer.Bool(selection.IncludeTypeExtension);
        writer.Bool(selection.IncludeUnobservedTaskReport);
        writer.Bool(selection.HasJavaScriptHost);
        writer.Bool(selection.IncludeEntryTests);
    }

    private static RuntimeImportSelection Runtime(UnitModelReader reader) => new(
        (WasmModuleProfile)reader.Byte(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(),
        reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(),
        reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(),
        reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool());

    private static void Adapters(UnitModelWriter writer, ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan> adapters)
    {
        writer.Int(adapters.Count);
        foreach (var (key, adapter) in adapters.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(key);
            writer.Method(adapter.Factory);
            writer.Type(adapter.DelegateType);
            OptionalMethod(writer, adapter.Invoke);
            writer.Method(adapter.Target);
            writer.Bool(adapter.IsSupported);
        }
    }

    private static ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan> Adapters(UnitModelReader reader)
    {
        var count = reader.Int();
        var adapters = ImmutableDictionary.CreateBuilder<string, ObjectArrayDelegateAdapterPlan>(StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var key = reader.String()!;
            var factory = reader.Method();
            var type = reader.Type()!;
            var invoke = OptionalMethod(reader);
            var target = reader.Method();
            adapters.Add(key, new(factory, type, invoke, target, reader.Bool()));
        }
        return adapters.ToImmutable();
    }

    private static void Members(UnitModelWriter writer, MemberExecutionPlan plan)
    {
        writer.Int(plan.Methods.Count);
        foreach (var (key, method) in plan.Methods.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(key);
            writer.Method(method.Descriptor);
            writer.Method(method.Callee);
            writer.Bool(method.RequiresDispatch);
            Targets(writer, method.Targets);
        }
        writer.Int(plan.Fields.Count);
        foreach (var (key, field) in plan.Fields.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(key);
            writer.Field(field);
        }
        OptionalMethod(writer, plan.UnsupportedTarget);
        Entities(writer, plan.MethodInvokers);
        writer.Bool(plan.DelegateInvocation is not null);
        if (plan.DelegateInvocation is not { } invocation) return;
        writer.Int(invocation.Methods.Count);
        foreach (var (key, method) in invocation.Methods.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(key);
            writer.Method(method);
        }
        Entities(writer, invocation.Invokers);
        writer.Method(invocation.UnsupportedTarget);
        writer.Method(invocation.ArgumentTarget);
        writer.Method(invocation.ParameterCountTarget);
        writer.Method(invocation.InvocationTarget);
    }

    private static MemberExecutionPlan Members(UnitModelReader reader)
    {
        var count = reader.Int();
        var methods = ImmutableDictionary.CreateBuilder<string, MemberMethodExecutionPlan>(StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var key = reader.String()!;
            var descriptor = reader.Method();
            var callee = reader.Method();
            var dispatch = reader.Bool();
            methods.Add(key, new(descriptor, callee, dispatch, Targets(reader)));
        }
        count = reader.Int();
        var fields = ImmutableDictionary.CreateBuilder<string, FieldInstanceModel>(StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var key = reader.String()!;
            fields.Add(key, reader.Field());
        }
        var unsupported = OptionalMethod(reader);
        var invokers = Entities(reader);
        DelegateDynamicInvokePlan? invocation = null;
        if (reader.Bool())
        {
            count = reader.Int();
            var invoked = ImmutableDictionary.CreateBuilder<string, MethodInstanceModel>(StringComparer.Ordinal);
            for (var index = 0; index < count; index++)
            {
                var key = reader.String()!;
                invoked.Add(key, reader.Method());
            }
            var invocationInvokers = Entities(reader);
            invocation = new(invoked.ToImmutable(), invocationInvokers, reader.Method(), reader.Method(), reader.Method(),
                reader.Method());
        }
        return new MemberExecutionPlan(methods.ToImmutable(), fields.ToImmutable(), unsupported)
        {
            MethodInvokers = invokers,
            DelegateInvocation = invocation,
        };
    }

    private static void Targets(UnitModelWriter writer, ImmutableArray<DispatchTargetModel> targets)
    {
        writer.Int(targets.Length);
        foreach (var target in targets)
        {
            writer.Type(target.ReceiverType);
            writer.Method(target.Method);
        }
    }

    private static ImmutableArray<DispatchTargetModel> Targets(UnitModelReader reader)
    {
        var count = reader.Int();
        var targets = ImmutableArray.CreateBuilder<DispatchTargetModel>(count);
        for (var index = 0; index < count; index++)
        {
            var receiver = reader.Type()!;
            targets.Add(new(receiver, reader.Method()));
        }
        return targets.MoveToImmutable();
    }

    private static void Entities(UnitModelWriter writer, ImmutableHashSet<EntityKey> keys)
    {
        writer.Int(keys.Count);
        foreach (var key in keys.OrderBy(key => key.Assembly.Name, StringComparer.Ordinal).ThenBy(key => key.MetadataToken))
            writer.Entity(key);
    }

    private static ImmutableHashSet<EntityKey> Entities(UnitModelReader reader)
    {
        var count = reader.Int();
        var keys = ImmutableHashSet.CreateBuilder<EntityKey>();
        for (var index = 0; index < count; index++) keys.Add(reader.Entity());
        return keys.ToImmutable();
    }

    private static void OptionalMethod(UnitModelWriter writer, MethodInstanceModel? method)
    {
        writer.Bool(method is not null);
        if (method is not null) writer.Method(method);
    }

    private static MethodInstanceModel? OptionalMethod(UnitModelReader reader) => reader.Bool() ? reader.Method() : null;

    private static void OptionalField(UnitModelWriter writer, FieldInstanceModel? field)
    {
        writer.Bool(field is not null);
        if (field is not null) writer.Field(field);
    }

    private static FieldInstanceModel? OptionalField(UnitModelReader reader) => reader.Bool() ? reader.Field() : null;
}
