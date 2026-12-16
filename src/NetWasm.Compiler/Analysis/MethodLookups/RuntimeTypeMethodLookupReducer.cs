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

// Mediator: typeof(X).GetMethod(name, flags, null, new[] { typeof(A), typeof(B).MakeByRefType(), ... }, null) whose
// name, flags and parameter types are constants is answered when compiling: the call becomes X's MethodInfo, or null.
// Type.GetProperty (a name, with flags, a return type and index parameter types when given) and Type.GetField (a name,
// with flags when given) on typeof(X) are answered the same way, where their arguments are constants. A field is the
// most derived one of that name the flags find. A property is found as desktop's binder finds it: the one signature
// the visible properties of that name share, or the one whose index parameters are exactly the types given (an
// indexer). A PropertyInfo is the descriptor of the property's accessor (an ldtoken of it) asked for its property, as
// an expression tree's property access gets it; a FieldInfo is an ldtoken of the field.
//
// Only a receiver the code names, typeof(X), is answered, and the answer is that one member. A Type that arrives any
// other way (an argument, a field, another call, or an object's GetType()) is not: looking members up by name on any
// Type is reflection NetWasm does not support (the trimmer warns about it on an unannotated Type), and the call keeps
// its run-time path, which throws PlatformNotSupportedException.
//
// The answer is .NET's: exact parameter types are the most specific a binder can match, so a declaring class's exact
// method wins over any overload that only accepts them, and a derived class's declaration hides its base class's. A
// private method, or a static one, counts only on X itself, as a lookup on a derived type does not find it. The answer
// is the member's descriptor, as an ldtoken of it gives it, so only the members a lookup answers get one.
//
// A call is declined, and keeps its run-time path, when its arguments are not those constants, when its flags ask for
// anything but DeclaredOnly, Instance, Static, Public and NonPublic, when X or one of its base types is a generic
// definition (typeof(List<>)), whose members have no types to answer with, or when X has a method of that name and
// parameter count that would leave the binder a choice this does not make: a generic method, or another overload
// where no exact method is found first; for a property, visible properties of that name that differ in signature
// where no exact index parameter match is found (desktop throws AmbiguousMatchException or binds by assignability
// there).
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
    MethodInstanceModel associatedPropertyGetter) : IReachableProgramReducer
{
    private const int DefaultLookup = Instance | Static | Public;

    private const int DeclaredOnly = 2;
    private const int Instance = 4;
    private const int Static = 8;
    private const int Public = 16;
    private const int NonPublic = 32;
    private const int SupportedFlags = DeclaredOnly | Instance | Static | Public | NonPublic;

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName))
        {
            if (Lower(method.Body) is { } lowered)
            {
                result.Add(method.Method.CanonicalName, lowered);
            }
        }
        return result.ToImmutable();
    }

    // The body with each answered lookup's constant arguments gone and its call replaced by the answer; null for a body
    // with none.
    private CilMethodBody? Lower(CilMethodBody body)
    {
        var sites = body.Instructions
            .Select((instruction, index) => (Instruction: instruction, Index: index,
                Method: instruction.Operation is CilOperation.CallVirtual or CilOperation.Call ? calls.Resolve(instruction) : null))
            .Where(site => site.Method is { } method && MethodLookupApis.IsLookup(method))
            .ToArray();
        if (sites.Length == 0)
        {
            return null;
        }
        var producers = new StackSlotProducers(body, stacks.Validate(graphs.Build(body)).InstructionEntryStacks);
        var replacements = ImmutableDictionary.CreateBuilder<int, AttributeCilFragment>();
        foreach (var (call, index, getMethod) in sites)
        {
            var (kind, arguments) = MethodLookupApis.Describe(getMethod!)!.Value;
            if (!producers.Stacks.TryGetValue(call.Offset, out var stack) ||
                ReadLookup(producers, index, stack.Length - arguments.Length, kind, arguments) is not ({ } lookup, var first) ||
                producers.Find(index, stack.Length - arguments.Length - 1) is not { } receiver ||
                producers.Body.Instructions[receiver] is not
                {
                    Operation: CilOperation.MaterializeType, Operand: CilOperand.TypeIdentity { Value: var type },
                } ||
                type.ContainsGenericParameters || Chain(type).Any(IsOpenDefinition) ||
                Resolve(type, lookup) is not (var entry, false))
            {
                continue;
            }
            // The constant arguments go; the receiver's Type object stays on the stack, and the answer pops it.
            for (var producer = first; producer < index; producer++)
            {
                replacements.Add(body.Instructions[producer].Offset,
                    new([new(0, 1, CilOperation.Nop, new CilOperand.None())], [], 0));
            }
            replacements.Add(call.Offset, Answer(entry));
        }
        return replacements.Count == 0 ? null : bodies.Rewrite(body, replacements.ToImmutable());
    }

    // The call's constant arguments, as C# compiles them: ldstr name; ldc.i4 flags; ldnull for a binder; a return type
    // (ldnull, or typeof(T)); the Type[] built in place (ldc.i4 n; newarr Type; then for each element dup; ldc.i4 i;
    // typeof(T) [.MakeByRefType()]; stelem.ref), or Type.EmptyTypes or Array.Empty<Type>(); ldnull for modifiers. They
    // must follow one another, with nothing branching into them, from the name to the call.
    private (Lookup?, int) ReadLookup(
        StackSlotProducers producers, int call, int slot, LookupKind kind, ImmutableArray<LookupArgument> arguments)
    {
        var instructions = producers.Body.Instructions;
        // The name is the sequence's entry, which the producers found; the other arguments may not be entered.
        if (producers.Find(call, slot) is not { } first ||
            instructions[first] is not { Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: var name } })
        {
            return (null, 0);
        }
        var position = first + 1;
        var flags = DefaultLookup;
        CliTypeIdentity? returnType = null;
        var parameters = ImmutableArray<CliTypeIdentity>.Empty;
        foreach (var argument in arguments.Skip(1))
        {
            var next = Next();
            switch (argument)
            {
                case LookupArgument.Flags when next is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 value } &&
                    (value.Value & ~SupportedFlags) == 0:
                    flags = value.Value;
                    break;
                case LookupArgument.Null when next is { Operation: CilOperation.LoadNull }:
                    break;
                case LookupArgument.ReturnType when next is { Operation: CilOperation.LoadNull }:
                    break;
                // typeof(T): its type token, then the materialization that follows it.
                case LookupArgument.ReturnType when next is { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity token }:
                    position++;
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
        return position == call ? (new Lookup(kind, name, flags, parameters, returnType), first) : (null, 0);

        // Nothing branches into the arguments: the producers found the name across them.
        CilInstruction? Peek() => position < call ? instructions[position] : null;

        CilInstruction? Next() => Peek() is { } instruction ? instructions[position++] : null;

        // The array, whose first instruction is read: its element types, or none for Type.EmptyTypes or Array.Empty<Type>(),
        // as a call or inlined to its EmptyArray<T>.Value, of the core library that declares Type (whose only Empty<T>
        // is Array's). A program must answer the same at every optimization level, and only some inline that call.
        ImmutableArray<CliTypeIdentity>? ReadTypes(CilInstruction? start)
        {
            if (start is { Operation: CilOperation.Call })
            {
                return calls.Resolve(start) is { Definition.Name: "Empty", MethodArguments.Length: 1 } empty &&
                    empty.Definition.Key.Assembly == associatedPropertyGetter.Definition.Key.Assembly
                    ? ImmutableArray<CliTypeIdentity>.Empty
                    : null;
            }
            if (start is { Operation: CilOperation.LoadStaticField, Operand: var operand })
            {
                var field = operand is CilOperand.FieldInstance instance
                    ? instance.Value.Definition
                    : fields.GetField(((CilOperand.Entity)operand).Key);
                return field.Key.Assembly == associatedPropertyGetter.Definition.Key.Assembly &&
                    (field.Name == "EmptyTypes" ||
                        field.Name == "Value" && symbols.Format(field.DeclaringType).EndsWith("EmptyArray`1", StringComparison.Ordinal))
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

    // What the lookup answers on a Type of exactly this type, and whether the binder would have a choice there instead.
    private (Entry?, bool) Resolve(CliTypeIdentity type, Lookup lookup) => lookup.Kind switch
    {
        LookupKind.Field => ResolveField(type, lookup),
        LookupKind.Property => ResolveProperty(type, lookup),
        _ => ResolveMethod(type, lookup),
    };

    private (Entry?, bool) ResolveMethod(CliTypeIdentity runtimeType, Lookup lookup)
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
            var declaration = Declare(type, lookup);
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
    private (Entry?, bool) ResolveField(CliTypeIdentity runtimeType, Lookup lookup)
    {
        foreach (var type in Chain(runtimeType))
        {
            if (DeclareFields(type, lookup).FirstOrDefault(member => !member.OwnTypeOnly || type.Equals(runtimeType)) is { } found)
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
    private (Entry?, bool) ResolveProperty(CliTypeIdentity runtimeType, Lookup lookup)
    {
        var visible = new List<Entry>();
        foreach (var type in Chain(runtimeType))
        {
            visible.AddRange(DeclareProperties(type, lookup).Where(member => !member.OwnTypeOnly || type.Equals(runtimeType)));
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
            return parameter.Shape == argument.Shape && Accepts((parameter.ElementType!, argument.ElementType!));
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

    // The answer: the receiver's Type object goes, then the member's descriptor, or null.
    private AttributeCilFragment Answer(Entry? entry)
    {
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        instructions.Add(new(0, 1, CilOperation.Pop, new CilOperand.None()));
        if (entry is null)
        {
            instructions.Add(new(1, 2, CilOperation.LoadNull, new CilOperand.None()));
        }
        else
        {
            EmitMember(instructions, entry);
        }
        return new(instructions.ToImmutable(), [], 2);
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

    private sealed record Lookup(
        LookupKind Kind, string Name, int Flags, ImmutableArray<CliTypeIdentity> Parameters, CliTypeIdentity? ReturnType);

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
        public static Entry Of(CliTypeIdentity type, MethodInstanceModel method, bool ownTypeOnly) =>
            new(type, method, null, ownTypeOnly, method.Signature.ReturnSignatureType, []);

        public static Entry Of(CliTypeIdentity type, MethodInstanceModel accessor, bool ownTypeOnly,
            CliTypeIdentity propertyType, ImmutableArray<CliTypeIdentity> index) =>
            new(type, accessor, null, ownTypeOnly, propertyType, index) { IsProperty = true };

        public static Entry Of(CliTypeIdentity type, FieldInstanceModel field, bool ownTypeOnly) =>
            new(type, null, field, ownTypeOnly, field.FieldType, []);

        public bool IsProperty { get; init; }
    }
}
