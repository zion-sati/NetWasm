// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;

namespace NetWasm.Compiler.ComponentModel;

public interface IComponentCoreModuleOptimizer
{
    // Converging repeats the preset until the module stops shrinking. With low memory unused,
    // wasm-opt folds constant address adds into load and store offsets, which is valid only
    // while nothing lives in the first KiB of memory. Keeping names keeps the module's name
    // section, which a debug build's debugger and trap backtraces read. Merging similar functions
    // gives functions that differ only in constants and call targets one body (WasmSimilarFunctionMerger),
    // but not where names are kept: a debug build's line table gives code one method. It runs first
    // on the result of the last wasm-opt pass. The loops' held values, the commutative operand order and
    // then the loop branch layout follow it (WasmHeldValues,
    // WasmCommutativeOperandOrder, WasmLoopBranchLayout), and after a preset that shrinks, which joins checks, so does the split of
    // the joined branches to a trap (WasmTrapBranchSplitter). Relaxed SIMD lets the module use those instructions.
    // Function effects are what each function can do, found before the preset runs. A call of one that cannot throw then needs no
    // handler around it.
    void Optimize(
        string inputPath,
        string outputPath,
        ComponentTarget target,
        FinalWasmOptimization optimization,
        bool converge = false,
        bool lowMemoryUnused = false,
        bool keepNames = false,
        bool mergeSimilarFunctions = false,
        LoopBranchLayoutPolicy loopBranchLayout = LoopBranchLayoutPolicy.Disabled,
        CommutativeOperandOrderPolicy commutativeOperandOrder = CommutativeOperandOrderPolicy.Disabled,
        LoopValueHoldingPolicy loopValueHolding = LoopValueHoldingPolicy.Disabled,
        bool relaxedSimd = false,
        bool functionEffects = false);
}

public sealed class ComponentCoreModuleOptimizer(
    IBinaryenToolRunner tools,
    IFileExistence files,
    IWasmCoreModuleValidator validator,
    IWasmCoreModuleInlineAnnotationEditor inlineAnnotations,
    IWasmCoreModuleSimilarFunctionEditor similarFunctions,
    IWasmCoreModuleLoopBranchLayoutEditor loopBranchLayout,
    IWasmCoreModuleCommutativeOperandOrderEditor commutativeOperandOrder,
    IWasmCoreModuleHeldValueEditor heldValues,
    IWasmCoreModuleTrapBranchSplitEditor trapBranches) : IComponentCoreModuleOptimizer
{
    private static readonly FrozenDictionary<FinalWasmOptimization, string>
        OptimizationFlags = new Dictionary<FinalWasmOptimization, string>
        {
            [FinalWasmOptimization.O1] = "-O1",
            [FinalWasmOptimization.O2] = "-O2",
            [FinalWasmOptimization.O3] = "-O3",
            [FinalWasmOptimization.Os] = "-Os",
            [FinalWasmOptimization.Oz] = "-Oz",
        }.ToFrozenDictionary();

    internal static readonly string OneCallerInlineMaxFunctionSize =
        BinaryenInliningLimits.OneCallerMaxFunctionSize.ToString(CultureInfo.InvariantCulture);

    internal static readonly ImmutableArray<string> UnreadLocalRemoval =
        ["--simplify-locals-notee-nostructure", "--vacuum", "--reorder-locals"];

    private readonly IBinaryenToolRunner _tools = tools ??
        throw new ArgumentNullException(nameof(tools));
    private readonly IFileExistence _files = files ??
        throw new ArgumentNullException(nameof(files));
    private readonly IWasmCoreModuleValidator _validator = validator ??
        throw new ArgumentNullException(nameof(validator));
    private readonly IWasmCoreModuleInlineAnnotationEditor _inlineAnnotations = inlineAnnotations ??
        throw new ArgumentNullException(nameof(inlineAnnotations));
    private readonly IWasmCoreModuleSimilarFunctionEditor _similarFunctions = similarFunctions ??
        throw new ArgumentNullException(nameof(similarFunctions));
    private readonly IWasmCoreModuleLoopBranchLayoutEditor _loopBranchLayout = loopBranchLayout ??
        throw new ArgumentNullException(nameof(loopBranchLayout));
    private readonly IWasmCoreModuleCommutativeOperandOrderEditor _commutativeOperandOrder = commutativeOperandOrder ??
        throw new ArgumentNullException(nameof(commutativeOperandOrder));
    private readonly IWasmCoreModuleHeldValueEditor _heldValues = heldValues ??
        throw new ArgumentNullException(nameof(heldValues));
    private readonly IWasmCoreModuleTrapBranchSplitEditor _trapBranches = trapBranches ??
        throw new ArgumentNullException(nameof(trapBranches));

    public void Optimize(
        string inputPath,
        string outputPath,
        ComponentTarget target,
        FinalWasmOptimization optimization,
        bool converge = false,
        bool lowMemoryUnused = false,
        bool keepNames = false,
        bool mergeSimilarFunctions = false,
        LoopBranchLayoutPolicy loopBranchLayout = LoopBranchLayoutPolicy.Disabled,
        CommutativeOperandOrderPolicy commutativeOperandOrder = CommutativeOperandOrderPolicy.Disabled,
        LoopValueHoldingPolicy loopValueHolding = LoopValueHoldingPolicy.Disabled,
        bool relaxedSimd = false,
        bool functionEffects = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Width is not ("wasm32" or "wasm64"))
        {
            throw new ArgumentOutOfRangeException(nameof(target));
        }
        if (!Enum.IsDefined(optimization))
        {
            throw new ArgumentOutOfRangeException(nameof(optimization));
        }
        if (!Enum.IsDefined(loopBranchLayout))
        {
            throw new ArgumentOutOfRangeException(nameof(loopBranchLayout));
        }
        if (!Enum.IsDefined(commutativeOperandOrder))
        {
            throw new ArgumentOutOfRangeException(nameof(commutativeOperandOrder));
        }
        if (!Enum.IsDefined(loopValueHolding))
        {
            throw new ArgumentOutOfRangeException(nameof(loopValueHolding));
        }
        RequireFile(inputPath);
        // O0 builds for speed and does not care about size, so like None it runs no
        // Binaryen passes: removing unused elements rewrote the whole module to drop a few.
        if (optimization is FinalWasmOptimization.None or FinalWasmOptimization.O0)
        {
            _validator.Validate(inputPath, target, relaxedSimd: relaxedSimd);
            _inlineAnnotations.Rewrite(inputPath, outputPath, WasmInlineAnnotationSelection.Remove);
            if (EditFinalModule(outputPath, loopBranchLayout, commutativeOperandOrder, loopValueHolding))
            {
                _validator.Validate(outputPath, target, relaxedSimd: relaxedSimd);
            }
            return;
        }
        var arguments = new List<string>
        {
            inputPath,
            OptimizationFlags[optimization],
            "--remove-unused-module-elements",
            keepNames ? "--debuginfo" : "--strip-debug",
            "--enable-multimemory",
            "--enable-exception-handling",
            // Preserve exnref cleanup blocks when optimizing async process completion.
            "--enable-reference-types",
            // Static native code may use multi-value blocks, as exception handling's exnref encoding does.
            "--enable-multivalue",
            "--enable-bulk-memory",
            "--enable-nontrapping-float-to-int",
            "--enable-simd",
        };
        if (target.Width == "wasm64")
        {
            arguments.Add("--enable-memory64");
        }
        if (relaxedSimd)
        {
            arguments.Add("--enable-relaxed-simd");
        }
        if (optimization is FinalWasmOptimization.O3 or FinalWasmOptimization.Oz)
        {
            // Binaryen inlines every function that has one caller, at any size. At O3 that merged a decoder's pixel
            // loop and the routines around it into one function thousands of instructions long, whose loop the
            // engine's register allocator then ran with the memory base and the loop's pointers spilled to the
            // stack. A larger function with one caller stays a call, as .NET's JIT and LLVM keep one past their
            // inlining budget. Oz takes the limit too: the same merged functions ran its loops slower, and the limit
            // costs a module next to nothing in size. The other presets keep Binaryen's rule.
            arguments.Add("--one-caller-inline-max-function-size");
            arguments.Add(OneCallerInlineMaxFunctionSize);
        }
        if (converge)
        {
            arguments.Insert(2, "--converge");
        }
        if (functionEffects)
        {
            arguments.Insert(1, "--generate-global-effects");
        }
        if (lowMemoryUnused)
        {
            arguments.Add("--low-memory-unused");
        }
        // Binaryen's last removal of unused parameters moves a removed argument that may trap, such as a field's load,
        // into a local nothing reads, and no later pass of a preset drops it. A function with thousands of calls, as a
        // delegate type's dispatch over thousands of methods is, then declares thousands of locals, and a browser can
        // run out of memory compiling it. These passes drop those locals and keep the loads.
        arguments.AddRange(UnreadLocalRemoval);
        arguments.Add("--output");
        arguments.Add(outputPath);
        var result = _tools.Run(BinaryenToolIds.WasmOpt, [.. arguments]);
        if (result.ExitCode == 0)
        {
            _inlineAnnotations.Rewrite(outputPath, outputPath, WasmInlineAnnotationSelection.Remove);
            if (mergeSimilarFunctions && !keepNames) _similarFunctions.Merge(outputPath, outputPath);
            // After the last wasm-opt pass, which would undo the order, the layout and the split.
            EditFinalModule(outputPath, loopBranchLayout, commutativeOperandOrder, loopValueHolding);
            if (optimization is FinalWasmOptimization.Os or FinalWasmOptimization.Oz)
            {
                _trapBranches.Split(outputPath, outputPath);
            }
            _validator.Validate(outputPath, target, relaxedSimd: relaxedSimd);
            return;
        }
        throw ComponentException.Tool(
            "wasm-opt failed to optimize the component core module: " + result.FailureDescription);
    }

    // Holds the loops' values, orders the commutative operands, those of the held values' addresses too, and then lays
    // out the loops of the final module at path, as the policies say; returns whether any ran.
    private bool EditFinalModule(
        string path, LoopBranchLayoutPolicy loopBranchLayout, CommutativeOperandOrderPolicy commutativeOperandOrder,
        LoopValueHoldingPolicy loopValueHolding)
    {
        if (loopValueHolding != LoopValueHoldingPolicy.Disabled)
        {
            _heldValues.Hold(path, path, keepsTraps: loopValueHolding == LoopValueHoldingPolicy.InnermostLoopsKeepingTraps);
        }
        if (commutativeOperandOrder == CommutativeOperandOrderPolicy.ByLocal)
        {
            _commutativeOperandOrder.Order(path, path);
        }
        if (loopBranchLayout == LoopBranchLayoutPolicy.FallThrough)
        {
            _loopBranchLayout.LayOut(path, path);
        }
        return loopValueHolding != LoopValueHoldingPolicy.Disabled ||
            commutativeOperandOrder == CommutativeOperandOrderPolicy.ByLocal ||
            loopBranchLayout == LoopBranchLayoutPolicy.FallThrough;
    }

    private void RequireFile(string path)
    {
        if (!_files.Exists(path))
        {
            throw ComponentException.Invalid($"core module '{path}' does not exist");
        }
    }
}
