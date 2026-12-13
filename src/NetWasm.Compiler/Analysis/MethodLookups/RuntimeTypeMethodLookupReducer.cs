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
// and parameter types are constants is answered on any Type, one known only at run time included, from the program's
// own classes. It is how a library asks which class declares the override of a virtual method its object runs (Jint's
// ObjectInstance asks it of every class of object it creates).
//
// Every argument but t is a constant, so the classes that declare a method of that name and those exact parameter types
// are known when compiling. The call becomes a walk up t's base types that compares each with those classes (by their
// static Type objects, as typeof gives them) and answers the first one's method, or null. That is .NET's answer:
// exact parameter types are the most specific a binder can match, so a declaring class's exact method wins over any
// overload that only accepts them, and a derived class's declaration hides its base class's. A private method, or a
// static one, counts only on t itself, as a lookup on a derived type does not find it. The answer is the method's
// MethodInfo, as an ldtoken of the method gives it, so only the methods a lookup answers get one.
//
// A call is declined, and keeps its run-time path, when its arguments are not those constants, when its flags ask
// for anything but DeclaredOnly, Instance, Static, Public and NonPublic, or when a class of the program has a method of
// that name and parameter count that would leave the binder a choice this does not make: a generic method, or another
// overload where no exact method is found first.
//
// The program's classes grow as the answers reach new code, so each round lowers a call again from the method's own
// body; a body whose cases are unchanged is left as it is, which ends the reduction.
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
    MethodInstanceModel baseTypeGetter,
    MethodInstanceModel nullReferenceConstructor,
    MethodInstanceModel notSupportedConstructor) : IReachableProgramReducer
{
    private const string UnansweredMessage =
        "Type.GetMethod is not available for this type: its methods of that name leave the binder a choice that " +
        "NetWasm does not make when compiling.";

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
        var runtimeTypes = program.RuntimeTypes.Concat(program.AllocatedTypes)
            .Distinct()
            .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)
            .ToImmutableArray();
        var declarations = new Dictionary<(CliTypeIdentity, string), Declaration>();
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName))
        {
            var name = method.Method.CanonicalName;
            var previous = _lowered.GetValueOrDefault(name) is { } lowered && Carries(method.Body, lowered) ? lowered : null;
            var source = previous?.Source ?? method.Body;
            if (Lower(source, runtimeTypes, declarations) is not { } next ||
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
        CilMethodBody body,
        ImmutableArray<CliTypeIdentity> runtimeTypes,
        Dictionary<(CliTypeIdentity, string), Declaration> declarations)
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
            if (ReadLookup(producers, index) is not ({ } lookup, var first))
            {
                continue;
            }
            var (entries, unanswered) = Entries(lookup, runtimeTypes, declarations);
            // The constant arguments go; the receiver stays on the stack for the walk.
            for (var producer = first; producer < index; producer++)
            {
                replacements.Add(body.Instructions[producer].Offset,
                    new([new(0, 1, CilOperation.Nop, new CilOperand.None())], [], 0));
            }
            var fragment = Walk(lookup, entries, unanswered, getMethod, nextLocal);
            replacements.Add(call.Offset, fragment);
            nextLocal += fragment.LocalTypes.Length;
            cases.Add($"{call.Offset}:{string.Join(",", entries.Select(entry => entry.Method.CanonicalName))}" +
                $"|{string.Join(",", unanswered.Select(type => type.CanonicalName))}");
            answered.Add(call.SourceOffset);
        }
        return replacements.Count == 0
            ? null
            : new(body, bodies.Rewrite(body, replacements.ToImmutable()), cases.ToImmutable(), answered.ToImmutable());
    }

    private static bool IsGetMethod(MethodInstanceModel method) => MethodLookupApis.IsLookup(method);

    // The call's constant arguments, as C# compiles them: ldstr name; ldc.i4 flags; ldnull; the Type[] built in place
    // (ldc.i4 n; newarr Type; then for each element dup; ldc.i4 i; typeof(T) [.MakeByRefType()]; stelem.ref); ldnull.
    // They must follow one another, with nothing branching into them, from the name to the call.
    private (Lookup?, int) ReadLookup(StackSlotProducers producers, int call)
    {
        var instructions = producers.Body.Instructions;
        if (!producers.Stacks.TryGetValue(instructions[call].Offset, out var stack) ||
            producers.Find(call, stack.Length - 5) is not { } first ||
            instructions[first] is not { Operation: CilOperation.LoadString, Operand: CilOperand.UserString name })
        {
            return (null, 0);
        }
        var position = first + 1;
        if (Next() is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 flags } ||
            (flags.Value & ~SupportedFlags) != 0 ||
            Next() is not { Operation: CilOperation.LoadNull } ||
            Next() is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 count } ||
            count.Value < 0 ||
            Next() is not { Operation: CilOperation.NewArray })
        {
            return (null, 0);
        }
        var parameters = ImmutableArray.CreateBuilder<CliTypeIdentity>(count.Value);
        for (var element = 0; element < count.Value; element++)
        {
            if (Next() is not { Operation: CilOperation.Duplicate } ||
                Next() is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 at } || at.Value != element ||
                Next() is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity token } ||
                Next() is not { Operation: CilOperation.MaterializeType })
            {
                return (null, 0);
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
                return (null, 0);
            }
            parameters.Add(type);
        }
        if (Next() is not { Operation: CilOperation.LoadNull } || position != call)
        {
            return (null, 0);
        }
        return (new Lookup(name.Value, flags.Value, parameters.MoveToImmutable()), first);

        CilInstruction? Peek() => position < call && !producers.Enters(position) ? instructions[position] : null;

        CilInstruction? Next() => Peek() is { } instruction ? instructions[position++] : null;
    }

    // The classes whose method a lookup can answer, each with that method, and the run-time types for which the binder
    // would have a choice this does not make.
    private (ImmutableArray<Entry> Entries, ImmutableArray<CliTypeIdentity> Unanswered) Entries(
        Lookup lookup,
        ImmutableArray<CliTypeIdentity> runtimeTypes,
        Dictionary<(CliTypeIdentity, string), Declaration> declarations)
    {
        var entries = new Dictionary<CliTypeIdentity, Entry>();
        var unanswered = new List<CliTypeIdentity>();
        foreach (var runtimeType in runtimeTypes)
        {
            var overloaded = false;
            if (runtimeType.ContainsGenericParameters)
            {
                continue;
            }
            // An array's runtime-provided Get, Set and Address, whose indices are ints, are methods no class lists.
            if (runtimeType.Shape is CliTypeShape.Array or CliTypeShape.SzArray &&
                lookup.Name is "Get" or "Set" or "Address" &&
                lookup.Parameters.Take(lookup.Name == "Set" ? lookup.Parameters.Length - 1 : lookup.Parameters.Length)
                    .All(parameter => parameter.CanonicalName == "primitive:i4"))
            {
                unanswered.Add(runtimeType);
                continue;
            }
            var found = new List<Entry>();
            for (CliTypeIdentity? type = runtimeType; type is not null; type = baseTypes.Resolve(type))
            {
                if (type.Shape is not (CliTypeShape.Primitive or CliTypeShape.Named or CliTypeShape.GenericInstantiation))
                {
                    continue;
                }
                if (!declarations.TryGetValue((type, lookup.Key), out var declaration))
                {
                    declarations.Add((type, lookup.Key), declaration = Declare(type, lookup));
                }
                if (declaration.Generic)
                {
                    overloaded = true;
                    break;
                }
                overloaded |= declaration.Overloaded;
                if (declaration.Method is { } method && (!declaration.OwnTypeOnly || type.Equals(runtimeType)))
                {
                    found.Add(new(type, method, declaration.OwnTypeOnly));
                    overloaded = false;
                    break;
                }
                if ((lookup.Flags & DeclaredOnly) != 0)
                {
                    break;
                }
            }
            if (overloaded)
            {
                unanswered.Add(runtimeType);
                continue;
            }
            foreach (var entry in found)
            {
                entries.TryAdd(entry.Type, entry);
            }
        }
        return ([.. entries.Values.OrderBy(entry => entry.Type.CanonicalName, StringComparer.Ordinal)],
            [.. unanswered.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)]);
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
            Emit(CilOperation.LoadString, new CilOperand.UserString(UnansweredMessage));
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
            // The declaring type's handle selects the method's instantiation, as GetMethodFromHandle(method, type) does.
            Emit(CilOperation.LoadMethodToken, new CilOperand.MethodInstance(entry.Method));
            Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(entry.Type));
            Emit(CilOperation.MaterializeMethod, new CilOperand.Index(2));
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

    private sealed record Lookup(string Name, int Flags, ImmutableArray<CliTypeIdentity> Parameters)
    {
        // What a class declares for the lookup depends on these alone.
        public string Key { get; } = $"{Name}|{Flags}|{string.Join(",", Parameters.Select(type => type.CanonicalName))}";
    }

    private sealed record Declaration(MethodInstanceModel? Method, bool OwnTypeOnly, bool Overloaded, bool Generic);

    private sealed record Entry(CliTypeIdentity Type, MethodInstanceModel Method, bool OwnTypeOnly);

    private sealed record LoweredBody(CilMethodBody Source, CilMethodBody Body, ImmutableArray<string> Cases,
        ImmutableHashSet<int> Answered);
}
