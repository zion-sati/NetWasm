// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Fusion;

// A method that returns what another method returns, and no object of its own, makes what that one makes, as LINQ's Skip does
// once it has checked its arguments. The object may also be put in a local first. The answer depends only on the method and
// the compile's metadata, not on which method was asked about first, so it is kept for the compile.
internal sealed class PassedOnFactoryClassifier(
    ICalleeMethodBodyReader bodies,
    IMethodSpecializer specializer,
    IReplaceableConstructionReader constructions,
    IFilledObjectFinder filled,
    ICalledMethodResolver calledMethods) : IObjectFactoryClassifier
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly IFilledObjectFinder _filled = filled ?? throw new ArgumentNullException(nameof(filled));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ConcurrentDictionary<string, Returned> _returned = new();
    private readonly ConcurrentDictionary<string, bool> _answers = new();

    public bool Makes(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!MayMake(method)) return false;
        if (_answers.TryGetValue(method.CanonicalName, out var known)) return known;

        // Each method reached, by the one that returns its result.
        var reachedFrom = new Dictionary<string, string?> { [method.CanonicalName] = null };
        var pending = new Queue<MethodInstanceModel>([method]);
        while (pending.TryDequeue(out var next))
        {
            if (!_answers.TryGetValue(next.CanonicalName, out var makes))
            {
                var returned = _returned.GetOrAdd(next.CanonicalName, _ => Read(next));
                makes = returned.IsOwn;
                foreach (var callee in returned.Callees)
                {
                    if (reachedFrom.TryAdd(callee.CanonicalName, next.CanonicalName)) pending.Enqueue(callee);
                }
            }

            if (!makes) continue;
            for (string? maker = next.CanonicalName; maker is not null; maker = reachedFrom[maker]) _answers[maker] = true;
            return true;
        }

        foreach (var reached in reachedFrom.Keys) _answers[reached] = false;
        return false;
    }

    private static bool MayMake(MethodInstanceModel method) =>
        method.Signature.ReturnType == CliValueKind.ManagedReference && method.Definition.HasManagedBody;

    // What a method returns: whether an object of its own, and the methods whose results it does.
    private sealed record Returned(bool IsOwn, ImmutableArray<MethodInstanceModel> Callees)
    {
        internal static Returned Nothing { get; } = new(false, []);
    }

    private Returned Read(MethodInstanceModel method)
    {
        if (!_bodies.TryReadMethodBody(method, out var body) || !Returning(body).Any()) return Returned.Nothing;

        var instructions = Returning(_specializer.Rewrite(body)).ToArray();
        return new(
            instructions.Any(made => _constructions.Read(made.Maker) is not null),
            [
                .. instructions.Select(made => CalleeOf(made.Last)).OfType<MethodInstanceModel>().Where(MayMake)
                    .DistinctBy(static callee => callee.CanonicalName),
            ]);
    }

    // For each return of a new object or of a call's result, the instruction before it and the one that made the object. The
    // compiler puts a value of `one ? new A() : new B()` in a local first, where the two are of an interface's type.
    private IEnumerable<(CilInstruction Last, CilInstruction Maker)> Returning(CilMethodBody body)
    {
        var instructions = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var stores = Enumerable.Range(0, instructions.Length).ToLookup(index => LocalOf(instructions[index], CilOperation.StoreLocal));
        return Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operation == CilOperation.Return && index > 0)
            .SelectMany(index => LocalOf(instructions[index - 1], CilOperation.LoadLocal) is { } local ? stores[local] : [index])
            .Distinct()
            .Select(taker => (Last: instructions[taker - 1], Maker: instructions[_filled.Find(instructions, taker - 1)]))
            .Where(static returned => returned.Maker.Operation is CilOperation.NewObject or CilOperation.Call or CilOperation.CallVirtual);
    }

    private static int? LocalOf(CilInstruction instruction, CilOperation operation) =>
        instruction.Operation == operation ? ((CilOperand.Index)instruction.Operand).Value : null;

    // The method a direct call goes to.
    private MethodInstanceModel? CalleeOf(CilInstruction instruction) =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual && _calledMethods.Resolve(instruction) is { } callee &&
        (instruction.Operation == CilOperation.Call || callee is { Definition.IsVirtual: false, DeclaringType.IsValueType: false })
            ? callee
            : null;
}
