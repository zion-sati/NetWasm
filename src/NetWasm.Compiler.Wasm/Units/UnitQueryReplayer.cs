// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

internal enum UnitQueryStatus
{
    Answered,
    // The query's argument cannot be rebuilt from its key.
    Unbuildable,
    // The provider now fails for it.
    Failed,
}

/// <summary>This compile's answer to a recorded query, as emission records it.</summary>
internal readonly record struct UnitQueryAnswer(UnitQueryStatus Status, UnitAnswer Answer);

internal interface IUnitQueryReplayer
{
    // Asks a recorded query again, as the unit's emission asked it, in this compile.
    UnitQueryAnswer Replay(
        UnitQueryKind kind,
        string key,
        UnitQueryArguments arguments,
        InstructionModuleTarget target);
}

/// <summary>
/// Re-asks recorded queries through the same recording providers and target view that
/// recorded them, so each answer is fingerprinted exactly as it was. A query's argument is
/// rebuilt from its key: text keys directly, types, fields and methods from the identities
/// the given arguments name. One per worker: it asks the worker's own providers.
/// </summary>
internal sealed class UnitQueryReplayer(
    IUnitDependencyRecorder recorder,
    Func<Action, ImmutableArray<UnitDependency>> recording,
    ITypeLayoutProvider types,
    IValueLayoutProvider values,
    IInstanceFieldLayoutProvider fields,
    IValueTypeEqualityFieldPlanner comparedFields,
    IStaticFieldLayoutProvider statics,
    IStaticDataLayout data,
    IMemberDescriptorLayout descriptors,
    IManagedExceptionObjectProvider exceptions,
    ITypeDescriptorSource typeDescriptors,
    ITypeDefinitionResolver typeDefinitions,
    IFieldRepository fieldDefinitions,
    IUnitTypeResolver typeResolver) : IUnitQueryReplayer
{
    private InstructionModuleTarget? _target;
    private InstructionModuleTarget? _view;

    public UnitQueryAnswer Replay(
        UnitQueryKind kind,
        string key,
        UnitQueryArguments arguments,
        InstructionModuleTarget target)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(target);
        if (!ReferenceEquals(_target, target))
        {
            _view = UnitTargetViews.Recording(target, recorder);
            _target = target;
        }
        var asked = false;
        ImmutableArray<UnitDependency> answers;
        try
        {
            answers = recording(() => asked = Ask(kind, key, arguments, _view!));
        }
        catch (CompilerException)
        {
            return new(UnitQueryStatus.Failed, default);
        }
        catch (KeyNotFoundException)
        {
            return new(UnitQueryStatus.Failed, default);
        }
        if (asked)
        {
            foreach (var answer in answers)
            {
                if (answer.Kind == kind && string.Equals(answer.Key, key, StringComparison.Ordinal))
                    return new(UnitQueryStatus.Answered, answer.Answer);
            }
        }
        return new(UnitQueryStatus.Unbuildable, default);
    }

    private bool Ask(UnitQueryKind kind, string key, UnitQueryArguments arguments, InstructionModuleTarget view)
    {
        switch (kind)
        {
            case UnitQueryKind.ObjectLayout:
                if (typeResolver.Resolve(key, arguments) is not { } type) return false;
                _ = types.GetObjectLayout(type);
                return true;
            case UnitQueryKind.ObjectLayoutLookup:
                if (typeResolver.Resolve(key, arguments) is not { } looked) return false;
                _ = types.GetObjectLayout(looked, out _);
                return true;
            case UnitQueryKind.ObjectLayoutOfDefinition:
                if (!TryParse(key, out var definition)) return false;
                _ = types.GetObjectLayout(definition);
                return true;
            case UnitQueryKind.StringTypeId:
                _ = types.StringTypeId;
                return true;
            case UnitQueryKind.TypeTypeId:
                _ = types.TypeTypeId;
                return true;
            case UnitQueryKind.ValueLayout:
                if (typeResolver.Resolve(key, arguments) is not { } value) return false;
                _ = values.GetValueLayout(value);
                return true;
            case UnitQueryKind.InstanceField:
                if (!TryField(key, arguments, out var field)) return false;
                _ = fields.GetFieldLayout(field);
                return true;
            case UnitQueryKind.InstanceFieldOfDefinition:
                if (!TryParse(key, out definition)) return false;
                _ = fields.GetFieldLayout(definition);
                return true;
            case UnitQueryKind.StructEquality:
            case UnitQueryKind.StructHashCode:
                if (typeResolver.Resolve(key, arguments) is not { } compared) return false;
                _ = comparedFields.Plan(compared,
                    kind == UnitQueryKind.StructEquality ? StructComparison.Equality : StructComparison.HashCode);
                return true;
            case UnitQueryKind.StaticField:
                if (!TryField(key, arguments, out field)) return false;
                _ = statics.GetStaticFieldLayout(field);
                return true;
            case UnitQueryKind.StaticFieldOfDefinition:
                if (!TryParse(key, out definition)) return false;
                _ = statics.GetStaticFieldLayout(definition);
                return true;
            case UnitQueryKind.StringLayout:
                _ = data.GetStringLayout(key);
                return true;
            case UnitQueryKind.StringLiterals:
                _ = key == "start" ? data.StringLiteralsStart : data.StringLiteralsEnd;
                return true;
            case UnitQueryKind.StaticDataEnd:
                _ = data.StaticDataEnd;
                return true;
            case UnitQueryKind.StaticRootTable:
                _ = data.StaticRootTableAddress;
                return true;
            case UnitQueryKind.DataSegments:
                _ = data.DataSegments;
                return true;
            case UnitQueryKind.TypeTable:
                _ = data.TypeTableAddress;
                return true;
            case UnitQueryKind.TypeObjectAddress:
                _ = data.TypeObjectAddresses.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.TypeObjectCache:
                _ = data.TypeObjectCacheAddress;
                return true;
            case UnitQueryKind.MethodDescriptorAddress:
                if (!arguments.Methods.TryGetValue(key, out var method)) return false;
                _ = descriptors.GetDescriptorAddress(method);
                return true;
            case UnitQueryKind.FieldDescriptorAddress:
                if (!TryField(key, arguments, out field)) return false;
                _ = descriptors.GetDescriptorAddress(field);
                return true;
            case UnitQueryKind.MemberDescriptorOffsets:
                _ = key == "declaring-type-id"
                    ? descriptors.DeclaringTypeIdOffset
                    : descriptors.RequiresDeclaringTypeOffset;
                return true;
            case UnitQueryKind.ExceptionObject:
                if (!Enum.TryParse<ManagedExceptionKind>(key, out var exception)) return false;
                _ = exceptions.GetExceptionObject(exception);
                return true;
            case UnitQueryKind.TypeDescriptors:
                _ = typeDescriptors.TypeDescriptors;
                return true;
            case UnitQueryKind.ConstructedTypeDescriptors:
                _ = typeDescriptors.ConstructedTypeDescriptors;
                return true;
            case UnitQueryKind.ValueTypeDescriptors:
                _ = typeDescriptors.ValueTypeDescriptors;
                return true;
            case UnitQueryKind.MetadataTypeDescriptors:
                _ = typeDescriptors.MetadataTypeDescriptors;
                return true;
            case UnitQueryKind.EnumMetadata:
                _ = ((IEnumMetadataSource)typeDescriptors).EnumMetadata;
                return true;
            case UnitQueryKind.StructMarshalling:
                _ = ((IStructMarshallingSource)typeDescriptors).StructMarshalling;
                return true;
            case UnitQueryKind.UninitializedObjectTypes:
                _ = ((IUninitializedObjectSource)typeDescriptors).UninitializedObjectTypes;
                return true;
            case UnitQueryKind.ManagedCallSite:
                {
                    var separator = key.LastIndexOf('@');
                    if (separator < 0 || !int.TryParse(key.AsSpan(separator + 1), NumberStyles.HexNumber,
                            CultureInfo.InvariantCulture, out var offset))
                    {
                        return false;
                    }
                    _ = view.ManagedCallSites.TryGetValue(
                        new ManagedCallSiteKey(new ManagedMethodIdentity(key[..separator]), offset), out _);
                    return true;
                }
            case UnitQueryKind.ByRefEffects:
                _ = view.ManagedByRefEffects.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.DispatchCallSite:
                _ = view.DispatchCallSites.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.TypeTestSite:
                _ = view.TypeTestSites.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.TypeTestRuns:
                _ = view.TypeTests.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.RootMap:
                _ = view.RootMaps.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.FunctionAddress:
                {
                    var found = key.StartsWith("c:", StringComparison.Ordinal)
                        ? view.FunctionIndices.TryGetConstructedMethod(key[2..], out var index)
                        : TryParse(key[2..], out var function) & view.FunctionIndices.TryGetMethod(function, out index);
                    recorder.Record(UnitQueryKind.FunctionAddress, key,
                        UnitTargetAnswers.FunctionAddress(found ? new(ProgramNumberKind.TableSlot, view.FunctionIndices.GetAddress(index)) : null));
                    return true;
                }
            case UnitQueryKind.Finalizable:
                if (typeResolver.Resolve(key, arguments) is not { } allocated) return false;
                _ = view.FinalizableTypes.Contains(new(allocated, types.GetObjectLayout(allocated).TypeId));
                return true;
            case UnitQueryKind.DelegateTypes:
                _ = view.DelegateTypes.Read();
                return true;
            case UnitQueryKind.CallableMethods:
                _ = view.CallableMethods.Read();
                return true;
            case UnitQueryKind.TargetPlans:
                recorder.Record(UnitQueryKind.TargetPlans, key, UnitTargetFingerprint.Of(view));
                return true;
            case UnitQueryKind.HostCallback:
                if (!UnitTargetKeys.TryParseHostCallback(key, out var callback)) return false;
                _ = view.MethodPlans.HostCallbacks.TryGetValue(callback, out _);
                return true;
            case UnitQueryKind.JavaScriptAsyncBinding:
                if (!TryParse(key, out definition)) return false;
                _ = view.MethodPlans.JavaScriptAsyncBindings.TryGetValue(definition, out _);
                return true;
            case UnitQueryKind.ObjectArrayDelegateAdapter:
                _ = view.MethodPlans.ObjectArrayDelegateAdapters.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.MemberExecution:
                _ = view.MethodPlans.MemberExecution.Plan.Read();
                return true;
            case UnitQueryKind.NativeImport:
                if (!TryParse(key, out definition)) return false;
                _ = view.MethodPlans.NativeImports.ByMethod.TryGetValue(definition, out _);
                return true;
            case UnitQueryKind.NativeCallback:
                _ = view.MethodPlans.NativeCallbacks.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.StackTraceDirectMethodId:
                if (!TryParse(key, out definition)) return false;
                _ = view.StackTraceLookups.DirectMethodIds.TryGetValue(definition, out _);
                return true;
            case UnitQueryKind.StackTraceConstructedMethodId:
                _ = view.StackTraceLookups.ConstructedMethodIds.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.StackTraceLocationSymbols:
                if (Traced(key, view.StackTraceLookups) is not { } traced) return false;
                _ = view.StackTraceLookups.LocationSymbols.TryGetValue(traced, out _);
                return true;
            case UnitQueryKind.StaticInitializerGuard:
                _ = view.StaticInitializerGuards.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.ExceptionMetadata:
                if (!UnitTargetKeys.TryParseExceptionGroup(key, out var group)) return false;
                _ = view.ExceptionMetadata.TryGetValue(group, out _);
                return true;
            default:
                return false;
        }
    }

    // A traced method by its key (UnitTargetKeys), with the number stack traces give it now.
    private static TracedMethod? Traced(string key, StackTraceMethodLookups lookups)
    {
        if (key.StartsWith("c:", StringComparison.Ordinal))
        {
            _ = lookups.ConstructedMethodIds.TryGetValue(key[2..], out var constructed);
            return new(default, key[2..], new(ProgramNumberKind.TracedMethod, constructed));
        }
        if (!key.StartsWith("d:", StringComparison.Ordinal) || !TryParse(key[2..], out var definition)) return null;
        _ = lookups.DirectMethodIds.TryGetValue(definition, out var direct);
        return new(definition, null, new(ProgramNumberKind.TracedMethod, direct));
    }

    // A field by canonical name: one the arguments name, or a field of a type they name,
    // instantiated as emission instantiates a declaring type's fields.
    private bool TryField(string key, UnitQueryArguments arguments, out FieldInstanceModel field)
    {
        if (arguments.Fields.TryGetValue(key, out field!))
            return true;
        var separator = key.LastIndexOf("::0x", StringComparison.Ordinal);
        if (separator <= 0 || !int.TryParse(key.AsSpan(separator + 4), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out var token) ||
            typeResolver.Resolve(key[..separator], arguments) is not { } declaring)
        {
            return false;
        }
        foreach (var candidate in typeDefinitions.ResolveTypeIdentity(declaring).Fields)
        {
            if (candidate.MetadataToken != token)
                continue;
            var definition = fieldDefinitions.GetField(candidate);
            field = new(definition, declaring, definition.SignatureType.Substitute(declaring.TypeArguments));
            return string.Equals(field.CanonicalName, key, StringComparison.Ordinal);
        }
        return false;
    }

    internal static bool TryParse(string key, out EntityKey definition)
    {
        definition = default;
        var separator = key.LastIndexOf(":0x", StringComparison.Ordinal);
        if (separator < 0 || !int.TryParse(key.AsSpan(separator + 3), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out var token))
        {
            return false;
        }
        definition = new(new AssemblyIdentity(key[..separator]), token);
        return true;
    }
}

/// <summary>The types, fields and methods a method's body names, by canonical name.</summary>
internal sealed record UnitQueryArguments(
    IEntryLookup<string, CliTypeIdentity> Types,
    IEntryLookup<string, FieldInstanceModel> Fields,
    IEntryLookup<string, MethodInstanceModel> Methods)
{
    // The members one method's body names by definition (non-generic owners), whose types
    // are found through the metadata only when a query needs them.
    public ImmutableArray<EntityKey> Definitions { get; init; } = [];

    // This method's identities, then the program's for names it does not hold.
    public UnitQueryArguments Before(UnitQueryArguments program) => new(
        new Fallback<CliTypeIdentity>(Types, program.Types),
        new Fallback<FieldInstanceModel>(Fields, program.Fields),
        new Fallback<MethodInstanceModel>(Methods, program.Methods))
    {
        Definitions = Definitions,
    };

    // A method's identities from its analyzed body.
    public static UnitQueryArguments Of(NetWasm.Compiler.ControlFlow.ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var definitions = ImmutableArray.CreateBuilder<EntityKey>();
        var facts = method.Facts;
        foreach (var instruction in facts.Instructions)
        {
            if (instruction.Operand is CilOperand.Entity entity) definitions.Add(entity.Key);
        }
        return Of(method.Method, method.Method.Definition, facts.LocalTypes, facts.Instructions,
            facts.ExceptionRegions.Select(region => region.CatchTypeIdentity)) with
        {
            Definitions = definitions.ToImmutable(),
        };
    }

    // Every identity the analyzed bodies name.
    public static UnitQueryArguments Of(IEnumerable<NetWasm.Compiler.ControlFlow.ManagedMethodBody> all) =>
        Over(UnitQueryIdentities.Of(all));

    internal static UnitQueryArguments Over(UnitQueryIdentities identities) =>
        new(Lookups.Of(identities.Types), Lookups.Of(identities.Fields), Lookups.Of(identities.Methods));

    private static UnitQueryArguments Of(
        MethodInstanceModel? instance,
        MethodDefinitionModel definition,
        ImmutableArray<CliTypeIdentity> locals,
        ImmutableArray<CilInstruction> instructions,
        IEnumerable<CliTypeIdentity?> catchTypes)
    {
        var index = new UnitQueryIdentities.Index();
        index.AddBody(instance, definition, locals, instructions, catchTypes);
        return Over(index.ToIdentities());
    }

    private sealed class Fallback<T>(
        IEntryLookup<string, T> first,
        IEntryLookup<string, T> second) : IEntryLookup<string, T>
    {
        public bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T value) =>
            first.TryGetValue(key, out value) || second.TryGetValue(key, out value);
    }
}

/// <summary>The types, fields and methods bodies name, by canonical name.</summary>
internal sealed record UnitQueryIdentities(
    IReadOnlyDictionary<string, CliTypeIdentity> Types,
    IReadOnlyDictionary<string, FieldInstanceModel> Fields,
    IReadOnlyDictionary<string, MethodInstanceModel> Methods)
{
    public static UnitQueryIdentities Of(IEnumerable<NetWasm.Compiler.ControlFlow.ManagedMethodBody> all)
    {
        var index = new Index();
        foreach (var method in all)
        {
            var facts = method.Facts;
            index.AddBody(method.Method, method.Method.Definition, facts.LocalTypes, facts.Instructions,
                facts.ExceptionRegions.Select(region => region.CatchTypeIdentity));
        }
        return index.ToIdentities();
    }

    // The identities bodies name, transitively through type arguments, element types,
    // signatures and field types.
    internal sealed class Index
    {
        private readonly Dictionary<string, CliTypeIdentity> _types = new(StringComparer.Ordinal);
        private readonly Dictionary<string, FieldInstanceModel> _fields = new(StringComparer.Ordinal);
        private readonly Dictionary<string, MethodInstanceModel> _methods = new(StringComparer.Ordinal);

        internal UnitQueryIdentities ToIdentities() => new(_types, _fields, _methods);

        internal void AddBody(
            MethodInstanceModel? instance,
            MethodDefinitionModel definition,
            ImmutableArray<CliTypeIdentity> locals,
            ImmutableArray<CilInstruction> instructions,
            IEnumerable<CliTypeIdentity?> catchTypes)
        {
            if (instance is not null) AddMethod(instance);
            AddType(definition.Signature.ReturnSignatureType);
            foreach (var parameter in definition.Signature.ParameterSignatureTypes) AddType(parameter);
            foreach (var local in locals) AddType(local);
            foreach (var instruction in instructions)
            {
                switch (instruction.Operand)
                {
                    case CilOperand.MethodInstance call: AddMethod(call.Value); break;
                    case CilOperand.FieldInstance access: AddField(access.Value); break;
                    case CilOperand.TypeIdentity type: AddType(type.Value); break;
                    case CilOperand.ExactType type: AddType(type.Value); break;
                    case CilOperand.ArrayInitializerData initializer: AddField(initializer.Field); break;
                    case CilOperand.ReadOnlySpanData span:
                        AddField(span.Field);
                        AddType(span.SpanType);
                        AddType(span.ElementType);
                        break;
                    case CilOperand.CallSite site:
                        AddType(site.Signature.ReturnSignatureType);
                        foreach (var parameter in site.Signature.ParameterSignatureTypes) AddType(parameter);
                        break;
                }
            }
            foreach (var catchType in catchTypes) AddType(catchType);
        }

        private void AddType(CliTypeIdentity? type)
        {
            if (type is null || !_types.TryAdd(type.CanonicalName, type)) return;
            foreach (var argument in type.TypeArguments) AddType(argument);
            AddType(type.ElementType);
        }

        private void AddMethod(MethodInstanceModel instance)
        {
            if (!_methods.TryAdd(instance.CanonicalName, instance)) return;
            AddType(instance.DeclaringType);
            foreach (var argument in instance.MethodArguments) AddType(argument);
            AddType(instance.Signature.ReturnSignatureType);
            foreach (var parameter in instance.Signature.ParameterSignatureTypes) AddType(parameter);
        }

        private void AddField(FieldInstanceModel field)
        {
            if (!_fields.TryAdd(field.CanonicalName, field)) return;
            AddType(field.DeclaringType);
            AddType(field.FieldType);
        }
    }

    // The first identities shadow the second, so the view answers keys but is never
    // enumerated: listing both would name a shadowed key twice.
}
