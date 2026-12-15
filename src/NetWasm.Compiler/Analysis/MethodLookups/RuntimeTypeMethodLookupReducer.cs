// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// Mediator: t.GetMethod(name, flags, null, new[] { typeof(A), typeof(B).MakeByRefType(), ... }, null) whose name, flags
// and parameter types are constants is answered from the types whose Type objects can reach t, and only those. It is
// how a library asks which class declares the override of a virtual method its object runs (Jint's ObjectInstance
// asks it of every class of object it creates).
//
// Type.GetProperty (a name, with flags, a return type and index parameter types when given) and Type.GetField (a name,
// with flags when given) are answered the same way, where their arguments but the Type are constants. A field is the
// most derived one of that name the flags find. A property is found as desktop's binder finds it: the one signature
// the visible properties of that name share, or the one whose index parameters are exactly the types given (an
// indexer). A PropertyInfo is the descriptor of the property's accessor (an ldtoken of it) asked for its property, as
// an expression tree's property access gets it; a FieldInfo is an ldtoken of the field.
//
// What a lookup costs follows the types it is used on. The receiver t is read where the method makes it:
// - typeof(X), or a GetType() whose object's exact type is known (ExactObjectTypeRewriter), names one type. The call is
//   answered when compiling: it becomes X's member (its MethodInfo, PropertyInfo or FieldInfo) or null, with no walk.
// - x.GetType() makes the Type of one of the program's allocated types that x's static type admits, as
//   SoleAllocatedTypeProgramReducer reads it. Only those types are cases: the call becomes a walk up t's base types that
//   compares each with the classes among them that declare a matching member (by their static Type objects, as typeof
//   gives them) and answers the first one's member, or null. Where the static type admits one allocated type, that
//   type is named and answered directly.
// - A local the method stores once, with one of those, is read through.
// Any other receiver (a Type passed in as an argument, read from a field or returned by a call) is not answered: the
// compiler does not follow Type objects across methods, so every type in the program could reach it, and the call
// keeps its run-time path, which throws PlatformNotSupportedException.
//
// The answer is .NET's: exact parameter types are the most specific a binder can match, so a declaring class's exact
// method wins over any overload that only accepts them, and a derived class's declaration hides its base class's. A
// private method, or a static one, counts only on t itself, as a lookup on a derived type does not find it. The
// answer is the member's descriptor, as an ldtoken of it gives it, so only the members a lookup answers get one.
//
// A call is declined, and keeps its run-time path, when its arguments are not those constants, when its flags ask
// for anything but DeclaredOnly, Instance, Static, Public and NonPublic, or when a class the receiver can be has a
// method of that name and parameter count that would leave the binder a choice this does not make: a generic method,
// or another overload where no exact method is found first; for a property, visible properties of that name that
// differ in signature where no exact index parameter match is found (desktop throws AmbiguousMatchException or binds
// by assignability there). In a walk, only the types with such a choice throw; a named type with one is not answered.
//
// The program's allocated types grow as the answers reach new code, so each round lowers a call again from the
// method's own body; a body whose cases are unchanged is left as it is, which ends the reduction.
internal sealed class RuntimeTypeMethodLookupReducer(
    ICalledMethodResolver calls,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IBaseTypeResolver baseTypes,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols,
    IAttributeQueryBodyRewriter bodies,
    IFieldRepository fields,
    IMetadataPropertyAccessorResolver propertyAccessors,
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys,
    MethodInstanceModel associatedPropertyGetter,
    MethodInstanceModel baseTypeGetter,
    MethodInstanceModel nullReferenceConstructor,
    MethodInstanceModel notSupportedConstructor) : IReachableProgramReducer
{
    private const int DefaultLookup = Instance | Static | Public;

    private const int DeclaredOnly = 2;
    private const int Instance = 4;
    private const int Static = 8;
    private const int Public = 16;
    private const int NonPublic = 32;
    private const int SupportedFlags = DeclaredOnly | Instance | Static | Public | NonPublic;

    // What each round lowered, by method, for the next round; an entry holds only while the program carries its rewrite.
    private readonly Dictionary<string, LoweredBody> _lowered = new(StringComparer.Ordinal);

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        // The types an object's GetType() can answer: the program's allocated types, boxed value types among them, and
        // the types GetUninitializedObject creates.
        var allocated = new AssignableCandidateIndex<CliTypeIdentity>(
            program.AllocatedTypes.Concat(program.UninitializedObjectTypes)
                .Distinct()
                .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)
                .ToArray(),
            type => type, relationshipKeys);
        var declarations = new Declarations();
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName))
        {
            var name = method.Method.CanonicalName;
            var previous = _lowered.GetValueOrDefault(name) is { } lowered && Carries(method.Body, lowered) ? lowered : null;
            var source = previous?.Source ?? method.Body;
            if (Lower(method.Method, source, allocated, declarations) is not { } next ||
                previous is not null && previous.Cases.SequenceEqual(next.Cases))
            {
                continue;
            }
            _lowered[name] = next;
            result.Add(name, next.Body);
        }
        return result.ToImmutable();
    }

    private LoweredBody? Lower(
        MethodInstanceModel method,
        CilMethodBody body,
        AssignableCandidateIndex<CliTypeIdentity> allocated,
        Declarations declarations)
    {
        var sites = body.Instructions
            .Select((instruction, index) => (Instruction: instruction, Index: index))
            .Where(site => site.Instruction.Operation is CilOperation.CallVirtual or CilOperation.Call &&
                calls.Resolve(site.Instruction) is { } method && IsGetMethod(method))
            .ToArray();
        if (sites.Length == 0)
        {
            return null;
        }
        var producers = new StackSlotProducers(body, stacks.Validate(graphs.Build(body)).InstructionEntryStacks);
        var replacements = ImmutableDictionary.CreateBuilder<int, AttributeCilFragment>();
        var cases = ImmutableArray.CreateBuilder<string>();
        var answered = ImmutableHashSet.CreateBuilder<int>();
        var nextLocal = body.Locals.Length;
        foreach (var (call, index) in sites)
        {
            var getMethod = calls.Resolve(call)!;
            var (kind, arguments) = MethodLookupApis.Describe(getMethod)!.Value;
            if (ReadLookup(producers, index, kind, arguments) is not ({ } lookup, var first))
            {
                continue;
            }
            if (ReceiverOf(method, producers, index, arguments.Length, allocated) is not { } receiver)
            {
                continue;
            }
            AttributeCilFragment fragment;
            string answer;
            if (receiver.Named is { } named)
            {
                // One type: its member, or null, now; a type the binder would have a choice for keeps the call.
                if (Unanswerable(named, lookup))
                {
                    continue;
                }
                var (entry, declined) = Resolve(named, lookup, declarations);
                if (declined)
                {
                    continue;
                }
                fragment = Direct(entry, receiver.MayBeNull, getMethod, nextLocal);
                answer = $"={named.CanonicalName}:{entry?.Name}";
            }
            else
            {
                var (entries, unanswered) = Entries(lookup, receiver.Candidates, declarations);
                // A shared array's Type object is its element's array type, which no static Type object compares equal to.
                if (unanswered.Any(type => type.Shape is CliTypeShape.SzArray or CliTypeShape.Array))
                {
                    continue;
                }
                fragment = Walk(lookup, entries, unanswered, getMethod, nextLocal);
                answer = $"{string.Join(",", entries.Select(entry => entry.Name))}" +
                    $"|{string.Join(",", unanswered.Select(type => type.CanonicalName))}";
            }
            // The constant arguments go; the receiver stays on the stack for the answer.
            for (var producer = first; producer < index; producer++)
            {
                replacements.Add(body.Instructions[producer].Offset,
                    new([new(0, 1, CilOperation.Nop, new CilOperand.None())], [], 0));
            }
            replacements.Add(call.Offset, fragment);
            nextLocal += fragment.LocalTypes.Length;
            cases.Add($"{call.Offset}:{answer}");
            answered.Add(call.SourceOffset);
        }
        return replacements.Count == 0
            ? null
            : new(body, bodies.Rewrite(body, replacements.ToImmutable()), cases.ToImmutable(), answered.ToImmutable());
    }

    private static bool IsGetMethod(MethodInstanceModel method) => MethodLookupApis.IsLookup(method);

    // The call's constant arguments, as C# compiles them: ldstr name; ldc.i4 flags; ldnull for a binder; a return type
    // (ldnull, or typeof(T)); the Type[] built in place (ldc.i4 n; newarr Type; then for each element dup; ldc.i4 i;
    // typeof(T) [.MakeByRefType()]; stelem.ref), or Type.EmptyTypes; ldnull for modifiers. They must follow one another,
    // with nothing branching into them, from the name to the call.
    private (Lookup?, int) ReadLookup(
        StackSlotProducers producers, int call, LookupKind kind, ImmutableArray<LookupArgument> arguments)
    {
        var instructions = producers.Body.Instructions;
        if (!producers.Stacks.TryGetValue(instructions[call].Offset, out var stack) ||
            producers.Find(call, stack.Length - arguments.Length) is not { } first)
        {
            return (null, 0);
        }
        var position = first;
        string? name = null;
        var flags = DefaultLookup;
        CliTypeIdentity? returnType = null;
        var parameters = ImmutableArray<CliTypeIdentity>.Empty;
        foreach (var argument in arguments)
        {
            // The first argument is the sequence's entry, which the producers found; the others may not be entered.
            var next = argument == LookupArgument.Name ? instructions[position++] : Next();
            switch (argument)
            {
                case LookupArgument.Name when next is { Operation: CilOperation.LoadString, Operand: CilOperand.UserString text }:
                    name = text.Value;
                    break;
                case LookupArgument.Flags when next is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 value } &&
                    (value.Value & ~SupportedFlags) == 0:
                    flags = value.Value;
                    break;
                case LookupArgument.Null when next is { Operation: CilOperation.LoadNull }:
                    break;
                case LookupArgument.ReturnType when next is { Operation: CilOperation.LoadNull }:
                    break;
                case LookupArgument.ReturnType when next is { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity token } &&
                    Next() is { Operation: CilOperation.MaterializeType }:
                    returnType = token.Value;
                    break;
                case LookupArgument.Types:
                    if (ReadTypes(next) is not { } types)
                    {
                        return (null, 0);
                    }
                    parameters = types;
                    break;
                default:
                    return (null, 0);
            }
        }
        if (name is null || position != call)
        {
            return (null, 0);
        }
        return (new Lookup(kind, name, flags, parameters, returnType), first);

        CilInstruction? Peek() => position < call && !producers.Enters(position) ? instructions[position] : null;

        CilInstruction? Next() => Peek() is { } instruction ? instructions[position++] : null;

        // The array, whose first instruction is read: its element types, or none for Type.EmptyTypes or Array.Empty<Type>().
        ImmutableArray<CliTypeIdentity>? ReadTypes(CilInstruction? start)
        {
            // Type.EmptyTypes, or Array.Empty<Type>() inlined to its EmptyArray<T>.Value, of the core library that declares
            // Type.
            if (start is { Operation: CilOperation.LoadStaticField } load &&
                load.Operand switch
                {
                    CilOperand.Entity entity => fields.GetField(entity.Key),
                    CilOperand.FieldInstance instance => instance.Value.Definition,
                    _ => null,
                } is { } field)
            {
                return field.IsStatic && field.Key.Assembly == baseTypeGetter.Definition.Key.Assembly &&
                    (field.Name == "EmptyTypes" ||
                        field.Name == "Value" && symbols.Format(field.DeclaringType).EndsWith("EmptyArray`1", StringComparison.Ordinal))
                    ? ImmutableArray<CliTypeIdentity>.Empty
                    : null;
            }
            if (start is { Operation: CilOperation.Call } empty)
            {
                return calls.Resolve(empty) is { Definition.Name: "Empty", MethodArguments: [{ FullName: "System.Type" }] } made &&
                    symbols.Format(made.Definition.DeclaringType) == "System.Array"
                    ? ImmutableArray<CliTypeIdentity>.Empty
                    : null;
            }
            if (start is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 count } || count.Value < 0 ||
                Next() is not { Operation: CilOperation.NewArray })
            {
                return null;
            }
            var elements = ImmutableArray.CreateBuilder<CliTypeIdentity>(count.Value);
            for (var element = 0; element < count.Value; element++)
            {
                if (Next() is not { Operation: CilOperation.Duplicate } ||
                    Next() is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 at } || at.Value != element ||
                    Next() is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity token } ||
                    Next() is not { Operation: CilOperation.MaterializeType })
                {
                    return null;
                }
                var type = token.Value;
                if (Peek() is { Operation: CilOperation.CallVirtual or CilOperation.Call } byRef &&
                    calls.Resolve(byRef) is { Definition.Name: "MakeByRefType" } made &&
                    symbols.Format(made.Definition.DeclaringType) == "System.Type")
                {
                    position++;
                    type = CliTypeIdentity.ManagedByReference(type);
                }
                if (Next() is not { Operation: CilOperation.StoreArrayElementReference })
                {
                    return null;
                }
                elements.Add(type);
            }
            return elements.MoveToImmutable();
        }
    }

    // The classes among the receiver's candidates whose member a lookup can answer, each with that member, and the
    // candidates for which the binder would have a choice this does not make.
    private (ImmutableArray<Entry> Entries, ImmutableArray<CliTypeIdentity> Unanswered) Entries(
        Lookup lookup,
        ImmutableArray<CliTypeIdentity> candidates,
        Declarations declarations)
    {
        var entries = new Dictionary<CliTypeIdentity, Entry>();
        var unanswered = new List<CliTypeIdentity>();
        foreach (var candidate in candidates)
        {
            if (Unanswerable(candidate, lookup))
            {
                continue;
            }
            var (entry, declined) = Resolve(candidate, lookup, declarations);
            if (declined)
            {
                unanswered.Add(candidate);
            }
            else if (entry is not null)
            {
                entries.TryAdd(entry.Type, entry);
            }
        }
        return ([.. entries.Values.OrderBy(entry => entry.Type.CanonicalName, StringComparer.Ordinal)],
            [.. unanswered.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)]);
    }

    // A type whose members have no types to answer with: one with generic parameters left, or, for a property or a
    // field, one with a generic definition among its base types.
    private bool Unanswerable(CliTypeIdentity type, Lookup lookup) =>
        type.ContainsGenericParameters || lookup.Kind != LookupKind.Method && Chain(type).Any(IsOpenDefinition);

    // What the lookup answers on a Type of exactly this type, and whether the binder would have a choice there instead.
    private (Entry?, bool) Resolve(CliTypeIdentity type, Lookup lookup, Declarations declarations) => lookup.Kind switch
    {
        LookupKind.Field => ResolveField(type, lookup, declarations),
        LookupKind.Property => ResolveProperty(type, lookup, declarations),
        _ => ResolveMethod(type, lookup, declarations),
    };

    // The types whose Type objects can be the call's receiver, where the method shows them: one type it names, or the
    // allocated types the static type of an object asked for its type admits. Null for a receiver it does not show.
    private Receiver? ReceiverOf(
        MethodInstanceModel method,
        StackSlotProducers producers,
        int call,
        int argumentCount,
        AssignableCandidateIndex<CliTypeIdentity> allocated)
    {
        var instructions = producers.Body.Instructions;
        if (!producers.Stacks.TryGetValue(instructions[call].Offset, out var stack) ||
            producers.Find(call, stack.Length - argumentCount - 1) is not { } producer)
        {
            return null;
        }
        var mayBeNull = false;
        // A local stored once, whose address is not taken, holds that store's value or its default, null.
        if (instructions[producer] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } })
        {
            var stores = instructions
                .Select((instruction, index) => (Instruction: instruction, Index: index))
                .Where(site => site.Instruction is
                {
                    Operation: CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var target },
                } && target == local)
                .ToArray();
            if (stores is not [{ Instruction.Operation: CilOperation.StoreLocal, Index: var store }] ||
                producers.FindTop(store) is not { } stored ||
                instructions[stored].Operation == CilOperation.LoadLocal)
            {
                return null;
            }
            producer = stored;
            mayBeNull = true;
        }
        switch (instructions[producer])
        {
            case { Operation: CilOperation.MaterializeType } when producer > 0 && !producers.Enters(producer) &&
                instructions[producer - 1] is { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity token }:
                return Named(token.Value);
            case { Operation: CilOperation.GetObjectType, Operand: CilOperand.ExactType exact }
                when !SharedArrayShapes.IsShared(exact.Value):
                return Named(exact.Value);
            // A constrained GetType: of a value type, that type; of Nullable<T>, T's or a throw, which is left alone.
            case { Operation: CilOperation.GetObjectType, Operand: CilOperand.TypeIdentity constrained }:
                return Closed(constrained.Value) switch
                {
                    { Shape: CliTypeShape.GenericInstantiation, ElementType.FullName: "System.Nullable`1" } => null,
                    { IsValueType: true } valueType => Named(valueType),
                    var reference => Admitted(reference),
                };
            case { Operation: CilOperation.GetObjectType, Operand: CilOperand.None }:
                return producers.FindTop(producer) is { } value && StaticType(method, producers.Body, instructions[value]) is { } type
                    ? Admitted(type)
                    : null;
            default:
                return null;
        }

        Receiver? Named(CliTypeIdentity type) => Closed(type) is { ContainsGenericParameters: false } closed
            ? new(closed, [], mayBeNull)
            : null;

        // The allocated types the static type admits; one alone is named, as SoleAllocatedTypeProgramReducer names it.
        Receiver? Admitted(CliTypeIdentity type)
        {
            type = Closed(type);
            if (type.ContainsGenericParameters || type.Shape == CliTypeShape.ManagedByReference)
            {
                return null;
            }
            ImmutableArray<CliTypeIdentity> admitted = [.. allocated.Candidates(type)
                .Where(candidate => relationships.Classify(candidate, type).IsAssignmentCompatible)];
            return admitted is [var sole] && !SharedArrayShapes.IsShared(sole)
                ? Named(sole)
                : new(null, admitted, mayBeNull);
        }

        // The type with the method instance's type arguments for its type's and its own generic parameters.
        CliTypeIdentity Closed(CliTypeIdentity type) => type.ContainsGenericParameters
            ? type.Substitute(method.DeclaringType.Shape == CliTypeShape.GenericInstantiation ? method.DeclaringType.TypeArguments : [],
                method.MethodArguments)
            : type;
    }

    // The static type of the value an instruction pushes: `this` or an argument, a local, a field, a cast's type or a
    // call's return type. Null for any other.
    private CliTypeIdentity? StaticType(MethodInstanceModel method, CilMethodBody body, CilInstruction value)
    {
        switch (value)
        {
            case { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } }:
                if (!method.Definition.IsStatic)
                {
                    if (argument == 0)
                    {
                        return method.DeclaringType;
                    }
                    argument--;
                }
                return method.Signature.ParameterSignatureTypes[argument];
            case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                when (uint)local < (uint)body.LocalSignatureTypes.Length:
                return body.LocalSignatureTypes[local];
            case { Operation: CilOperation.CastClass, Operand: CilOperand.TypeIdentity cast }:
                return cast.Value;
            case { Operation: CilOperation.LoadField or CilOperation.LoadStaticField, Operand: CilOperand.Entity entity }:
                return fields.GetField(entity.Key).SignatureType;
            case { Operation: CilOperation.Call or CilOperation.CallVirtual } when calls.Resolve(value) is { } called:
                return called.Signature.ReturnSignatureType;
            default:
                return null;
        }
    }

    private (Entry?, bool) ResolveMethod(CliTypeIdentity runtimeType, Lookup lookup, Declarations declarations)
    {
        // An array's runtime-provided Get, Set and Address, whose indices are ints, are methods no class lists.
        if (runtimeType.Shape is CliTypeShape.Array or CliTypeShape.SzArray &&
            lookup.Name is "Get" or "Set" or "Address" &&
            lookup.Parameters.Take(lookup.Name == "Set" ? lookup.Parameters.Length - 1 : lookup.Parameters.Length)
                .All(parameter => parameter.CanonicalName == "primitive:i4"))
        {
            return (null, true);
        }
        var overloaded = false;
        foreach (var type in Chain(runtimeType))
        {
            if (!declarations.Methods.TryGetValue((type, lookup.Key), out var declaration))
            {
                declarations.Methods.Add((type, lookup.Key), declaration = Declare(type, lookup));
            }
            if (declaration.Generic)
            {
                return (null, true);
            }
            overloaded |= declaration.Overloaded;
            if (declaration.Method is { } method && (!declaration.OwnTypeOnly || type.Equals(runtimeType)))
            {
                return (Entry.Of(type, method, declaration.OwnTypeOnly), false);
            }
            if ((lookup.Flags & DeclaredOnly) != 0)
            {
                break;
            }
        }
        return (null, overloaded);
    }

    // The most derived field of that name the flags find; a private or static one only on the type itself.
    private (Entry?, bool) ResolveField(CliTypeIdentity runtimeType, Lookup lookup, Declarations declarations)
    {
        foreach (var type in Chain(runtimeType))
        {
            if (!declarations.Members.TryGetValue((type, lookup.Key), out var members))
            {
                declarations.Members.Add((type, lookup.Key), members = DeclareFields(type, lookup));
            }
            if (members.FirstOrDefault(member => !member.OwnTypeOnly || type.Equals(runtimeType)) is { } found)
            {
                return (found, false);
            }
            if ((lookup.Flags & DeclaredOnly) != 0)
            {
                break;
            }
        }
        return (null, false);
    }

    // The properties of that name the flags find, as desktop's binder picks among them. Without index parameter types
    // the properties must share one signature (the most derived hides the others), or the lookup is declined: desktop
    // throws AmbiguousMatchException for them, or binds by assignability when a return type is given. With index
    // parameter types the property whose index parameters are exactly those (and whose type is the return type, if
    // given) wins, as the most specific match; where there is none, a property that merely accepts the types leaves the
    // binder a choice, and the lookup is declined.
    private (Entry?, bool) ResolveProperty(CliTypeIdentity runtimeType, Lookup lookup, Declarations declarations)
    {
        var visible = new List<Entry>();
        foreach (var type in Chain(runtimeType))
        {
            if (!declarations.Members.TryGetValue((type, lookup.Key), out var members))
            {
                declarations.Members.Add((type, lookup.Key), members = DeclareProperties(type, lookup));
            }
            visible.AddRange(members.Where(member => !member.OwnTypeOnly || type.Equals(runtimeType)));
            if ((lookup.Flags & DeclaredOnly) != 0)
            {
                break;
            }
        }
        if (visible.Count == 0)
        {
            return (null, false);
        }
        if (lookup.Parameters.IsEmpty)
        {
            var first = visible[0];
            if (visible.Any(member => !member.MemberType.Equals(first.MemberType) ||
                !member.Index.SequenceEqual(first.Index)))
            {
                return (null, true);
            }
            return lookup.ReturnType is { } required && !required.Equals(first.MemberType) ? (null, false) : (first, false);
        }
        var exact = visible.FirstOrDefault(member => member.Index.SequenceEqual(lookup.Parameters) &&
            (lookup.ReturnType is null || lookup.ReturnType.Equals(member.MemberType)));
        if (exact is not null)
        {
            return (exact, false);
        }
        return (null, visible.Any(member => member.Index.Length == lookup.Parameters.Length &&
            member.Index.Zip(lookup.Parameters).All(Accepts) &&
            (lookup.ReturnType is null || Accepts((member.MemberType, lookup.ReturnType)))));
    }

    // The receiver's type, then its base types, the ones a lookup walks.
    private IEnumerable<CliTypeIdentity> Chain(CliTypeIdentity runtimeType)
    {
        for (CliTypeIdentity? type = runtimeType; type is not null; type = baseTypes.Resolve(type))
        {
            if (type.Shape is CliTypeShape.Primitive or CliTypeShape.Named or CliTypeShape.GenericInstantiation)
            {
                yield return type;
            }
        }
    }

    // Whether the type is a generic definition no type arguments instantiate, whose members have no types to answer with.
    private bool IsOpenDefinition(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.Named && typeDefinitions.ResolveTypeIdentity(type).GenericArity != 0;

    // The fields a class declares of the lookup's name, that its flags find.
    private ImmutableArray<Entry> DeclareFields(CliTypeIdentity type, Lookup lookup)
    {
        var found = ImmutableArray.CreateBuilder<Entry>();
        foreach (var definition in typeDefinitions.ResolveTypeIdentity(type).Fields.Select(fields.GetField))
        {
            if (definition.Name != lookup.Name ||
                (lookup.Flags & (definition.IsStatic ? Static : Instance)) == 0 ||
                (lookup.Flags & (definition.IsPublic ? Public : NonPublic)) == 0)
            {
                continue;
            }
            var field = new FieldInstanceModel(definition, type,
                definition.SignatureType.Substitute(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : []));
            found.Add(Entry.Of(type, field, definition.IsPrivate || definition.IsStatic));
        }
        return found.ToImmutable();
    }

    // The properties a class declares of the lookup's name, that its flags find, each by its first accessor: a
    // property is public when an accessor is, and static as its accessors are.
    private ImmutableArray<Entry> DeclareProperties(CliTypeIdentity type, Lookup lookup)
    {
        var found = ImmutableArray.CreateBuilder<Entry>();
        var seen = new HashSet<EntityKey>();
        foreach (var definition in typeDefinitions.ResolveTypeIdentity(type).Methods.Select(methods.GetMethod))
        {
            if (definition.Name != $"get_{lookup.Name}" && definition.Name != $"set_{lookup.Name}")
            {
                continue;
            }
            var accessor = methodInstances.ResolveMethodInstance(
                definition.Key.Assembly,
                definition.Key.MetadataToken,
                symbols.Format(definition),
                0,
                new CliGenericContext(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [], []));
            if (propertyAccessors.Resolve(accessor) is not { } property || property.Definition.Name != lookup.Name ||
                !seen.Add(property.Definition.Key))
            {
                continue;
            }
            var accessors = new[] { property.Getter, property.Setter }.OfType<MethodInstanceModel>().ToArray();
            var isStatic = accessors[0].Definition.IsStatic;
            if ((lookup.Flags & (isStatic ? Static : Instance)) == 0 ||
                (lookup.Flags & (accessors.Any(candidate => candidate.Definition.IsPublic) ? Public : NonPublic)) == 0)
            {
                continue;
            }
            found.Add(Entry.Of(type, accessors[0], isStatic || accessors.All(candidate => candidate.Definition.IsPrivate),
                property.PropertyType, property.IndexParameterTypes));
        }
        return found.ToImmutable();
    }

    // What one class declares for a lookup: its method of that name, staticness, accessibility and exact parameter
    // types; whether it has another of that name and parameter count; and whether one is generic.
    private Declaration Declare(CliTypeIdentity type, Lookup lookup)
    {
        MethodInstanceModel? found = null;
        var ownTypeOnly = false;
        var overloaded = false;
        var generic = false;
        foreach (var definition in typeDefinitions.ResolveTypeIdentity(type).Methods.Select(methods.GetMethod))
        {
            if (definition.Name != lookup.Name ||
                (lookup.Flags & (definition.IsStatic ? Static : Instance)) == 0 ||
                (lookup.Flags & (definition.IsPublic ? Public : NonPublic)) == 0)
            {
                continue;
            }
            if (definition.GenericArity != 0)
            {
                generic = true;
                continue;
            }
            var method = methodInstances.ResolveMethodInstance(
                definition.Key.Assembly,
                definition.Key.MetadataToken,
                symbols.Format(definition),
                0,
                new CliGenericContext(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [], []));
            if (method.Signature.ParameterSignatureTypes.Length != lookup.Parameters.Length)
            {
                continue;
            }
            if (method.Signature.ParameterSignatureTypes.SequenceEqual(lookup.Parameters))
            {
                found = method;
                ownTypeOnly = definition.IsPrivate || definition.IsStatic;
            }
            else
            {
                overloaded |= method.Signature.ParameterSignatureTypes.Zip(lookup.Parameters).All(Accepts);
            }
        }
        return new(found, ownTypeOnly, overloaded, generic);
    }

    // Whether a binder could pass an argument of the constant type to the parameter: the same type, object, an
    // interface or a base class of it, or a primitive it could widen to. Over-approximated, as a declined lookup only
    // keeps its run-time path.
    private bool Accepts((CliTypeIdentity Parameter, CliTypeIdentity Argument) pair)
    {
        var (parameter, argument) = pair;
        if (parameter.Equals(argument) || parameter.CanonicalName == "primitive:object")
        {
            return true;
        }
        if (parameter.Shape == CliTypeShape.ManagedByReference || argument.Shape == CliTypeShape.ManagedByReference)
        {
            return parameter.Shape == argument.Shape && parameter.ElementType is { } element &&
                argument.ElementType is { } argumentElement && Accepts((element, argumentElement));
        }
        if (parameter.Shape == CliTypeShape.Primitive && argument.Shape == CliTypeShape.Primitive &&
            parameter.IsValueType && argument.IsValueType)
        {
            return true;
        }
        if (parameter.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
            !parameter.IsValueType && typeDefinitions.ResolveTypeIdentity(parameter).IsInterface)
        {
            return true;
        }
        for (var type = baseTypes.Resolve(argument); type is not null; type = baseTypes.Resolve(type))
        {
            if (type.Equals(parameter))
            {
                return true;
            }
        }
        return false;
    }

    // The answer on one named type: the receiver goes (a local's, after its null check), then its member or null.
    private AttributeCilFragment Direct(Entry? entry, bool mayBeNull, MethodInstanceModel getMethod, int firstLocal)
    {
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        if (mayBeNull)
        {
            Emit(CilOperation.StoreLocal, new CilOperand.Index(firstLocal));
            Emit(CilOperation.LoadLocal, new CilOperand.Index(firstLocal));
            var toAnswer = Emit(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0));
            Emit(CilOperation.NewObject, new CilOperand.MethodInstance(nullReferenceConstructor));
            Emit(CilOperation.Throw, new CilOperand.None());
            instructions[toAnswer] = instructions[toAnswer] with { Operand = new CilOperand.BranchTarget(instructions.Count) };
        }
        else
        {
            Emit(CilOperation.Pop, new CilOperand.None());
        }
        if (entry is null)
        {
            Emit(CilOperation.LoadNull, new CilOperand.None());
        }
        else
        {
            EmitMember(instructions, entry);
        }
        return new(instructions.ToImmutable(), mayBeNull ? [getMethod.DeclaringType] : [], 2);

        int Emit(CilOperation operation, CilOperand operand)
        {
            var offset = instructions.Count;
            instructions.Add(new(offset, offset + 1, operation, operand));
            return offset;
        }
    }

    // The member's descriptor: the declaring type's handle selects the member's instantiation, as
    // GetMethodFromHandle(method, type) does; a property's is its accessor's descriptor asked for its property, as an
    // expression tree's property access reads it.
    private void EmitMember(ImmutableArray<CilInstruction>.Builder instructions, Entry entry)
    {
        if (entry.Field is { } field)
        {
            Emit(CilOperation.LoadFieldToken, new CilOperand.FieldInstance(field));
            Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(entry.Type));
            Emit(CilOperation.MaterializeField, new CilOperand.Index(2));
            return;
        }
        Emit(CilOperation.LoadMethodToken, new CilOperand.MethodInstance(entry.Method!));
        Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(entry.Type));
        Emit(CilOperation.MaterializeMethod, new CilOperand.Index(2));
        if (entry.IsProperty)
        {
            Emit(CilOperation.CallVirtual, new CilOperand.MethodInstance(associatedPropertyGetter));
        }

        void Emit(CilOperation operation, CilOperand operand) =>
            instructions.Add(new(instructions.Count, instructions.Count + 1, operation, operand));
    }

    // The receiver to a local; a null one throws as the call would. Then, from the receiver up its base types, the
    // first class among the entries answers its method; past the last base type (or the receiver alone, for
    // DeclaredOnly) the answer is null.
    private AttributeCilFragment Walk(
        Lookup lookup,
        ImmutableArray<Entry> entries,
        ImmutableArray<CliTypeIdentity> unanswered,
        MethodInstanceModel getMethod,
        int firstLocal)
    {
        var receiver = firstLocal;
        var current = firstLocal + 1;
        var result = firstLocal + 2;
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        Emit(CilOperation.StoreLocal, new CilOperand.Index(receiver));
        Emit(CilOperation.LoadLocal, new CilOperand.Index(receiver));
        var toReceiver = Emit(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0));
        Emit(CilOperation.NewObject, new CilOperand.MethodInstance(nullReferenceConstructor));
        Emit(CilOperation.Throw, new CilOperand.None());
        Target(toReceiver);
        // A type the binder would have a choice for throws as the lookup's run-time path does.
        foreach (var unansweredType in unanswered)
        {
            Emit(CilOperation.LoadLocal, new CilOperand.Index(receiver));
            Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(unansweredType));
            Emit(CilOperation.MaterializeType, new CilOperand.TypeIdentity(unansweredType));
            Emit(CilOperation.CompareEqual, new CilOperand.None());
            var toNextType = Emit(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(0));
            Emit(CilOperation.LoadString, new CilOperand.UserString(
                $"Type.{lookup.Api} is not available for this type: its members of that name leave the binder a choice " +
                "that NetWasm does not make when compiling."));
            Emit(CilOperation.NewObject, new CilOperand.MethodInstance(notSupportedConstructor));
            Emit(CilOperation.Throw, new CilOperand.None());
            Target(toNextType);
        }
        Emit(CilOperation.LoadLocal, new CilOperand.Index(receiver));
        Emit(CilOperation.StoreLocal, new CilOperand.Index(current));
        var loop = instructions.Count;
        var toEnd = new List<int>();
        foreach (var entry in entries)
        {
            Emit(CilOperation.LoadLocal, new CilOperand.Index(current));
            Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(entry.Type));
            Emit(CilOperation.MaterializeType, new CilOperand.TypeIdentity(entry.Type));
            Emit(CilOperation.CompareEqual, new CilOperand.None());
            var toNext = Emit(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(0));
            int? toNextOwn = null;
            if (entry.OwnTypeOnly)
            {
                Emit(CilOperation.LoadLocal, new CilOperand.Index(current));
                Emit(CilOperation.LoadLocal, new CilOperand.Index(receiver));
                Emit(CilOperation.CompareEqual, new CilOperand.None());
                toNextOwn = Emit(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(0));
            }
            EmitMember(instructions, entry);
            Emit(CilOperation.StoreLocal, new CilOperand.Index(result));
            toEnd.Add(Emit(CilOperation.Branch, new CilOperand.BranchTarget(0)));
            Target(toNext);
            if (toNextOwn is { } own)
            {
                Target(own);
            }
        }
        if (entries.Length != 0 && (lookup.Flags & DeclaredOnly) == 0)
        {
            Emit(CilOperation.LoadLocal, new CilOperand.Index(current));
            Emit(CilOperation.CallVirtual, new CilOperand.MethodInstance(baseTypeGetter));
            Emit(CilOperation.Duplicate, new CilOperand.None());
            Emit(CilOperation.StoreLocal, new CilOperand.Index(current));
            Emit(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(loop));
        }
        Emit(CilOperation.LoadNull, new CilOperand.None());
        Emit(CilOperation.StoreLocal, new CilOperand.Index(result));
        foreach (var branch in toEnd)
        {
            Target(branch);
        }
        Emit(CilOperation.LoadLocal, new CilOperand.Index(result));
        var type = getMethod.DeclaringType;
        return new(instructions.ToImmutable(), [type, type, getMethod.Signature.ReturnSignatureType], 2);

        int Emit(CilOperation operation, CilOperand operand)
        {
            var offset = instructions.Count;
            instructions.Add(new(offset, offset + 1, operation, operand));
            return offset;
        }

        void Target(int branch) => instructions[branch] =
            instructions[branch] with { Operand = new CilOperand.BranchTarget(instructions.Count) };
    }

    // Whether the body carries the rewrite: none of the lookups the rewrite answered is still a call in it.
    private bool Carries(CilMethodBody body, LoweredBody lowered) => !body.Instructions.Any(instruction =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
        lowered.Answered.Contains(instruction.SourceOffset) &&
        calls.Resolve(instruction) is { } method && IsGetMethod(method));

    private sealed record Lookup(
        LookupKind Kind, string Name, int Flags, ImmutableArray<CliTypeIdentity> Parameters, CliTypeIdentity? ReturnType)
    {
        // What a class declares for the lookup depends on these alone.
        public string Key { get; } =
            $"{Kind}|{Name}|{Flags}|{string.Join(",", Parameters.Select(type => type.CanonicalName))}|{ReturnType?.CanonicalName}";

        public string Api => Kind switch
        {
            LookupKind.Field => "GetField",
            LookupKind.Property => "GetProperty",
            _ => "GetMethod",
        };
    }

    // What a lookup has declared by each class, which depends on the class and the lookup alone.
    private sealed class Declarations
    {
        public Dictionary<(CliTypeIdentity, string), Declaration> Methods { get; } = new();

        public Dictionary<(CliTypeIdentity, string), ImmutableArray<Entry>> Members { get; } = new();
    }

    private sealed record Declaration(MethodInstanceModel? Method, bool OwnTypeOnly, bool Overloaded, bool Generic);

    // The member a class declares that a lookup answers: a method, a field, or a property by its first accessor, with the
    // property's type and index parameter types.
    private sealed record Entry(
        CliTypeIdentity Type,
        MethodInstanceModel? Method,
        FieldInstanceModel? Field,
        bool OwnTypeOnly,
        CliTypeIdentity MemberType,
        ImmutableArray<CliTypeIdentity> Index)
    {
        public string Name => Field?.CanonicalName ?? Method!.CanonicalName;

        public static Entry Of(CliTypeIdentity type, MethodInstanceModel method, bool ownTypeOnly) =>
            new(type, method, null, ownTypeOnly, method.Signature.ReturnSignatureType, []);

        public static Entry Of(CliTypeIdentity type, MethodInstanceModel accessor, bool ownTypeOnly,
            CliTypeIdentity propertyType, ImmutableArray<CliTypeIdentity> index) =>
            new(type, accessor, null, ownTypeOnly, propertyType, index) { IsProperty = true };

        public static Entry Of(CliTypeIdentity type, FieldInstanceModel field, bool ownTypeOnly) =>
            new(type, null, field, ownTypeOnly, field.FieldType, []);

        public bool IsProperty { get; init; }
    }

    // The types whose Type objects can be a lookup's receiver: one named type, or the candidates a walk compares; and
    // whether the receiver is a local's, which may still be null.
    private sealed record Receiver(CliTypeIdentity? Named, ImmutableArray<CliTypeIdentity> Candidates, bool MayBeNull);

    private sealed record LoweredBody(CilMethodBody Source, CilMethodBody Body, ImmutableArray<string> Cases,
        ImmutableHashSet<int> Answered);
}
