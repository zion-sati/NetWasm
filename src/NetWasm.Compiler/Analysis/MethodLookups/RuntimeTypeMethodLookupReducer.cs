// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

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
    IConstantLookupReader arguments,
    ILookupReceiverReader receivers,
    IMemberLookupResolver members,
    ILookupAnswerWriter answers,
    IAttributeQueryBodyRewriter bodies) : IReachableProgramReducer
{
    private readonly SelectedCallSites _lookups = new(
        calls ?? throw new ArgumentNullException(nameof(calls)), MethodLookupApis.IsLookup);
    private readonly IControlFlowGraphBuilder _graphs = graphs ??
        throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ??
        throw new ArgumentNullException(nameof(stacks));
    private readonly IConstantLookupReader _arguments = arguments ??
        throw new ArgumentNullException(nameof(arguments));
    private readonly ILookupReceiverReader _receivers = receivers ??
        throw new ArgumentNullException(nameof(receivers));
    private readonly IMemberLookupResolver _members = members ??
        throw new ArgumentNullException(nameof(members));
    private readonly ILookupAnswerWriter _answers = answers ??
        throw new ArgumentNullException(nameof(answers));
    private readonly IAttributeQueryBodyRewriter _bodies = bodies ??
        throw new ArgumentNullException(nameof(bodies));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName))
        {
            if (Lower(method.Method.CanonicalName, method.Body) is { } lowered)
            {
                result.Add(method.Method.CanonicalName, lowered);
            }
        }
        return result.ToImmutable();
    }

    // The body with each answered lookup's constant arguments gone and its call replaced by the answer, and with the members it looks
    // for; null for a body that has nothing new.
    private CilMethodBody? Lower(string name, CilMethodBody body)
    {
        var sites = _lookups.Of(name, body);
        if (sites.IsEmpty)
        {
            return null;
        }
        var producers = new StackSlotProducers(body, _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks);
        var replacements = ImmutableDictionary.CreateBuilder<int, AttributeCilFragment>();
        var asked = body.AskedMembers.ToBuilder();
        foreach (var (call, index, getMethod) in sites)
        {
            var (kind, arguments) = MethodLookupApis.Describe(getMethod)!.Value;
            if (!producers.Stacks.TryGetValue(call.Offset, out var stack) ||
                _arguments.Read(producers, index, stack.Length - arguments.Length, kind, arguments) is not var (lookup, first) ||
                _receivers.Read(producers, index, stack.Length - arguments.Length - 1) is not { } type)
            {
                continue;
            }
            // A lookup that ignores case is not read (LookupFlags.Supported), so the name is the member's as it is written. One that is
            // declined for a choice is noted too: with a member more or less it has an answer.
            var known = new AskedMember(lookup.Kind, lookup.Name);
            if (!asked.Contains(known)) asked.Add(known);
            if (_members.Resolve(type, lookup) is not { IsDeclined: false, Member: var member }) continue;
            // The constant arguments go; the receiver's Type object stays on the stack, and the answer pops it.
            for (var producer = first; producer < index; producer++)
            {
                replacements.Add(body.Instructions[producer].Offset,
                    new([new(0, 1, CilOperation.Nop, new CilOperand.None())], [], 0));
            }
            replacements.Add(call.Offset, _answers.Write(member));
        }
        return replacements.Count == 0 && asked.Count == body.AskedMembers.Length
            ? null
            : (replacements.Count == 0 ? body : _bodies.Rewrite(body, replacements.ToImmutable())) with { AskedMembers = asked.ToImmutable() };
    }
}
