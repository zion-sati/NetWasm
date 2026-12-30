// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

// Mediator: answers DataAnnotations' ValidatedPropertyTable.Of(Type), GetValue(Type, object, int) and
// UnattributedOf(Type) in the settled program, which Validator's object and property paths and
// ValidationContext.DisplayName reach in place of TypeDescriptor's reflection. Each call becomes a comparison of its Type
// with the program's run-time types that carry a ValidationAttribute on themselves or a base, or a ValidationAttribute or
// DisplayAttribute on a listed property (ValidatedTypePlanner), each answering for that type: its entry, its property's
// value read through the getter, or its other properties' names and types. Any other type answers null. The run-time
// types are the closure's (a typeof, a GetType() result, an allocation), so the answer roots no type; a program that
// never reaches the calls gets no table, and one that reaches them pays only for the types and properties that carry
// those attributes, for the getters of those that carry a ValidationAttribute, and for the other properties' names and
// types only where it reaches UnattributedOf (TryValidateProperty and ValidateProperty).
//
// The closure grows as the answers reach getters and attribute constructors, so each round answers the calls again from
// the method's own body, as RuntimeTypeAttributeQueryReducer does; a body whose cases are unchanged is left as it is,
// which ends the reduction.
internal sealed class ValidatedPropertyTableReducer(
    ICalledMethodResolver calls,
    EntityKey table,
    EntityKey value,
    EntityKey unattributed,
    ImmutableArray<CliTypeIdentity> listed,
    IValidatedTypePlanner planner,
    IValidatedPropertyTableCilBuilder builder,
    IAttributeQueryBodyRewriter bodies) : IReachableProgramReducer
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IValidatedTypePlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IValidatedPropertyTableCilBuilder _builder = builder ?? throw new ArgumentNullException(nameof(builder));
    private readonly IAttributeQueryBodyRewriter _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly Dictionary<string, LoweredBody> _lowered = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<CliTypeIdentity, ValidatedTypePlan?> _plans = new();

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        ImmutableArray<ValidatedTypePlan>? cases = null;
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName))
        {
            var name = method.Method.CanonicalName;
            var previous = _lowered.GetValueOrDefault(name) is { } lowered && Carries(method.Body) ? lowered : null;
            var source = previous?.Source ?? method.Body;
            if (!source.Instructions.Any(instruction => Answered(instruction) is not null))
            {
                continue;
            }
            cases ??= Cases(program);
            var key = string.Join(",", cases.Value.Select(plan => plan.Type.CanonicalName));
            if (previous is not null && previous.Cases == key)
            {
                continue;
            }
            var next = new LoweredBody(source, Lower(source, cases.Value), key);
            _lowered[name] = next;
            result.Add(name, next.Body);
        }
        return result.ToImmutable();
    }

    // The run-time types with a table entry, in canonical name order, each planned once.
    private ImmutableArray<ValidatedTypePlan> Cases(ReachableProgram program) =>
    [
        .. program.RuntimeTypes.Concat(program.AllocatedTypes).Distinct()
            .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)
            .Select(type => _plans.GetOrAdd(type, _planner.Plan))
            .OfType<ValidatedTypePlan>(),
    ];

    private CilMethodBody Lower(CilMethodBody body, ImmutableArray<ValidatedTypePlan> cases)
    {
        var replacements = ImmutableDictionary.CreateBuilder<int, AttributeCilFragment>();
        var nextLocal = body.Locals.Length;
        foreach (var instruction in body.Instructions)
        {
            if (Answered(instruction) is not { } method)
            {
                continue;
            }
            var arguments = method.Signature.ParameterSignatureTypes;
            var key = method.Definition.Key;
            var call = key == table ? ValidatedPropertyTableCall.Of
                : key == value ? ValidatedPropertyTableCall.GetValue
                : ValidatedPropertyTableCall.UnattributedOf;
            var fragment = _builder.Build(call, cases, arguments, nextLocal);
            replacements.Add(instruction.Offset, fragment);
            nextLocal += fragment.LocalTypes.Length;
        }
        var answered = _bodies.Rewrite(body, replacements.ToImmutable());
        return answered with
        {
            OptimizesAgain = true,
            AskedAttributes = [.. body.AskedAttributes, .. listed],
            // The table lists the properties of its types, so any property more or less may change it.
            AskedMembers = [.. answered.AskedMembers, new(MemberLookupKind.Property, null)],
        };
    }

    // The table call an instruction makes, if it makes one.
    private MethodInstanceModel? Answered(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call && _calls.Resolve(instruction) is { } method &&
        (method.Definition.Key == table || method.Definition.Key == value || method.Definition.Key == unattributed)
            ? method
            : null;

    // Whether the body carries the rewrite: none of the table calls is still in it.
    private bool Carries(CilMethodBody body) =>
        !body.Instructions.Any(instruction => Answered(instruction) is not null);

    private sealed record LoweredBody(CilMethodBody Source, CilMethodBody Body, string Cases);
}
