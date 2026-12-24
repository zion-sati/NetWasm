// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;
using System.Linq;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedFunctionEmitter(
    IReplayMethodEmitterFactory emitters,
    IWasmFunctionLimitValidator limits) : IEditedFunctionEmitter
{
    private readonly IReplayMethodEmitterFactory _emitters = emitters ?? throw new ArgumentNullException(nameof(emitters));
    private readonly IWasmFunctionLimitValidator _limits = limits ?? throw new ArgumentNullException(nameof(limits));

    public CutoffFinding<EditedMethodPatch> Emit(EditedMethods analyzed, WasmMethodLoweringResult lowering,
        IReadOnlyDictionary<string, MethodRootMap> rootMaps, UnitReplay replay, UnitFunctionIndices functions,
        ProgramMetadataServices metadata, WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(lowering);
        ArgumentNullException.ThrowIfNull(rootMaps);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(metadata);
        using var emitter = _emitters.Create(replay, metadata.Types, metadata.TypeDefinitions, metadata.Fields, metadata.Methods,
            metadata.Symbols, metadata.TypeClassifier, metadata.Intrinsics, target);
        var bodies = new Dictionary<int, byte[]>();
        var emitted = new List<WasmFunctionDefinition>(analyzed.Methods.Length);
        foreach (var method in analyzed.Methods)
        {
            var name = method.Method.CanonicalName;
            if (!functions.Functions.TryGetValue(name, out var index))
                return CutoffFinding<EditedMethodPatch>.Blocked($"{name} has no function in the last compile's module");
            var function = emitter.Emit(new ManagedMethodIdentity(name), method.Method.Definition.Key,
                lowering.Methods[method.Method.Definition.Key], rootMaps[name]);
            bodies[index - functions.ImportedFunctions] = function.Body;
            emitted.Add(function);
        }
        // An edited method's function goes into the module without its encoder, so it meets the engines'
        // limits here; a recompile with less inlining into it may then fit.
        _limits.Validate(emitted);
        return new EditedMethodPatch(bodies, new([.. bodies.Keys.Order().Select(position => position + functions.ImportedFunctions)], []));
    }
}
