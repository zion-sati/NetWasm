// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Devirtualization;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.NamedLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class InliningRounds(
    IManagedMethodOptimizer staticDataViews,
    IMethodSpecializer constantCalls,
    IManagedMethodInliner inliner,
    IControlFlowGraphBuilder graphBuilder,
    ITypedStackValidator stackValidator,
    ISimpleValueTypeAccessorCanonicalizer accessors,
    IExactReceiverDevirtualizer devirtualizer,
    IReductionLoopRewriter reductionLoops,
    IPureCallReuser pureCalls,
    ILoopInvariantCallHoister invariantCalls,
    IConstructedLocalStoreFolder constructedStores,
    IUnusedLocalDropper unusedLocals) : IInliningRounds
{
    private readonly IManagedMethodOptimizer _staticDataViews = staticDataViews ??
        throw new ArgumentNullException(nameof(staticDataViews));
    private readonly IMethodSpecializer _constantCalls = constantCalls ??
        throw new ArgumentNullException(nameof(constantCalls));
    private readonly IManagedMethodInliner _inliner = inliner ??
        throw new ArgumentNullException(nameof(inliner));
    private readonly IControlFlowGraphBuilder _graphBuilder = graphBuilder ??
        throw new ArgumentNullException(nameof(graphBuilder));
    private readonly ITypedStackValidator _stackValidator = stackValidator ??
        throw new ArgumentNullException(nameof(stackValidator));
    private readonly ISimpleValueTypeAccessorCanonicalizer _accessors = accessors ??
        throw new ArgumentNullException(nameof(accessors));
    private readonly IExactReceiverDevirtualizer _devirtualizer = devirtualizer ??
        throw new ArgumentNullException(nameof(devirtualizer));
    private readonly IReductionLoopRewriter _reductionLoops = reductionLoops ??
        throw new ArgumentNullException(nameof(reductionLoops));
    private readonly IPureCallReuser _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly ILoopInvariantCallHoister _invariantCalls = invariantCalls ??
        throw new ArgumentNullException(nameof(invariantCalls));
    private readonly IConstructedLocalStoreFolder _constructedStores =
        constructedStores ?? throw new ArgumentNullException(nameof(constructedStores));
    private readonly IUnusedLocalDropper _unusedLocals = unusedLocals ?? throw new ArgumentNullException(nameof(unusedLocals));

    // Inlined callees bring their own calls, so a few rounds reach helpers of
    // helpers. Each round revalidates the body and re-enters static data view
    // elimination, which recognizes producers only while they are still calls.
    // Upstream code reaches its smallest helpers through longer chains of
    // AggressiveInlining calls, as ordinal ignore-case search does to the getters
    // of CharUnicodeInfo's tables six calls down, so the rounds past the general
    // depth go on inlining small callees that do not allocate; .NET's JIT inlines
    // twenty levels deep. The rounds stop as soon as one inlines nothing.
    internal const int GeneralInliningDepth = 3;
    internal const int MaximumInliningDepth = 8;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var optimized = _staticDataViews.Optimize(method);
        var entryStacks = ReferenceEquals(optimized, method.Body)
            ? method.ControlFlow.InstructionEntryStacks
            : StackDictionary.Empty;
        var settled = false;
        for (var depth = 0; depth < MaximumInliningDepth; depth++)
        {
            // The inliner counts the locals. The same values are on the stack, so the entry stacks still hold.
            optimized = _unusedLocals.Drop(optimized);
            // A loop that folds span elements is found while the indexer is a
            // call, before inlining and accessor canonicalization replace it,
            // and a pure call of values a loop does not change leaves the loop
            // before inlining puts its body there, after a repeat of a pure call
            // takes the first call's result.
            var reduced = _reductionLoops.Rewrite(_invariantCalls.Rewrite(_pureCalls.Rewrite(optimized)));
            if (!ReferenceEquals(reduced, optimized))
            {
                optimized = reduced;
                entryStacks = StackDictionary.Empty;
            }
            // A field accessor becomes the field access it performs, so inlining
            // sees a read of the value rather than a call given its address. The
            // replacement moves the same values, so the entry stacks still hold.
            optimized = _accessors.Canonicalize(optimized);
            // A constant argument is spilled to a local once its call is inlined, so fold first.
            var folded = _constantCalls.Rewrite(optimized);
            if (!ReferenceEquals(folded, optimized))
            {
                optimized = folded;
                entryStacks = StackDictionary.Empty;
            }
            // The inliner reads each call's entry stack, as it inlines a value-type method or forwards an
            // address, so a body a rewrite above changed is validated again. A direct call keeps the stack
            // shape of the virtual call it replaces.
            entryStacks = entryStacks.IsEmpty ? Validated(optimized) : entryStacks;
            optimized = _devirtualizer.Rewrite(optimized, entryStacks);
            // A struct constructed and stored through a local's address is stored to the local, before
            // inlining puts the constructor's branches between the address and the store.
            if (HasConstructedStore(optimized))
            {
                var stored = _constructedStores.Fold(optimized, entryStacks);
                if (!ReferenceEquals(stored, optimized))
                {
                    optimized = stored;
                    entryStacks = Validated(stored);
                }
            }
            var inlined = _inliner.Inline(
                method.Method,
                optimized,
                entryStacks,
                nested: depth > 0,
                smallOnly: depth >= GeneralInliningDepth);
            if (ReferenceEquals(inlined, optimized))
            {
                settled = true;
                break;
            }

            var validated = _stackValidator.Validate(_graphBuilder.Build(inlined));
            optimized = _staticDataViews.Optimize(new(method.Method, validated));
            entryStacks = ReferenceEquals(optimized, inlined)
                ? validated.InstructionEntryStacks
                : StackDictionary.Empty;
        }
        // The last round's inlined calls have not been devirtualized yet, nor their constant arguments folded.
        if (!settled)
        {
            optimized = _constantCalls.Rewrite(_devirtualizer.Rewrite(optimized, StackDictionary.Empty));
        }
        return optimized;
    }

    // Whether a newobj's value is stored whole by the next instruction.
    private static bool HasConstructedStore(CilMethodBody body)
    {
        for (var index = 1; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index].Operation == CilOperation.StoreObject &&
                body.Instructions[index - 1].Operation == CilOperation.NewObject)
            {
                return true;
            }
        }
        return false;
    }

    // The entry stack of each of a body's instructions.
    private StackDictionary Validated(CilMethodBody body) =>
        _stackValidator.Validate(_graphBuilder.Build(body)).InstructionEntryStacks;
}
