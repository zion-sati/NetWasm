// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class ModuleImportCollector(
    ISymbolFormatter symbols,
    ITargetLayout layouts,
    IJavaScriptImportParameterTypeResolver javaScriptParameterTypes,
    ICanonicalAbiFunctionTypePlanner canonicalTypes,
    IComponentBuiltInImportResolver builtIns,
    IJavaScriptImportLinkNamer javaScriptNames) : IModuleImportCollector
{
    private readonly IJavaScriptImportLinkNamer _javaScriptNames = javaScriptNames ??
        throw new ArgumentNullException(nameof(javaScriptNames));

    public ImmutableArray<WasmFunctionImport> Collect(
        ModuleImportCollectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var emission = request.Emission;
        var javaScriptNames = _javaScriptNames.Name(emission.JSImportMethods, request.NativeImports.UnchangedImports);
        var imports = request.RuntimeImports.Concat(request.InteropImports)
            .Concat(emission.JSImportMethods.Select(method => new WasmFunctionImport(
                method.JSImport!.ModuleName ?? RuntimeAbi.HostModule,
                javaScriptNames[method.Key],
                JSImportType(request, method)))).ToArray();
        var canonicalImports = emission.ComponentContract.Imports
            .ToImmutableDictionary(function => function.Identity);
        return [.. imports.Concat(emission.WitImportMethods
            .DistinctBy(method => method.WitImport!.Identity)
            .Select(method =>
        {
            if (method.WitImport!.IsCanonicalBuiltIn)
            {
                return builtIns.Resolve(method);
            }

            if (!canonicalImports.TryGetValue(method.WitImport.Identity, out var function))
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.ComponentContract,
                    "reachable WIT import is absent from selected component contract",
                    symbols.Format(method)));
            }
            return new WasmFunctionImport(
                CanonicalAbiNames.ImportModule(function, layouts.Target.Target),
                CanonicalAbiNames.ImportName(function),
                canonicalTypes.Plan(
                    function,
                    CanonicalAbiDirection.LoweredImport).CoreType);
        })).Concat(request.NativeImports.Imports)
            .Concat(request.NativeCallbacks.AddressedMethods.Select(callback =>
                new WasmFunctionImport(
                    RuntimeAbi.RuntimeModule,
                    callback.GetterName!,
                    WasmFunctionType.Create(CliValueKind.NativeInt))))
            .Concat(request.NativeImports.CallSites.Trampolines.Select(trampoline =>
                new WasmFunctionImport(RuntimeAbi.RuntimeModule, trampoline.Symbol, trampoline.Type)))];
    }

    // A direct import takes the managed arguments and returns the managed
    // result. A status import also takes the value frame, after the async
    // binding's operation id, and returns the status.
    private WasmFunctionType JSImportType(
        ModuleImportCollectionRequest request,
        MethodDefinitionModel method)
    {
        if (JavaScriptDirectImport.Applies(method))
        {
            return WasmFunctionType.Create(
                method.Signature.ReturnType,
                [.. method.Signature.ParameterSignatureTypes.Select(type =>
                    javaScriptParameterTypes.Resolve(type, false))]);
        }
        // A nullable argument crosses as its presence and its value.
        return WasmFunctionType.Create(
            CliValueKind.I4,
            [.. method.Signature.ParameterSignatureTypes.SelectMany((type, index) =>
                JavaScriptNullable.Underlying(type) is { } underlying
                    ? [CliValueKind.I4, javaScriptParameterTypes.Resolve(underlying, false)]
                    : new[] { javaScriptParameterTypes.Resolve(
                        type,
                        request.HostCallbacks.ContainsKey((method.Key, index))) }),
                .. request.Emission.JavaScriptAsyncBindings.ContainsKey(method.Key)
                    ? [CliValueKind.I4]
                    : Array.Empty<CliValueKind>(),
                CliValueKind.ManagedAddress]);
    }
}
