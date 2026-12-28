// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>
/// As .NET's ValueType, a field whose struct type overrides Equals is compared by that method, and one in a nullable by the
/// method of the type in it. Any other struct in it is compared by its own fields, which gives the same answer without the
/// boxes .NET makes.
/// </summary>
public sealed class StructComparisonPlanner(
    ITypeDefinitionResolver types,
    IFieldRepository fields,
    IMethodRepository methods,
    INullableTypeResolver nullables) : IStructComparisonPlanner
{
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly INullableTypeResolver _nullables = nullables ?? throw new ArgumentNullException(nameof(nullables));

    // What a nullable answers depends on everything in it. The planner lives as long as the program it reads, and the methods
    // of a program are compiled by several threads.
    private readonly ConcurrentDictionary<CliTypeIdentity, bool> _comparesByValue = new();
    private readonly ConcurrentDictionary<CliTypeIdentity, bool> _refusesHashCode = new();

    public ImmutableArray<ComparedStructField> Plan(CliTypeIdentity type, StructComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (IsInlineArray(type)) return [new([], type, FieldAnswer.InlineArray)];
        var result = ImmutableArray.CreateBuilder<ComparedStructField>();
        AddFields(type, comparison, [], [], result);
        return result.ToImmutable();
    }

    private void AddFields(CliTypeIdentity type, StructComparison comparison, ImmutableArray<StructFieldStep> path,
        ImmutableHashSet<string> active, ImmutableArray<ComparedStructField>.Builder result)
    {
        if (!HasFields(type))
        {
            result.Add(new(path, type, FieldAnswer.Value));
            return;
        }
        var inside = Enter(type, active);
        foreach (var step in Steps(type))
        {
            AddField(step.Field.FieldType, comparison, path.Add(step), inside, result);
        }
    }

    private static ImmutableHashSet<string> Enter(CliTypeIdentity type, ImmutableHashSet<string> active) =>
        active.Contains(type.CanonicalName)
            ? throw new InvalidOperationException($"recursive value equality layout for '{type.CanonicalName}'")
            : active.Add(type.CanonicalName);

    private void AddField(CliTypeIdentity type, StructComparison comparison, ImmutableArray<StructFieldStep> path,
        ImmutableHashSet<string> active, ImmutableArray<ComparedStructField>.Builder result)
    {
        var answer = Answer(type, active);
        // .NET hashes a struct that holds an inline array, though it does not compare one.
        if (answer == FieldAnswer.Value || answer == FieldAnswer.InlineArray && comparison == StructComparison.HashCode)
        {
            AddFields(type, comparison, path, active, result);
        }
        else if (comparison == StructComparison.HashCode && RefusesHashCode(type))
        {
            // .NET asks only the first field, so behind another one a value without a hash code does no harm there.
            if (result.Count == 0) result.Add(new(path, type, answer));
        }
        else if (comparison == StructComparison.Equality || HashesAsItCompares(type, answer))
        {
            result.Add(new(path, type, answer));
        }
        // Values its Equals calls equal may differ in any field, so none may count in the hash code but the one .NET takes:
        // the first field of the first field.
        else if (result.Count == 0)
        {
            AddFirstField(type, path, active, result);
        }
    }

    private void AddFirstField(CliTypeIdentity type, ImmutableArray<StructFieldStep> path, ImmutableHashSet<string> active,
        ImmutableArray<ComparedStructField>.Builder result)
    {
        var inner = _nullables.Resolve(type) ?? type;
        var steps = inner == type ? path : path.Add(Steps(type).First(step => step.Field.FieldType.Equals(inner)));
        if (Steps(inner).Select(static step => (StructFieldStep?)step).FirstOrDefault() is { } first)
        {
            AddField(first.Field.FieldType, StructComparison.HashCode, steps.Add(first), active.Add(inner.CanonicalName), result);
        }
    }

    private FieldAnswer Answer(CliTypeIdentity type, ImmutableHashSet<string> active)
    {
        if (!HasFields(type)) return FieldAnswer.Value;
        if (_nullables.Resolve(type) is not { } inner)
        {
            return Overrides(type, "Equals", 1) ? FieldAnswer.OwnMethod
                : IsInlineArray(type) ? FieldAnswer.InlineArray
                : FieldAnswer.Value;
        }
        // An empty nullable's value is not looked at, so one that would ask any method cannot be compared field by field.
        return ComparesByValue(inner, active) ? FieldAnswer.Value : FieldAnswer.NullableOwnMethod;
    }

    // Whether the comparison of the type asks no method, at any depth.
    private bool ComparesByValue(CliTypeIdentity type, ImmutableHashSet<string> active)
    {
        if (!HasFields(type)) return true;
        if (_comparesByValue.TryGetValue(type, out var known)) return known;
        var inside = Enter(type, active);
        return _comparesByValue[type] = Answer(type, inside) == FieldAnswer.Value &&
            Steps(type).All(step => ComparesByValue(step.Field.FieldType, inside));
    }

    // Whether a value in the nullable has no hash code: an inline array's, or that of a struct with such a nullable first.
    private bool RefusesHashCode(CliTypeIdentity type) =>
        _nullables.Resolve(type) is { } inner && _refusesHashCode.GetOrAdd(type, _ => !Overrides(inner, "GetHashCode", 0) &&
            Plan(inner, StructComparison.HashCode).Any(field => field.Answer == FieldAnswer.InlineArray || RefusesHashCode(field.Type)));

    // Whether the type's hash code goes with its Equals: it overrides both, or neither and ValueType answers both.
    private bool HashesAsItCompares(CliTypeIdentity type, FieldAnswer answer)
    {
        var compared = answer == FieldAnswer.NullableOwnMethod ? _nullables.Resolve(type)! : type;
        return Overrides(compared, "GetHashCode", 0) || !Overrides(compared, "Equals", 1);
    }

    private bool Overrides(CliTypeIdentity type, string name, int parameters) =>
        Definition(type).Methods.Select(_methods.GetMethod).Any(method =>
            method is { IsStatic: false, IsVirtual: true, IsNewSlot: false } && method.Name == name &&
            method.Signature.ParameterSignatureTypes.Length == parameters &&
            method.Signature.ParameterSignatureTypes.All(static parameter => parameter.CanonicalName == "primitive:object"));

    private IEnumerable<StructFieldStep> Steps(CliTypeIdentity type)
    {
        var definition = Definition(type);
        ImmutableArray<CliTypeIdentity> arguments = type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [];
        return definition.Fields
            .Select(_fields.GetField)
            .Where(static field => !field.IsStatic)
            .OrderBy(static field => field.Key.MetadataToken)
            .Select(field => new FieldInstanceModel(field, type, field.SignatureType.Substitute(arguments)))
            .SelectMany(field => Enumerable.Range(0, Math.Max(1, definition.InlineArrayLength))
                .Select(element => new StructFieldStep(field, element)));
    }

    private bool IsInlineArray(CliTypeIdentity type) => HasFields(type) && Definition(type).InlineArrayLength != 0;

    private TypeDefinitionModel Definition(CliTypeIdentity type) =>
        _types.ResolveTypeIdentity(type.Shape == CliTypeShape.GenericInstantiation ? type.ElementType! : type);

    // A pointer, function pointer or by-reference field compares as its bits, as .NET's ValueType.Equals does.
    private static bool HasFields(CliTypeIdentity type) =>
        type.IsValueType && type.Shape is not (CliTypeShape.Primitive or CliTypeShape.ManagedByReference or
            CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer);
}
