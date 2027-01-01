// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// An address in a frame keeps no object alive, and its frame publishes the references stored there itself. Such are the
// address of a local or an argument, the address of a ref struct, which no object can hold, wherever it comes from, and what
// ldflda, dup and arithmetic make of either. A local holds one when every store to it does. Each block's evaluation stack is followed from
// its start, as VariableCopyStackValueFinder follows it.
public sealed class FrameAddressFinder(IRefStructAddressClassifier refStructs) : IFrameAddressFinder
{
    private readonly IRefStructAddressClassifier _refStructs = refStructs ?? throw new ArgumentNullException(nameof(refStructs));

    public ImmutableDictionary<int, ImmutableHashSet<RootSource>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(offsets);
        if (offsets.Count == 0) return ImmutableDictionary<int, ImmutableHashSet<RootSource>>.Empty;
        var arguments = method.Method.GetArgumentTypes().Select(_refStructs.Classify).ToArray();
        var stores = new List<(int Local, Address Value)>();
        var stacks = new List<(int Offset, ImmutableArray<Address> Stack)>();
        var stack = new List<Address>();
        foreach (var block in method.ControlFlow.Graph.Blocks)
        {
            stack.Clear();
            foreach (var instruction in block.Instructions)
            {
                if (!method.ControlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var at)) break;
                if (stack.Count != at.Length)
                {
                    stack.Clear();
                    stack.AddRange(Enumerable.Repeat(Address.Unknown, at.Length));
                }
                if (offsets.Contains(instruction.Offset)) stacks.Add((instruction.Offset, [.. stack]));
                if (!Follow(instruction, at, stack, arguments, stores)) stack.Clear();
            }
        }

        var held = Held(method, stores);
        var variables = arguments.Select(static (isFrame, index) => (isFrame, index)).Where(static argument => argument.isFrame)
            .Select(static argument => new RootSource(RootSourceKind.ManagedAddressArgument, argument.index))
            .Concat(held.Select(static local => new RootSource(RootSourceKind.ManagedAddressLocal, local))).ToImmutableHashSet();
        return stacks.ToImmutableDictionary(static point => point.Offset, point => variables.Union(point.Stack
            .Select((address, slot) => (IsFrame: address.IsFrame || address.Local is { } local && held.Contains(local), slot))
            .Where(static entry => entry.IsFrame)
            .Select(static entry => new RootSource(RootSourceKind.ManagedAddressEvaluationStack, entry.slot))));
    }

    // Applies the instruction to the stack; false when its operation alone does not decide what it pops and pushes.
    private bool Follow(CilInstruction instruction, ImmutableArray<CliValueKind> kinds, List<Address> stack, bool[] arguments,
        List<(int Local, Address Value)> stores)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress:
                stack.Add(Address.Frame);
                return true;
            case CilOperation.LoadArgument:
                stack.Add(arguments[Variable(instruction)] ? Address.Frame : Address.Unknown);
                return true;
            case CilOperation.LoadLocal:
                stack.Add(new(false, Variable(instruction)));
                return true;
            case CilOperation.Duplicate:
                stack.Add(stack[^1]);
                return true;
            case CilOperation.StoreLocal:
                stores.Add((Variable(instruction), stack[^1]));
                stack.RemoveAt(stack.Count - 1);
                return true;
            case CilOperation.LoadFieldAddress when kinds[^1] == CliValueKind.ManagedAddress:
                return true;
            case CilOperation.Add or CilOperation.Subtract:
                var address = kinds[^2] == CliValueKind.ManagedAddress ? stack[^2] : stack[^1];
                stack.RemoveRange(stack.Count - 2, 2);
                stack.Add(address);
                return true;
            // Only a frame has a ref struct for a method to return the address of.
            case CilOperation.Call or CilOperation.CallVirtual when instruction.Operand is CilOperand.MethodInstance { Value: var target }:
                var (pops, pushes) = target.CallStackEffect(instruction.Operation);
                stack.RemoveRange(stack.Count - pops, pops);
                if (pushes != 0) stack.Add(new(_refStructs.Classify(target.Signature.ReturnSignatureType), null));
                return true;
        }
        if (CilStackEffects.Of(instruction) is not { } effect) return false;
        stack.RemoveRange(stack.Count - effect.Pops, effect.Pops);
        stack.AddRange(Enumerable.Repeat(Address.Unknown, effect.Pushes));
        return true;
    }

    // The locals that hold no address but those in a frame, whatever path is taken: one that holds another takes with it
    // every local it is copied to.
    private HashSet<int> Held(ManagedMethodBody method, List<(int Local, Address Value)> stores)
    {
        var body = method.Body;
        var types = body.LocalSignatureTypes.Select(type => type.Substitute(method.Method.DeclaringType.TypeArguments, method.Method.MethodArguments)).ToArray();
        var refStructs = Enumerable.Range(0, types.Length).Where(local => _refStructs.Classify(types[local])).ToHashSet();
        var held = Enumerable.Range(0, types.Length).Where(local => body.Locals[local] == CliValueKind.ManagedAddress).ToHashSet();
        var others = new Queue<int>(body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.LoadLocalAddress).Select(Variable)
            .Concat(stores.Where(store => !store.Value.IsFrame && (store.Value.Local is not { } source || !held.Contains(source)))
                .Select(static store => store.Local)));
        var copies = stores.Where(static store => store.Value.Local is not null).ToLookup(static store => store.Value.Local!.Value, static store => store.Local);
        while (others.TryDequeue(out var other))
        {
            if (refStructs.Contains(other) || !held.Remove(other)) continue;
            foreach (var copy in copies[other]) others.Enqueue(copy);
        }
        return held;
    }

    private static int Variable(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;

    // A value on the stack: an address in a frame, what a local holds, or neither.
    private readonly record struct Address(bool IsFrame, int? Local)
    {
        public static Address Frame => new(true, null);
        public static Address Unknown => default;
    }
}
