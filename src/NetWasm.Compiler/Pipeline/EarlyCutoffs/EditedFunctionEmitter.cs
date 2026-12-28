// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedFunctionEmitter(
    IReplayMethodEmitterFactory emitters,
    IWasmFunctionLimitValidator limits) : IEditedFunctionEmitter
{
    private readonly IReplayMethodEmitterFactory _emitters = emitters ?? throw new ArgumentNullException(nameof(emitters));
    private readonly IWasmFunctionLimitValidator _limits = limits ?? throw new ArgumentNullException(nameof(limits));

    public CutoffFinding<EditedMethodPatch> Emit(WrittenMethods written, WasmMethodLoweringResult lowering,
        IReadOnlyDictionary<string, MethodRootMap> rootMaps, UnitReplay replay, KeptCompilation kept,
        ProgramMetadataServices metadata, WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(lowering);
        ArgumentNullException.ThrowIfNull(rootMaps);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        using var emitter = _emitters.Create(replay, metadata.Types, metadata.TypeDefinitions, metadata.Fields, metadata.Methods,
            metadata.Symbols, metadata.TypeClassifier, metadata.Intrinsics, target);
        var functions = kept.Functions;
        var analyzed = written.Analyzed;
        var bodies = new Dictionary<int, byte[]>();
        var appended = new SortedDictionary<int, AppendedModuleFunction>();
        var emitted = new List<WasmFunctionDefinition>(analyzed.Methods.Length + written.Dispatches.Length);
        void Add(int index, WasmFunctionDefinition function)
        {
            if (index < kept.AppendedFrom) bodies[index - functions.ImportedFunctions] = function.Body;
            else appended[index] = new(WasmFunctionTypeBytes.Encode(function.Type, WasmTargetLayout.For(target)), function.Body);
            emitted.Add(function);
        }

        foreach (var method in analyzed.Methods)
        {
            var name = method.Method.CanonicalName;
            if (!functions.Functions.TryGetValue(name, out var index))
                return CutoffFinding<EditedMethodPatch>.Blocked($"{name} has no function in the last compile's module");
            Add(index, emitter.Emit(new ManagedBodySource(new(name), name, lowering.Of(method.Method), rootMaps[name], method.Method.Definition.Key,
                method.Method.IsConstructed ? method.Method : null)));
        }
        foreach (var dispatch in written.Dispatches)
            Add(kept.Plans.Target.FunctionIndices.SharedVirtualDispatches[dispatch.Declaration.CanonicalName].Value, emitter.Emit(dispatch));
        foreach (var initializer in (kept.Plans.Target.ModuleData.StaticInitializerFunctions?.Initializers ?? []).Where(added => added.FunctionIndex >= kept.AppendedFrom))
            Add(initializer.FunctionIndex, emitter.Emit(initializer));
        if (kept.AppendedTypes is { Objects: { IsEmpty: false } added })
            Add(kept.Plans.Numbers.Functions[RuntimeInitializerFunctionAppender.AddedTypeObjectsSymbol], emitter.Emit(added));
        // An edited method's function goes into the module without its encoder, so it meets the engines'
        // limits here; a recompile with less inlining into it may then fit.
        _limits.Validate(emitted);
        return new EditedMethodPatch(bodies,
            new([.. bodies.Keys.Order().Select(position => position + functions.ImportedFunctions), .. appended.Keys], []))
        {
            Appended = [.. appended.Values],
        };
    }
}
