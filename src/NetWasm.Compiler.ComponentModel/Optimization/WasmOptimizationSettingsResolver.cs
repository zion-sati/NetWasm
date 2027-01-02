// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Inlining;

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Each setting's default comes from the compiler's mode, which the level picks; an override replaces it at any level.
public sealed class WasmOptimizationSettingsResolver(IManagedOptimizationModeResolver modes) :
    IWasmOptimizationSettingsResolver
{
    private static readonly FrozenDictionary<ManagedInliningHints, WasmInlineAnnotationSelection> Hints =
        new Dictionary<ManagedInliningHints, WasmInlineAnnotationSelection>
        {
            [ManagedInliningHints.IgnoreAggressive] = WasmInlineAnnotationSelection.SizeAware,
            [ManagedInliningHints.Preserve] = WasmInlineAnnotationSelection.Preserve,
        }.ToFrozenDictionary();

    private readonly IManagedOptimizationModeResolver _modes = modes ??
        throw new ArgumentNullException(nameof(modes));

    public WasmOptimizationSettings Resolve(
        FinalWasmOptimization preset,
        WasmOptimizationOverrides? options = null)
    {
        var mode = _modes.Resolve(preset);
        // The development mode runs no optimizer, so nothing reads the hints: the link keeps none. The runtime's own
        // hints follow the mode; AggressiveInlining in managed code is honored wherever speed counts, the size mode
        // included.
        var runtimeSelection = mode switch
        {
            ManagedOptimizationMode.Development => WasmInlineAnnotationSelection.Remove,
            ManagedOptimizationMode.Speed => WasmInlineAnnotationSelection.Preserve,
            _ => WasmInlineAnnotationSelection.SizeAware,
        };
        var hint = options?.ManagedInliningHints ?? ManagedInliningHints.Auto;
        var managedSelection = mode == ManagedOptimizationMode.Development
            ? WasmInlineAnnotationSelection.Remove
            : WasmInlineAnnotationSelection.Preserve;
        if (hint != ManagedInliningHints.Auto &&
            !Hints.TryGetValue(hint, out managedSelection))
        {
            throw new ArgumentOutOfRangeException(nameof(options));
        }

        // The size mode takes the speed mode's field hoisting, static data-view elimination, address-taken promotion
        // and bounds-check elimination: each shrinks the module, and with its inlining inside loops they make
        // DoomSharp 0.71 of that inlining alone.
        var fieldOverride = options?.LoopInvariantFieldHoisting ??
            ManagedLoopInvariantFieldHoisting.Auto;
        var fieldHoisting = fieldOverride switch
        {
            ManagedLoopInvariantFieldHoisting.Auto => mode == ManagedOptimizationMode.Development
                ? LoopInvariantFieldHoistingPolicy.Disabled : LoopInvariantFieldHoistingPolicy.NullChecks,
            ManagedLoopInvariantFieldHoisting.Disabled =>
                LoopInvariantFieldHoistingPolicy.Disabled,
            ManagedLoopInvariantFieldHoisting.Enabled =>
                LoopInvariantFieldHoistingPolicy.Conservative,
            ManagedLoopInvariantFieldHoisting.NullChecks =>
                LoopInvariantFieldHoistingPolicy.NullChecks,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var staticDataOverride = options?.StaticDataViewElimination ??
            ManagedStaticDataViewElimination.Auto;
        var staticDataViews = staticDataOverride switch
        {
            ManagedStaticDataViewElimination.Auto => mode == ManagedOptimizationMode.Development
                ? StaticDataViewEliminationPolicy.Disabled : StaticDataViewEliminationPolicy.Conservative,
            ManagedStaticDataViewElimination.Disabled =>
                StaticDataViewEliminationPolicy.Disabled,
            ManagedStaticDataViewElimination.Enabled =>
                StaticDataViewEliminationPolicy.Conservative,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var valuePromotionOverride = options?.AddressTakenValuePromotion ??
            ManagedAddressTakenValuePromotion.Auto;
        var addressTakenValuePromotion = valuePromotionOverride switch
        {
            ManagedAddressTakenValuePromotion.Auto => mode == ManagedOptimizationMode.Development
                ? AddressTakenValuePromotionPolicy.Disabled : AddressTakenValuePromotionPolicy.References,
            ManagedAddressTakenValuePromotion.Disabled =>
                AddressTakenValuePromotionPolicy.Disabled,
            ManagedAddressTakenValuePromotion.Enabled =>
                AddressTakenValuePromotionPolicy.Conservative,
            ManagedAddressTakenValuePromotion.References =>
                AddressTakenValuePromotionPolicy.References,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        // The size mode inlines what the callee asks for, tiny callees and inside loops (DoomSharp 0.88 alone, 0.62 with
        // the shrinking settings above); the speed mode inlines what pays for speed anywhere.
        var methodInliningOverride = options?.ManagedMethodInlining ??
            ManagedMethodInlining.Auto;
        var managedMethodInlining = methodInliningOverride switch
        {
            ManagedMethodInlining.Auto => mode switch
            {
                ManagedOptimizationMode.Development => ManagedMethodInliningPolicy.Disabled,
                ManagedOptimizationMode.Speed => ManagedMethodInliningPolicy.Speed,
                _ => ManagedMethodInliningPolicy.Loops,
            },
            ManagedMethodInlining.Disabled => ManagedMethodInliningPolicy.Disabled,
            ManagedMethodInlining.Enabled => ManagedMethodInliningPolicy.Speed,
            ManagedMethodInlining.Loops => ManagedMethodInliningPolicy.Loops,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var branchPrefixDuplicationOverride =
            options?.BranchPrefixDuplication ??
            ManagedBranchPrefixDuplication.Auto;
        var branchPrefixDuplication = branchPrefixDuplicationOverride switch
        {
            ManagedBranchPrefixDuplication.Auto => mode switch
            {
                ManagedOptimizationMode.Development => BranchPrefixDuplicationPolicy.Disabled,
                ManagedOptimizationMode.Speed => BranchPrefixDuplicationPolicy.Speed,
                _ => BranchPrefixDuplicationPolicy.SizeAware,
            },
            ManagedBranchPrefixDuplication.Disabled =>
                BranchPrefixDuplicationPolicy.Disabled,
            ManagedBranchPrefixDuplication.Enabled =>
                BranchPrefixDuplicationPolicy.Speed,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var scalarOverride = options?.ScalarCallPreservation ?? ManagedScalarCallPreservation.Auto;
        var scalarCalls = scalarOverride switch
        {
            ManagedScalarCallPreservation.Auto => mode switch
            {
                ManagedOptimizationMode.Speed => ScalarCallPreservationPolicy.Conservative,
                ManagedOptimizationMode.Size => ScalarCallPreservationPolicy.FloatingPoint,
                _ => ScalarCallPreservationPolicy.Disabled,
            },
            ManagedScalarCallPreservation.Disabled => ScalarCallPreservationPolicy.Disabled,
            ManagedScalarCallPreservation.Enabled => ScalarCallPreservationPolicy.Conservative,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var arrayBoundsOverride = options?.ArrayBoundsCheckElimination ?? ManagedArrayBoundsCheckElimination.Auto;
        var arrayBounds = arrayBoundsOverride switch
        {
            ManagedArrayBoundsCheckElimination.Auto => mode == ManagedOptimizationMode.Development
                ? ArrayBoundsCheckEliminationPolicy.Disabled : ArrayBoundsCheckEliminationPolicy.Conservative,
            ManagedArrayBoundsCheckElimination.Disabled => ArrayBoundsCheckEliminationPolicy.Disabled,
            ManagedArrayBoundsCheckElimination.Enabled => ArrayBoundsCheckEliminationPolicy.Conservative,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var unrollingOverride = options?.LoopUnrolling ?? ManagedLoopUnrolling.Auto;
        var unrolling = unrollingOverride switch
        {
            ManagedLoopUnrolling.Auto => mode == ManagedOptimizationMode.Speed
                ? LoopUnrollingPolicy.Bounded : LoopUnrollingPolicy.Disabled,
            ManagedLoopUnrolling.Disabled => LoopUnrollingPolicy.Disabled,
            ManagedLoopUnrolling.Enabled => LoopUnrollingPolicy.Bounded,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var constantOverride = options?.ConstantArgumentPropagation ?? ManagedConstantArgumentPropagation.Auto;
        var constantArguments = constantOverride switch
        {
            ManagedConstantArgumentPropagation.Auto => mode == ManagedOptimizationMode.Development
                ? ConstantArgumentPropagationPolicy.Disabled : ConstantArgumentPropagationPolicy.Conservative,
            ManagedConstantArgumentPropagation.Disabled => ConstantArgumentPropagationPolicy.Disabled,
            ManagedConstantArgumentPropagation.Enabled => ConstantArgumentPropagationPolicy.Conservative,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        var populationOverride = options?.StaticArrayPopulationElimination ?? ManagedStaticArrayPopulationElimination.Auto;
        var staticPopulation = populationOverride switch
        {
            ManagedStaticArrayPopulationElimination.Auto => mode == ManagedOptimizationMode.Development
                ? StaticArrayPopulationEliminationPolicy.Disabled : StaticArrayPopulationEliminationPolicy.Conservative,
            ManagedStaticArrayPopulationElimination.Disabled => StaticArrayPopulationEliminationPolicy.Disabled,
            ManagedStaticArrayPopulationElimination.Enabled => StaticArrayPopulationEliminationPolicy.Conservative,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Folding removes calls and the code their results decide, so it suits both optimizing modes.
        var callFoldingOverride = options?.ConstantCallFolding ?? ManagedConstantCallFolding.Auto;
        var callFolding = callFoldingOverride switch
        {
            ManagedConstantCallFolding.Auto => mode == ManagedOptimizationMode.Development
                ? ConstantCallFoldingPolicy.Disabled : ConstantCallFoldingPolicy.Conservative,
            ManagedConstantCallFolding.Disabled => ConstantCallFoldingPolicy.Disabled,
            ManagedConstantCallFolding.Enabled => ConstantCallFoldingPolicy.Conservative,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A bit test replaces a compare per case, so it is smaller as well as faster.
        var bitTestOverride = options?.SwitchBitTests ?? ManagedSwitchBitTests.Auto;
        var bitTests = bitTestOverride switch
        {
            ManagedSwitchBitTests.Auto => mode == ManagedOptimizationMode.Development
                ? SwitchBitTestPolicy.Disabled : SwitchBitTestPolicy.Conservative,
            ManagedSwitchBitTests.Disabled => SwitchBitTestPolicy.Disabled,
            ManagedSwitchBitTests.Enabled => SwitchBitTestPolicy.Conservative,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A select replaces a branch whose arms only compute a number, which data the engine cannot predict, as image
        // pixels are, makes it mispredict; it is no larger than the branch.
        var conditionalSelectOverride = options?.ConditionalSelects ?? ManagedConditionalSelects.Auto;
        var conditionalSelects = conditionalSelectOverride switch
        {
            ManagedConditionalSelects.Auto => mode == ManagedOptimizationMode.Development
                ? ConditionalSelectPolicy.Disabled : ConditionalSelectPolicy.Enabled,
            ManagedConditionalSelects.Disabled => ConditionalSelectPolicy.Disabled,
            ManagedConditionalSelects.Enabled => ConditionalSelectPolicy.Enabled,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A check that cannot fail is code that only costs, so both optimizing modes leave out the proven ones and
        // version loops: the size mode too, as a loop's copy costs under 1% of a program (the micro runner at Oz,
        // +0.68%) for a fifth to a third fewer instructions in its span loops.
        var byRefNullCheckOverride = options?.ByRefNullCheckElimination ?? ManagedByRefNullCheckElimination.Auto;
        var byRefNullChecks = byRefNullCheckOverride switch
        {
            ManagedByRefNullCheckElimination.Auto => mode == ManagedOptimizationMode.Development
                ? ByRefNullCheckEliminationPolicy.Disabled : ByRefNullCheckEliminationPolicy.VersionedLoops,
            ManagedByRefNullCheckElimination.Disabled => ByRefNullCheckEliminationPolicy.Disabled,
            ManagedByRefNullCheckElimination.Enabled => ByRefNullCheckEliminationPolicy.VersionedLoops,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A call passing a value the compiler knows (an object of a known class, null, a delegate over a known method,
        // a constant its callee tests) calls a copy of the callee with the value fixed: its calls through the value are
        // direct and its tests of it fold. The size mode takes the copies too, for the speed they buy at a small cost
        // in size. The development mode is judged on compile speed.
        var knownArgumentOverride = options?.KnownArgumentSpecialization ?? ManagedKnownArgumentSpecialization.Auto;
        var knownArguments = knownArgumentOverride switch
        {
            ManagedKnownArgumentSpecialization.Auto => mode == ManagedOptimizationMode.Development
                ? KnownArgumentSpecializationPolicy.Disabled : KnownArgumentSpecializationPolicy.Copies,
            ManagedKnownArgumentSpecialization.Disabled => KnownArgumentSpecializationPolicy.Disabled,
            ManagedKnownArgumentSpecialization.Enabled => KnownArgumentSpecializationPolicy.Copies,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A loop nothing reads the work of is less code and no time, so both optimizing modes remove it, as LLVM's
        // loop deletion does at -O1 and above. None and O0 are the dev loop, judged on compile speed.
        var deadLoopOverride = options?.DeadLoopDeletion ?? ManagedDeadLoopDeletion.Auto;
        var deadLoops = deadLoopOverride switch
        {
            ManagedDeadLoopDeletion.Auto => mode == ManagedOptimizationMode.Development
                ? DeadLoopDeletionPolicy.Disabled : DeadLoopDeletionPolicy.FiniteLoops,
            ManagedDeadLoopDeletion.Disabled => DeadLoopDeletionPolicy.Disabled,
            ManagedDeadLoopDeletion.Enabled => DeadLoopDeletionPolicy.FiniteLoops,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A static method's tail calls of itself loop in both optimizing modes, as an optimized Release build's JIT
        // makes them: the loop is faster than the calls and no larger. None and O0 keep the calls, as a Debug build
        // does, so deep recursion overflows the stack there and not here (optimization.md, "When levels behave
        // differently").
        var tailRecursionOverride = options?.TailRecursionElimination ?? ManagedTailRecursionElimination.Auto;
        var tailRecursion = tailRecursionOverride switch
        {
            ManagedTailRecursionElimination.Auto => mode == ManagedOptimizationMode.Development
                ? TailRecursionEliminationPolicy.Disabled : TailRecursionEliminationPolicy.SelfTailCalls,
            ManagedTailRecursionElimination.Disabled => TailRecursionEliminationPolicy.Disabled,
            ManagedTailRecursionElimination.Enabled => TailRecursionEliminationPolicy.SelfTailCalls,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A value nothing reads is less code and no time, so both optimizing modes drop it, as LLVM's dead code
        // elimination does at -O1 and above. None and O0 are the dev loop, judged on compile speed.
        var deadValueOverride = options?.DeadValueElimination ?? ManagedDeadValueElimination.Auto;
        var deadValues = deadValueOverride switch
        {
            ManagedDeadValueElimination.Auto => mode == ManagedOptimizationMode.Development
                ? DeadValueEliminationPolicy.Disabled : DeadValueEliminationPolicy.EffectFreeValues,
            ManagedDeadValueElimination.Disabled => DeadValueEliminationPolicy.Disabled,
            ManagedDeadValueElimination.Enabled => DeadValueEliminationPolicy.EffectFreeValues,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A type whose static constructor only stores constants needs neither the constructor's run nor a check that
        // it ran, as Native AOT preinitializes such types: its values are in the static data from the start. None and
        // O0 keep the run and its checks: the early cutoff serves them with an edited body alone, and the values depend
        // on another method, the constructor (an override turns the cutoff off).
        var preinitializationOverride = options?.StaticPreinitialization ?? ManagedStaticPreinitialization.Auto;
        var preinitialization = preinitializationOverride switch
        {
            ManagedStaticPreinitialization.Auto => mode == ManagedOptimizationMode.Development
                ? StaticPreinitializationPolicy.Disabled : StaticPreinitializationPolicy.ConstantInitializers,
            ManagedStaticPreinitialization.Disabled => StaticPreinitializationPolicy.Disabled,
            ManagedStaticPreinitialization.Enabled => StaticPreinitializationPolicy.ConstantInitializers,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // MathF.Sin, Cos and Tan of a constant are their values, as desktop's JIT folds them; the compiler computes them
        // bit for bit as the runtime's C library does. None and O0 keep the calls.
        var constantMathOverride = options?.ConstantMathFolding ?? ManagedConstantMathFolding.Auto;
        var constantMath = constantMathOverride switch
        {
            ManagedConstantMathFolding.Auto => mode == ManagedOptimizationMode.Development
                ? ConstantMathFoldingPolicy.Disabled : ConstantMathFoldingPolicy.SingleTrigonometry,
            ManagedConstantMathFolding.Disabled => ConstantMathFoldingPolicy.Disabled,
            ManagedConstantMathFolding.Enabled => ConstantMathFoldingPolicy.SingleTrigonometry,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A snapshot trades size for startup, so only the speed mode takes one by itself. The development mode cannot
        // have one: its rebuilds, and hot reload, edit the module that a snapshot would have replaced.
        var snapshotOverride = options?.StartupSnapshot ?? ManagedStartupSnapshot.Auto;
        if (snapshotOverride == ManagedStartupSnapshot.Enabled && mode == ManagedOptimizationMode.Development)
        {
            throw ComponentException.Invalid(
                "A startup snapshot requires optimization: use O1, O2, O3, Os or Oz, or leave NetWasmStartupSnapshot at Auto.");
        }
        var snapshot = snapshotOverride switch
        {
            ManagedStartupSnapshot.Auto => mode == ManagedOptimizationMode.Speed
                ? StartupSnapshotPolicy.WorthwhileRuntimeSetup : StartupSnapshotPolicy.Disabled,
            ManagedStartupSnapshot.Disabled => StartupSnapshotPolicy.Disabled,
            ManagedStartupSnapshot.Enabled => StartupSnapshotPolicy.RuntimeSetup,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // What the whole program's values are depends on every method, so the development mode, whose rebuilds take an edited
        // body alone, cannot have it.
        var untakenBranchOverride = options?.UntakenBranchElimination ?? ManagedUntakenBranchElimination.Auto;
        if (untakenBranchOverride == ManagedUntakenBranchElimination.Enabled && mode == ManagedOptimizationMode.Development)
        {
            throw ComponentException.Invalid("Untaken branch elimination requires optimization: use O1, O2, O3, Os or Oz, or leave " +
                "NetWasmManagedUntakenBranchElimination at Auto.");
        }
        var untakenBranches = untakenBranchOverride switch
        {
            ManagedUntakenBranchElimination.Auto => mode == ManagedOptimizationMode.Development
                ? UntakenBranchEliminationPolicy.Disabled : UntakenBranchEliminationPolicy.WholeProgram,
            ManagedUntakenBranchElimination.Disabled => UntakenBranchEliminationPolicy.Disabled,
            ManagedUntakenBranchElimination.Enabled => UntakenBranchEliminationPolicy.WholeProgram,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A direct call replaces a dispatch, so it is smaller as well as faster.
        var devirtualizationOverride = options?.Devirtualization ?? ManagedDevirtualization.Auto;
        var devirtualization = devirtualizationOverride switch
        {
            ManagedDevirtualization.Auto => mode == ManagedOptimizationMode.Development
                ? DevirtualizationPolicy.Disabled : DevirtualizationPolicy.ExactType,
            ManagedDevirtualization.Disabled => DevirtualizationPolicy.Disabled,
            ManagedDevirtualization.Enabled => DevirtualizationPolicy.ExactType,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Removing an allocation nothing reads removes code as well as work.
        var allocationOverride = options?.AllocationElimination ?? ManagedAllocationElimination.Auto;
        var allocations = allocationOverride switch
        {
            ManagedAllocationElimination.Auto => mode == ManagedOptimizationMode.Development
                ? AllocationEliminationPolicy.Disabled : AllocationEliminationPolicy.Unused,
            ManagedAllocationElimination.Disabled => AllocationEliminationPolicy.Disabled,
            ManagedAllocationElimination.Enabled => AllocationEliminationPolicy.Unused,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Rotation repeats the loop condition. The size mode rotates conditions without calls: once field hoisting
        // drops the null check, an unrotated loop takes two branches per iteration.
        var rotationOverride = options?.LoopRotation ?? ManagedLoopRotation.Auto;
        var rotation = rotationOverride switch
        {
            ManagedLoopRotation.Auto => mode switch
            {
                ManagedOptimizationMode.Development => LoopRotationPolicy.Disabled,
                ManagedOptimizationMode.Speed => LoopRotationPolicy.Guarded,
                _ => LoopRotationPolicy.CallFree,
            },
            ManagedLoopRotation.Disabled => LoopRotationPolicy.Disabled,
            ManagedLoopRotation.Enabled => LoopRotationPolicy.Guarded,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Removing a provably redundant check only shrinks code, so both optimizing modes do it.
        var storeCheckOverride = options?.ArrayStoreCheckElimination ?? ManagedArrayStoreCheckElimination.Auto;
        var storeChecks = storeCheckOverride switch
        {
            ManagedArrayStoreCheckElimination.Auto => mode == ManagedOptimizationMode.Development
                ? ArrayStoreCheckEliminationPolicy.Disabled : ArrayStoreCheckEliminationPolicy.ExactElementTypes,
            ManagedArrayStoreCheckElimination.Disabled => ArrayStoreCheckEliminationPolicy.Disabled,
            ManagedArrayStoreCheckElimination.Enabled => ArrayStoreCheckEliminationPolicy.ExactElementTypes,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Labeled structure is smaller and faster than a dispatcher, so both
        // optimizing modes take it.
        var dispatcherOverride = options?.DispatcherElimination ?? ManagedDispatcherElimination.Auto;
        var dispatchers = dispatcherOverride switch
        {
            ManagedDispatcherElimination.Auto => mode == ManagedOptimizationMode.Development
                ? DispatcherEliminationPolicy.Disabled : DispatcherEliminationPolicy.Reducible,
            ManagedDispatcherElimination.Disabled => DispatcherEliminationPolicy.Disabled,
            ManagedDispatcherElimination.Enabled => DispatcherEliminationPolicy.Reducible,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A removed handler is less code and frees the try's body from root
        // publication, so both optimizing modes take it.
        var emptyFinallyOverride = options?.EmptyFinallyRemoval ?? ManagedEmptyFinallyRemoval.Auto;
        var emptyFinallys = emptyFinallyOverride switch
        {
            ManagedEmptyFinallyRemoval.Auto => mode == ManagedOptimizationMode.Development
                ? EmptyFinallyRemovalPolicy.Disabled : EmptyFinallyRemovalPolicy.EmptyHandlers,
            ManagedEmptyFinallyRemoval.Disabled => EmptyFinallyRemovalPolicy.Disabled,
            ManagedEmptyFinallyRemoval.Enabled => EmptyFinallyRemovalPolicy.EmptyHandlers,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Field locals are less code than a value-frame struct and stay in
        // registers, so both optimizing modes take them.
        var structOverride = options?.StructScalarReplacement ?? ManagedStructScalarReplacement.Auto;
        var structs = structOverride switch
        {
            ManagedStructScalarReplacement.Auto => mode == ManagedOptimizationMode.Development
                ? StructScalarReplacementPolicy.Disabled : StructScalarReplacementPolicy.FieldAccessedLocals,
            ManagedStructScalarReplacement.Disabled => StructScalarReplacementPolicy.Disabled,
            ManagedStructScalarReplacement.Enabled => StructScalarReplacementPolicy.FieldAccessedLocals,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Field locals replace an allocation and its memory accesses with
        // fewer instructions, so both optimizing modes take them.
        var allocationScalarOverride = options?.AllocationScalarReplacement ?? ManagedAllocationScalarReplacement.Auto;
        var allocationScalars = allocationScalarOverride switch
        {
            ManagedAllocationScalarReplacement.Auto => mode == ManagedOptimizationMode.Development
                ? AllocationScalarReplacementPolicy.Disabled : AllocationScalarReplacementPolicy.NonEscapingObjects,
            ManagedAllocationScalarReplacement.Disabled => AllocationScalarReplacementPolicy.Disabled,
            ManagedAllocationScalarReplacement.Enabled => AllocationScalarReplacementPolicy.NonEscapingObjects,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A collapsed loop is less code and runs its body once, so both
        // optimizing modes take it.
        var idempotentLoopOverride = options?.IdempotentLoopCollapse ?? ManagedIdempotentLoopCollapse.Auto;
        var idempotentLoops = idempotentLoopOverride switch
        {
            ManagedIdempotentLoopCollapse.Auto => mode == ManagedOptimizationMode.Development
                ? IdempotentLoopCollapsePolicy.Disabled : IdempotentLoopCollapsePolicy.CountedLoops,
            ManagedIdempotentLoopCollapse.Disabled => IdempotentLoopCollapsePolicy.Disabled,
            ManagedIdempotentLoopCollapse.Enabled => IdempotentLoopCollapsePolicy.CountedLoops,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A forwarded element leaves a loop's dependency chain without adding
        // code, so both optimizing modes forward.
        var loopStoreOverride = options?.LoopStoreForwarding ?? ManagedLoopStoreForwarding.Auto;
        var loopStores = loopStoreOverride switch
        {
            ManagedLoopStoreForwarding.Auto => mode == ManagedOptimizationMode.Development
                ? LoopStoreForwardingPolicy.Disabled : LoopStoreForwardingPolicy.Elements,
            ManagedLoopStoreForwarding.Disabled => LoopStoreForwardingPolicy.Disabled,
            ManagedLoopStoreForwarding.Enabled => LoopStoreForwardingPolicy.Elements,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A bulk fill, copy or fold is more code than the loop it runs ahead of, so
        // only the speed mode takes it.
        var arrayLoopOverride = options?.ArrayLoopIdioms ?? ManagedArrayLoopIdioms.Auto;
        var arrayLoops = arrayLoopOverride switch
        {
            ManagedArrayLoopIdioms.Auto => mode == ManagedOptimizationMode.Speed
                ? ArrayLoopIdiomPolicy.Bulk : ArrayLoopIdiomPolicy.Disabled,
            ManagedArrayLoopIdioms.Disabled => ArrayLoopIdiomPolicy.Disabled,
            ManagedArrayLoopIdioms.Enabled => ArrayLoopIdiomPolicy.Bulk,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A vectorized loop runs ahead of a copy of the scalar loop. The programs measured grow by up to half a percent, and
        // such a loop runs two to three times as fast, so both optimizing modes take it.
        var vectorizationOverride = options?.LoopVectorization ?? ManagedLoopVectorization.Auto;
        var vectorization = vectorizationOverride switch
        {
            ManagedLoopVectorization.Auto => mode == ManagedOptimizationMode.Development
                ? LoopVectorizationPolicy.Disabled : LoopVectorizationPolicy.CountedLoops,
            ManagedLoopVectorization.Disabled => LoopVectorizationPolicy.Disabled,
            ManagedLoopVectorization.Enabled => LoopVectorizationPolicy.CountedLoops,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A search or a count with vectors costs 150 to 460 bytes a loop and runs a seventh to a half of the instructions over a
        // long array, so both optimizing modes take it.
        var conditionalLoopsOverride = options?.ConditionalLoopVectorization ?? ManagedConditionalLoopVectorization.Auto;
        var conditionalLoops = conditionalLoopsOverride switch
        {
            ManagedConditionalLoopVectorization.Auto => mode == ManagedOptimizationMode.Development
                ? ConditionalLoopVectorizationPolicy.Disabled : ConditionalLoopVectorizationPolicy.Conditions,
            ManagedConditionalLoopVectorization.Disabled => ConditionalLoopVectorizationPolicy.Disabled,
            ManagedConditionalLoopVectorization.Enabled => ConditionalLoopVectorizationPolicy.Conditions,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A reused result is one call less and no more code, so both
        // optimizing modes take it.
        var pureCallOverride = options?.PureCallReuse ?? ManagedPureCallReuse.Auto;
        var pureCalls = pureCallOverride switch
        {
            ManagedPureCallReuse.Auto => mode == ManagedOptimizationMode.Development
                ? PureCallReusePolicy.Disabled : PureCallReusePolicy.RepeatedArguments,
            ManagedPureCallReuse.Disabled => PureCallReusePolicy.Disabled,
            ManagedPureCallReuse.Enabled => PureCallReusePolicy.RepeatedArguments,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        var fieldLoadsOverride = options?.FieldLoadReuse ?? ManagedFieldLoadReuse.Auto;
        var fieldLoads = fieldLoadsOverride switch
        {
            ManagedFieldLoadReuse.Auto => mode == ManagedOptimizationMode.Development
                ? FieldLoadReusePolicy.Disabled : FieldLoadReusePolicy.AvailableLoads,
            ManagedFieldLoadReuse.Disabled => FieldLoadReusePolicy.Disabled,
            ManagedFieldLoadReuse.Enabled => FieldLoadReusePolicy.AvailableLoads,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        var storeMergingOverride = options?.ConditionalStoreMerging ?? ManagedConditionalStoreMerging.Auto;
        var storeMerging = storeMergingOverride switch
        {
            ManagedConditionalStoreMerging.Auto => mode == ManagedOptimizationMode.Development
                ? ConditionalStoreMergingPolicy.Disabled : ConditionalStoreMergingPolicy.SameFieldArms,
            ManagedConditionalStoreMerging.Disabled => ConditionalStoreMergingPolicy.Disabled,
            ManagedConditionalStoreMerging.Enabled => ConditionalStoreMergingPolicy.SameFieldArms,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        var arrayDataOverride = options?.InlineArrayData ?? ManagedInlineArrayData.Auto;
        var arrayData = arrayDataOverride switch
        {
            ManagedInlineArrayData.Auto => mode == ManagedOptimizationMode.Development
                ? InlineArrayDataPolicy.Disabled : InlineArrayDataPolicy.Inline,
            ManagedInlineArrayData.Disabled => InlineArrayDataPolicy.Disabled,
            ManagedInlineArrayData.Enabled => InlineArrayDataPolicy.Inline,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        var quotientsOverride = options?.QuotientReuse ?? ManagedQuotientReuse.Auto;
        var quotients = quotientsOverride switch
        {
            ManagedQuotientReuse.Auto => mode == ManagedOptimizationMode.Development
                ? QuotientReusePolicy.Disabled : QuotientReusePolicy.AvailableQuotients,
            ManagedQuotientReuse.Disabled => QuotientReusePolicy.Disabled,
            ManagedQuotientReuse.Enabled => QuotientReusePolicy.AvailableQuotients,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        var integerChecksOverride = options?.IntegerCheckElimination ?? ManagedIntegerCheckElimination.Auto;
        var integerChecks = integerChecksOverride switch
        {
            ManagedIntegerCheckElimination.Auto => mode == ManagedOptimizationMode.Development
                ? IntegerCheckEliminationPolicy.Disabled : IntegerCheckEliminationPolicy.ProvenRanges,
            ManagedIntegerCheckElimination.Disabled => IntegerCheckEliminationPolicy.Disabled,
            ManagedIntegerCheckElimination.Enabled => IntegerCheckEliminationPolicy.ProvenRanges,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Moving a branching computation out of its loop makes every iteration
        // shorter and adds only the local that carries its value, so both
        // optimizing modes take it.
        var invariantExpressionsOverride = options?.LoopInvariantExpressionHoisting ?? ManagedLoopInvariantExpressionHoisting.Auto;
        var invariantExpressions = invariantExpressionsOverride switch
        {
            ManagedLoopInvariantExpressionHoisting.Auto => mode == ManagedOptimizationMode.Development
                ? LoopInvariantExpressionHoistingPolicy.Disabled : LoopInvariantExpressionHoistingPolicy.BranchingExpressions,
            ManagedLoopInvariantExpressionHoisting.Disabled => LoopInvariantExpressionHoistingPolicy.Disabled,
            ManagedLoopInvariantExpressionHoisting.Enabled => LoopInvariantExpressionHoistingPolicy.BranchingExpressions,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A second copy of each delegate type's dispatch saves multicast entries a call,
        // so only the speed mode takes it.
        var multicastOverride = options?.MulticastInlineDispatch ?? ManagedMulticastInlineDispatch.Auto;
        var multicast = multicastOverride switch
        {
            ManagedMulticastInlineDispatch.Auto => mode == ManagedOptimizationMode.Speed
                ? MulticastDispatchPolicy.Inline : MulticastDispatchPolicy.Shared,
            ManagedMulticastInlineDispatch.Disabled => MulticastDispatchPolicy.Shared,
            ManagedMulticastInlineDispatch.Enabled => MulticastDispatchPolicy.Inline,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // Objects newobj produced are proven within each method, and a constructor's this by one more pass over the
        // whole program, where each null check left out is also bytes saved.
        var newObjectsOverride = options?.NewObjectNullCheckElimination ?? ManagedNewObjectNullCheckElimination.Auto;
        var newObjects = newObjectsOverride switch
        {
            ManagedNewObjectNullCheckElimination.Auto => mode == ManagedOptimizationMode.Development
                ? NewObjectNullCheckEliminationPolicy.Disabled : NewObjectNullCheckEliminationPolicy.ConstructedObjects,
            ManagedNewObjectNullCheckElimination.Disabled => NewObjectNullCheckEliminationPolicy.Disabled,
            ManagedNewObjectNullCheckElimination.Enabled => NewObjectNullCheckEliminationPolicy.ConstructedObjects,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A reference that moves with a loop's counter costs a local and an add per
        // iteration, and saves the counter's scaling and an add per read.
        var strengthReductionOverride = options?.LoopStrengthReduction ?? ManagedLoopStrengthReduction.Auto;
        var strengthReduction = strengthReductionOverride switch
        {
            ManagedLoopStrengthReduction.Auto => mode == ManagedOptimizationMode.Development
                ? LoopStrengthReductionPolicy.Disabled : LoopStrengthReductionPolicy.AddressInduction,
            ManagedLoopStrengthReduction.Disabled => LoopStrengthReductionPolicy.Disabled,
            ManagedLoopStrengthReduction.Enabled => LoopStrengthReductionPolicy.AddressInduction,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A branch the ranges of its operands settle costs a range analysis of
        // the method, and saves the comparison and the code it cuts off.
        var rangeBranchesOverride = options?.RangeBranchFolding ?? ManagedRangeBranchFolding.Auto;
        var rangeBranches = rangeBranchesOverride switch
        {
            ManagedRangeBranchFolding.Auto => mode == ManagedOptimizationMode.Development
                ? RangeBranchFoldingPolicy.Disabled : RangeBranchFoldingPolicy.ProvenRanges,
            ManagedRangeBranchFolding.Disabled => RangeBranchFoldingPolicy.Disabled,
            ManagedRangeBranchFolding.Enabled => RangeBranchFoldingPolicy.ProvenRanges,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
        // A static field nothing writes reads as its default, so the code its value decides folds,
        // as an exit code nothing sets decides the process exit. At every level: the code it folds
        // away is what CoreLib's pay-for-use guards cut (a date's culture formatter, local time and
        // the clock behind a field the program never sets), so without it a level would reach other
        // host imports, which a host withholding a capability, or a build without a world, observes.
        // The early cutoff declines an edit that changes what it folds.
        var unwrittenStaticFieldsOverride = options?.UnwrittenStaticFieldFolding ?? ManagedUnwrittenStaticFieldFolding.Auto;
        var unwrittenStaticFields = unwrittenStaticFieldsOverride switch
        {
            ManagedUnwrittenStaticFieldFolding.Auto => UnwrittenStaticFieldFoldingPolicy.WholeProgram,
            ManagedUnwrittenStaticFieldFolding.Disabled => UnwrittenStaticFieldFoldingPolicy.Disabled,
            ManagedUnwrittenStaticFieldFolding.Enabled => UnwrittenStaticFieldFoldingPolicy.WholeProgram,
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

        var checkedMode = options?.CheckedMode ?? ManagedCheckedMode.Disabled;
        if (!Enum.IsDefined(checkedMode)) throw new ArgumentOutOfRangeException(nameof(options));

        if (preset == FinalWasmOptimization.None &&
            (hint != ManagedInliningHints.Auto ||
             fieldOverride is ManagedLoopInvariantFieldHoisting.Enabled or ManagedLoopInvariantFieldHoisting.NullChecks ||
             staticDataOverride == ManagedStaticDataViewElimination.Enabled ||
             valuePromotionOverride is ManagedAddressTakenValuePromotion.Enabled or ManagedAddressTakenValuePromotion.References ||
             methodInliningOverride is ManagedMethodInlining.Enabled or ManagedMethodInlining.Loops ||
             scalarOverride == ManagedScalarCallPreservation.Enabled ||
             arrayBoundsOverride == ManagedArrayBoundsCheckElimination.Enabled ||
             unrollingOverride == ManagedLoopUnrolling.Enabled ||
             constantOverride == ManagedConstantArgumentPropagation.Enabled ||
             populationOverride == ManagedStaticArrayPopulationElimination.Enabled ||
             callFoldingOverride == ManagedConstantCallFolding.Enabled ||
             bitTestOverride == ManagedSwitchBitTests.Enabled ||
             devirtualizationOverride == ManagedDevirtualization.Enabled ||
             allocationOverride == ManagedAllocationElimination.Enabled ||
             rotationOverride == ManagedLoopRotation.Enabled ||
             storeCheckOverride == ManagedArrayStoreCheckElimination.Enabled ||
             dispatcherOverride == ManagedDispatcherElimination.Enabled ||
             emptyFinallyOverride == ManagedEmptyFinallyRemoval.Enabled ||
             structOverride == ManagedStructScalarReplacement.Enabled ||
             allocationScalarOverride == ManagedAllocationScalarReplacement.Enabled ||
             idempotentLoopOverride == ManagedIdempotentLoopCollapse.Enabled ||
             loopStoreOverride == ManagedLoopStoreForwarding.Enabled ||
             arrayLoopOverride == ManagedArrayLoopIdioms.Enabled ||
             vectorizationOverride == ManagedLoopVectorization.Enabled ||
             conditionalLoopsOverride == ManagedConditionalLoopVectorization.Enabled ||
             pureCallOverride == ManagedPureCallReuse.Enabled ||
             fieldLoadsOverride == ManagedFieldLoadReuse.Enabled ||
             storeMergingOverride == ManagedConditionalStoreMerging.Enabled ||
             arrayDataOverride == ManagedInlineArrayData.Enabled ||
             quotientsOverride == ManagedQuotientReuse.Enabled ||
             integerChecksOverride == ManagedIntegerCheckElimination.Enabled ||
             invariantExpressionsOverride == ManagedLoopInvariantExpressionHoisting.Enabled ||
             multicastOverride == ManagedMulticastInlineDispatch.Enabled ||
             newObjectsOverride == ManagedNewObjectNullCheckElimination.Enabled ||
             strengthReductionOverride == ManagedLoopStrengthReduction.Enabled ||
             rangeBranchesOverride == ManagedRangeBranchFolding.Enabled ||
             knownArgumentOverride == ManagedKnownArgumentSpecialization.Enabled ||
             deadLoopOverride == ManagedDeadLoopDeletion.Enabled ||
             tailRecursionOverride == ManagedTailRecursionElimination.Enabled ||
             deadValueOverride == ManagedDeadValueElimination.Enabled ||
             preinitializationOverride == ManagedStaticPreinitialization.Enabled ||
             constantMathOverride == ManagedConstantMathFolding.Enabled ||
             branchPrefixDuplicationOverride ==
                ManagedBranchPrefixDuplication.Enabled))
        {
            throw new ArgumentException(
                "Managed optimization options require final optimization.", nameof(options));
        }

        // A method grows by whole callees to be rid of an object, up to this many instructions: a query it makes and
        // enumerates itself then runs as a loop. The size mode takes half as much, which holds most queries over two sources:
        // they leave a smaller program than their iterators do. Where no callee may come into its caller, none does so for
        // this either.
        var objectFusionBudget = mode switch
        {
            _ when managedMethodInlining == ManagedMethodInliningPolicy.Disabled => 0,
            ManagedOptimizationMode.Speed => 512,
            ManagedOptimizationMode.Size => 256,
            _ => 0,
        };
        return new(
            preset,
            mode,
            managedSelection,
            runtimeSelection,
            fieldHoisting,
            staticDataViews,
            addressTakenValuePromotion,
            managedMethodInlining,
            branchPrefixDuplication,
            scalarCalls,
            arrayBounds,
            unrolling,
            constantArguments,
            staticPopulation,
            callFolding,
            bitTests,
            devirtualization,
            allocations,
            rotation,
            storeChecks,
            // Fewer checks run and fewer are emitted, so both optimizing modes hoist.
            mode == ManagedOptimizationMode.Development
                ? StaticInitializationHoistingPolicy.Disabled
                : StaticInitializationHoistingPolicy.MethodEntry,
            // Inline blocks cost code at every call site with a variable size,
            // so only the speed mode takes them.
            mode == ManagedOptimizationMode.Speed
                ? SmallBlockOperationPolicy.Inline
                : SmallBlockOperationPolicy.Bulk,
            dispatchers,
            emptyFinallys,
            structs,
            allocationScalars,
            idempotentLoops,
            loopStores,
            arrayLoops,
            vectorization,
            pureCalls,
            fieldLoads,
            storeMerging,
            arrayData,
            quotients,
            integerChecks,
            options?.Converge ?? false,
            invariantExpressions,
            multicast,
            // Static data starts above the first KiB, so wasm-opt may fold constant address adds
            // into offsets, but no level asks it to: Cranelift keeps a folded heap + index live
            // across calls and adds it with arm64's slower extended-register form, and both arm64
            // and x86-64 have more cases slower with it than without.
            options?.LowMemoryUnused ?? false,
            newObjects,
            strengthReduction,
            rangeBranches,
            unwrittenStaticFields,
            // A shared body for object's virtual calls costs a call and saves a dispatch over every allocated type
            // at each call: a fifth of an HttpClient program at Oz. The speed mode shares only at 1,024 targets:
            // a test framework's engine at O3 shrinks from 58.9 MB to 18.3 MB with no slowdown measured
            // (micro screen, run.py, DoomBench), and a small program keeps its calls inline, unchanged.
            options?.ProgramTypes == ProgramTypesPolicy.Open ? ObjectDispatchPolicy.AlwaysShared
                : mode == ManagedOptimizationMode.Speed ? ObjectDispatchPolicy.SharedAtLargeSites
                : ObjectDispatchPolicy.Shared,
            conditionalSelects,
            // Without wasm-opt, whose coalesce-locals merges them at every other level, each IL local stays one of
            // the function's locals, and Debug IL gives every condition one: an engine that keeps the locals' state
            // per block (V8) compiles a long else-if chain in memory quadratic in its length.
            mode == ManagedOptimizationMode.Development
                ? LocalSlotSharingPolicy.BlockLocals
                : LocalSlotSharingPolicy.Disabled,
            // Which runtime-async methods cannot suspend is a whole-program fact, which the development mode's early
            // cutoff cannot keep for an edited body alone.
            mode == ManagedOptimizationMode.Development ? RuntimeAsyncSuspensionPolicy.Local : RuntimeAsyncSuspensionPolicy.WholeProgram,
            byRefNullChecks,
            // A finally's normal exits run copies of it, which the optimizing modes take: the speed one for copies up
            // to 256 instructions in all, the size one up to 48, a small handler such as a using statement's Dispose.
            mode switch
            {
                ManagedOptimizationMode.Development => 0,
                ManagedOptimizationMode.Speed => 256,
                _ => 48,
            },
            // Every closed program dispatches every virtual call by which receivers reach it, so an optimization level reaches the
            // host imports every other level reaches (a call dispatched by type reaches overrides no receiver brings it).
            // The early cutoff still serves an edit at None and O0 when every edited method gives the flow what it gave
            // before (MethodFlowContributionRecorder).
            // A hot-reload build's program is open: it reaches more imports, which only its development host has to have.
            options?.ProgramTypes == ProgramTypesPolicy.Open
                ? ReceiverFlowDispatchPolicy.NoCall
                : ReceiverFlowDispatchPolicy.EveryVirtualCall,
            // A loop version's original runs in the method's twin in the speed mode, which takes its function for
            // the copy's registers; the size mode keeps one function.
            byRefNullChecks == ByRefNullCheckEliminationPolicy.VersionedLoops &&
                mode == ManagedOptimizationMode.Speed
                ? LoopVersionPlacementPolicy.MethodTwin
                : LoopVersionPlacementPolicy.InFunction,
            knownArguments,
            // A call of a merged function takes two calls, and its own calls go through a table, which the size mode
            // takes for a smaller download (WasmSimilarFunctionMerger).
            options?.MergeSimilarFunctions ?? mode == ManagedOptimizationMode.Size,
            // The speed mode lays out each loop so that its back edge is its only taken jump (WasmLoopBranchLayout).
            mode == ManagedOptimizationMode.Speed
                ? LoopBranchLayoutPolicy.FallThrough
                : LoopBranchLayoutPolicy.Disabled,
            // wasm-opt orders a commutative operation's local.tee before a local.get, so an address computed with a tee
            // and an equal one computed with a get come out in opposite orders, which the engine takes for two values
            // (WasmCommutativeOperandOrder). Every level that runs wasm-opt orders them by local after it; None and O0
            // run no wasm-opt.
            mode != ManagedOptimizationMode.Development
                ? CommutativeOperandOrderPolicy.ByLocal
                : CommutativeOperandOrderPolicy.Disabled,
            // The optimizing modes give a loop's stored value a register, for a little code in front of the loop. A build
            // that checks the optimizer's proofs runs every load the compiler emitted.
            mode != ManagedOptimizationMode.Development && checkedMode == ManagedCheckedMode.Disabled
                ? LoopValueHoldingPolicy.InnermostLoops
                : LoopValueHoldingPolicy.Disabled,
            // wasm-opt folds a run of identical tails into one only when they are big enough to pay for the block it
            // adds, so a throw call with no argument stays an if arm at each check, and the arms split the straight-line
            // code its local CSE reuses values across. The compiler places the shared blocks itself above O0. None and
            // O0 keep each check's own throw: the early cutoff serves them with an edited body alone, which must give
            // what a full compile gives.
            mode == ManagedOptimizationMode.Development
                ? ImplicitThrowFoldingPolicy.Disabled
                : ImplicitThrowFoldingPolicy.SharedBlocks,
            // A method keeps the registers and frame room its suspensions need on every call, which they take only when
            // an await suspends, so the optimizing modes move each suspension into a function of its own. None and O0
            // keep it in place: the early cutoff serves them with an edited body alone, which must give what a full
            // compile gives.
            mode == ManagedOptimizationMode.Development
                ? SuspendPathOutliningPolicy.Disabled
                : SuspendPathOutliningPolicy.Outlined,
            deadLoops,
            tailRecursion,
            deadValues,
            preinitialization,
            constantMath,
            objectFusionBudget,
            // The budget is about what a fusion leaves. An iterator that loops over another one, or a set filled at two places,
            // brings in twice that, most of which goes with the object.
            2 * objectFusionBudget,
            // A state machine whose blocks each run in one state loses its tests and gains nothing; the speed mode also
            // copies the blocks that run in several.
            mode switch
            {
                ManagedOptimizationMode.Development => null,
                ManagedOptimizationMode.Speed => 64,
                _ => 0,
            },
            // An iterator's states are what is left of it once its object is gone: with straight paths through them the query
            // is a loop, at a few instructions more.
            mode == ManagedOptimizationMode.Development ? 0 : 64,
            // The test keeps the call for the classes it does not name, so the method has its loop twice. A patch may change
            // the method the class runs, which the loop is made of.
            mode != ManagedOptimizationMode.Development && options?.ProgramTypes != ProgramTypesPolicy.Open
                ? MadeObjectClassTestPolicy.DeclaredClasses
                : MadeObjectClassTestPolicy.Disabled,
            snapshot,
            conditionalLoops,
            untakenBranches,
            checkedMode,
            // A dictionary with string keys asks one of five comparers, three of which may collect. The others then store nothing,
            // for a copy of the code that does at each of the three: DOOM's module grows by 1.5% at O3 and by 0.9% at Oz.
            mode == ManagedOptimizationMode.Speed ? IdleTargetPolicy.SeveralCollectingTargets : IdleTargetPolicy.OneCollectingTarget,
            // It changes which engines run the module, so no level turns it on.
            options?.RelaxedSimd ?? false,
            options is { InlineProtectedMethods: true } ? ProtectedMethodInliningPolicy.Enabled : ProtectedMethodInliningPolicy.Disabled,
            options?.ProgramTypes ?? ProgramTypesPolicy.Closed,
            options?.PatchAppends ?? PatchAppendPolicy.Nothing,
            options?.PatchableAssemblies,
            // An edit may give a method that did nothing something to do, and its entry stays as the build emitted it.
            mode == ManagedOptimizationMode.Development || options?.ProgramTypes == ProgramTypesPolicy.Open
                ? EntryRuntimeCallPolicy.Always
                : EntryRuntimeCallPolicy.WhenNeeded);
    }
}
