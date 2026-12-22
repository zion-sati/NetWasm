// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Devirtualization;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ManagedMethodOptimizationPipeline(
    IManagedMethodOptimizer staticDataViews,
    IMethodSpecializer constantCalls,
    IMethodSpecializer unknownConstants,
    IManagedMethodInliner inliner,
    IControlFlowGraphBuilder graphBuilder,
    ITypedStackValidator stackValidator,
    ISimpleValueTypeAccessorCanonicalizer accessors,
    IArrayBoundsCheckEliminator arrayBounds,
    IArrayLoopUnroller unroller,
    IArrayAddressInductionRewriter arrayInduction,
    IRepeatedArrayAccessEliminator repeatedAccesses,
    IExactReceiverDevirtualizer devirtualizer,
    IMethodSpecializer allocations,
    IRvaSpanLocalEliminator rvaSpans,
    ILocalAddressDereferenceFolder addressDereferences,
    IIdempotentLoopCollapser idempotentLoops,
    IArrayLoopIdiomRewriter arrayLoops,
    IReductionLoopRewriter reductionLoops,
    IPureCallReuser pureCalls,
    ILoopInvariantCallHoister invariantCalls,
    IElementwiseLoopVectorizer vectorizer,
    ILoopStoreForwarder loopStores,
    IConditionalStoreMerger storeMerging,
    IFieldLoadReuser fieldLoads,
    IQuotientReuser quotients,
    IIntegerCheckEliminator integerChecks,
    IBeforeFieldInitEntryInitializer entryInitialization,
    IEmptyFinallyRemover emptyFinallies,
    IFinallyCloner finallyClones,
    IStructLocalScalarReplacer structLocals,
    Allocations.INonEscapingAllocationReplacer objects,
    IWalkLoopUnroller walks,
    IConstantTripLoopUnroller constantTrips,
    ILoopInvariantExpressionHoister invariantExpressions,
    IByRefLoopVersioner loopVersions,
    IAddressInductionRewriter addressInduction,
    IWholeLocalBlockCopyFolder blockCopies,
    IObjectNullCheckEliminator constructedObjects,
    IByRefNullCheckEliminator byRefNullChecks,
    IRangeBranchRewriter rangeBranches,
    ILoopArgumentLocalizer loopArguments,
    IBlockLocalSlotSharer localSlots,
    IMethodSpecializer constantVectors,
    INextIndexLoopNormalizer nextIndexLoops,
    IInitializedStaticAccessProver initializedAccesses,
    ILoopInvariantSlotVersioner invariantSlots,
    IDeadLoopEliminator deadLoops,
    ISelfTailCallLooper selfTailCalls,
    IDeadValueEliminator deadValues,
    IConstructedLocalStoreFolder constructedStores) : IManagedMethodOptimizer
{
    private readonly IManagedMethodOptimizer _staticDataViews = staticDataViews ??
        throw new ArgumentNullException(nameof(staticDataViews));
    private readonly IMethodSpecializer _constantCalls = constantCalls ??
        throw new ArgumentNullException(nameof(constantCalls));
    private readonly IMethodSpecializer _unknownConstants = unknownConstants ??
        throw new ArgumentNullException(nameof(unknownConstants));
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

    private readonly IManagedMethodInliner _inliner = inliner ??
        throw new ArgumentNullException(nameof(inliner));
    private readonly IControlFlowGraphBuilder _graphBuilder = graphBuilder ??
        throw new ArgumentNullException(nameof(graphBuilder));
    private readonly ITypedStackValidator _stackValidator = stackValidator ??
        throw new ArgumentNullException(nameof(stackValidator));
    private readonly ISimpleValueTypeAccessorCanonicalizer _accessors = accessors ??
        throw new ArgumentNullException(nameof(accessors));
    private readonly IArrayBoundsCheckEliminator _arrayBounds = arrayBounds ??
        throw new ArgumentNullException(nameof(arrayBounds));
    private readonly IArrayLoopUnroller _unroller = unroller ?? throw new ArgumentNullException(nameof(unroller));
    private readonly IArrayAddressInductionRewriter _arrayInduction = arrayInduction ??
        throw new ArgumentNullException(nameof(arrayInduction));
    private readonly IRepeatedArrayAccessEliminator _repeatedAccesses = repeatedAccesses ??
        throw new ArgumentNullException(nameof(repeatedAccesses));
    private readonly IExactReceiverDevirtualizer _devirtualizer = devirtualizer ??
        throw new ArgumentNullException(nameof(devirtualizer));
    private readonly IMethodSpecializer _allocations = allocations ?? throw new ArgumentNullException(nameof(allocations));
    private readonly IRvaSpanLocalEliminator _rvaSpans = rvaSpans ?? throw new ArgumentNullException(nameof(rvaSpans));
    private readonly ILocalAddressDereferenceFolder _addressDereferences = addressDereferences ??
        throw new ArgumentNullException(nameof(addressDereferences));
    private readonly IIdempotentLoopCollapser _idempotentLoops = idempotentLoops ??
        throw new ArgumentNullException(nameof(idempotentLoops));
    private readonly IArrayLoopIdiomRewriter _arrayLoops = arrayLoops ?? throw new ArgumentNullException(nameof(arrayLoops));
    private readonly IReductionLoopRewriter _reductionLoops = reductionLoops ??
        throw new ArgumentNullException(nameof(reductionLoops));
    private readonly IPureCallReuser _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly ILoopInvariantCallHoister _invariantCalls = invariantCalls ??
        throw new ArgumentNullException(nameof(invariantCalls));
    private readonly IElementwiseLoopVectorizer _vectorizer = vectorizer ?? throw new ArgumentNullException(nameof(vectorizer));
    private readonly IWalkLoopUnroller _walks = walks ?? throw new ArgumentNullException(nameof(walks));
    private readonly IConstantTripLoopUnroller _constantTrips = constantTrips ??
        throw new ArgumentNullException(nameof(constantTrips));
    private readonly ILoopStoreForwarder _loopStores = loopStores ?? throw new ArgumentNullException(nameof(loopStores));
    private readonly ILoopInvariantExpressionHoister _invariantExpressions = invariantExpressions ??
        throw new ArgumentNullException(nameof(invariantExpressions));
    private readonly IByRefLoopVersioner _loopVersions = loopVersions ?? throw new ArgumentNullException(nameof(loopVersions));
    private readonly IAddressInductionRewriter _addressInduction = addressInduction ??
        throw new ArgumentNullException(nameof(addressInduction));
    private readonly IWholeLocalBlockCopyFolder _blockCopies = blockCopies ?? throw new ArgumentNullException(nameof(blockCopies));
    private readonly IObjectNullCheckEliminator _constructedObjects = constructedObjects ??
        throw new ArgumentNullException(nameof(constructedObjects));
    private readonly IByRefNullCheckEliminator _byRefNullChecks = byRefNullChecks ??
        throw new ArgumentNullException(nameof(byRefNullChecks));
    private readonly IRangeBranchRewriter _rangeBranches = rangeBranches ?? throw new ArgumentNullException(nameof(rangeBranches));
    private readonly IConditionalStoreMerger _storeMerging = storeMerging ?? throw new ArgumentNullException(nameof(storeMerging));
    private readonly IFieldLoadReuser _fieldLoads = fieldLoads ?? throw new ArgumentNullException(nameof(fieldLoads));
    private readonly IQuotientReuser _quotients = quotients ?? throw new ArgumentNullException(nameof(quotients));
    private readonly IIntegerCheckEliminator _integerChecks = integerChecks ?? throw new ArgumentNullException(nameof(integerChecks));
    private readonly IBeforeFieldInitEntryInitializer _entryInitialization = entryInitialization ??
        throw new ArgumentNullException(nameof(entryInitialization));
    private readonly IInitializedStaticAccessProver _initializedAccesses = initializedAccesses ??
        throw new ArgumentNullException(nameof(initializedAccesses));
    private readonly ILoopInvariantSlotVersioner _invariantSlots = invariantSlots ??
        throw new ArgumentNullException(nameof(invariantSlots));
    private readonly IDeadLoopEliminator _deadLoops = deadLoops ?? throw new ArgumentNullException(nameof(deadLoops));
    private readonly IDeadValueEliminator _deadValues = deadValues ?? throw new ArgumentNullException(nameof(deadValues));
    private readonly ISelfTailCallLooper _selfTailCalls = selfTailCalls ??
        throw new ArgumentNullException(nameof(selfTailCalls));
    private readonly IEmptyFinallyRemover _emptyFinallies = emptyFinallies ??
        throw new ArgumentNullException(nameof(emptyFinallies));
    private readonly IFinallyCloner _finallyClones = finallyClones ?? throw new ArgumentNullException(nameof(finallyClones));
    private readonly IStructLocalScalarReplacer _structLocals = structLocals ??
        throw new ArgumentNullException(nameof(structLocals));
    private readonly ILoopArgumentLocalizer _loopArguments = loopArguments ??
        throw new ArgumentNullException(nameof(loopArguments));
    private readonly INextIndexLoopNormalizer _nextIndexLoops = nextIndexLoops ??
        throw new ArgumentNullException(nameof(nextIndexLoops));
    private readonly IBlockLocalSlotSharer _localSlots = localSlots ?? throw new ArgumentNullException(nameof(localSlots));
    private readonly IMethodSpecializer _constantVectors = constantVectors ??
        throw new ArgumentNullException(nameof(constantVectors));
    private readonly Allocations.INonEscapingAllocationReplacer _objects = objects ??
        throw new ArgumentNullException(nameof(objects));
    private readonly IConstructedLocalStoreFolder _constructedStores =
        constructedStores ?? throw new ArgumentNullException(nameof(constructedStores));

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

    public CilMethodBody Optimize(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var optimized = _staticDataViews.Optimize(method);
        var entryStacks = ReferenceEquals(optimized, method.Body)
            ? method.ControlFlow.InstructionEntryStacks
            : StackDictionary.Empty;
        var settled = false;
        for (var depth = 0; depth < MaximumInliningDepth; depth++)
        {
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
        // No inlining follows, so a constant query folding left has no constant argument: it answers false, and the arm a
        // constant would take goes before the passes below.
        optimized = _unknownConstants.Rewrite(optimized);
        // Inlined callees leave receivers and allocations that nothing reads,
        // objects reached only for their fields, finally handlers with nothing
        // to run, struct locals used field by field, arguments a loop reads, which the
        // loop rules then follow as locals, reads and writes through a
        // local's address, branches the ranges of their operands settle, which
        // leave the loop rules none of the code they cut off (an enumerator's
        // test of MoveNext's result among them), loops that store their counter's
        // next value only after testing it, which then count as the loop rules
        // read a counted loop, counted loops that only repeat their first iteration,
        // block copies of a whole local into another, values a loop does not change (such as the rows of a jagged array a
        // loop copies between), so that the array passes after see loops over fixed arrays, array fill and copy loops
        // whose iterations run in bulk first, element
        // loops whose iterations run as vectors first, walks over n elements that
        // run four at a time first, for loops over a few constant values that
        // run once per value in a row, again values a loop (branching computations among them)
        // does not change, which the unrolled values leave, loops copied without null checks where a test finds none of
        // their reads of a reference plus their counter at address 0, those reads of a reference plus
        // a loop's counter, loop reloads of an element the loop itself stores, stores to one field on both arms of an if,
        // field reads of values an earlier read found, remainders of values a
        // division divided, span reads that RVA data answers, vectors, shuffle indices and copy lengths inlining left
        // constant, and loops copied behind a test of the locals and arguments they never change, whose accesses of
        // those then need no null check. A static method's tail calls of itself loop just before that copying, after the
        // loop rules, which follow the loops a compiler writes, and before the proofs, which then see the loop. The entry
        // checks go in next, so that a loop whose only effect was its type's initialization goes once the check before it
        // initializes the type, and then the loops whose work nothing reads; both before the array passes, whose proofs then describe the
        // final instructions, as the integer check proof does, and so does the
        // proof that objects newobj produced, and the managed addresses dereferenced, are not null. Locals that never
        // hold a value from one block into another share slots by type before the proofs, which name locals by index.
        // After the unroller, counted loops read their arrays through references the loop advances, which needs the
        // bounds proof and then proves the new body again. Last, the proof that an earlier access of the same type
        // initialized a static field's type.
        return _initializedAccesses.Rewrite(_integerChecks.Rewrite(_byRefNullChecks.Rewrite(_constructedObjects.Rewrite(_repeatedAccesses.Rewrite(_arrayInduction.Rewrite(_unroller.Rewrite(_arrayBounds.Rewrite(_localSlots.Rewrite(_deadLoops.Rewrite(_deadValues.Rewrite(_entryInitialization.Rewrite(_invariantSlots.Rewrite(_selfTailCalls.Rewrite(
            _constantVectors.Rewrite(_rvaSpans.Rewrite(_quotients.Rewrite(_fieldLoads.Rewrite(_storeMerging.Rewrite(_loopStores.Rewrite(_addressInduction.Rewrite(_loopVersions.Rewrite(_invariantExpressions.Rewrite(_constantTrips.Rewrite(_walks.Rewrite(_vectorizer.Rewrite(_arrayLoops.Rewrite(_invariantExpressions.Rewrite(_blockCopies.Rewrite(_idempotentLoops.Rewrite(_nextIndexLoops.Rewrite(_rangeBranches.Rewrite(_addressDereferences.Rewrite(_loopArguments.Rewrite(_structLocals.Rewrite(_accessors.Canonicalize(
                _finallyClones.Rewrite(_emptyFinallies.Rewrite(_objects.Rewrite(_allocations.Rewrite(optimized))))))))))))))))))))))))))))))))))))))));
    }
}
