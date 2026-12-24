// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Analysis;

// What a reached method's import asks of the program: a native import's declaration, or what its asynchronous
// boundary, its runtime intrinsic, its JavaScript or WIT import and its export need.
internal sealed class ReachabilityImportClassifier(
    INativeImportReader nativeImports,
    IAsyncBoundaryReader asyncBoundaries,
    IRuntimeIntrinsicRegistry intrinsics,
    IIntrinsicRequirementReader intrinsicRequirements,
    IJavaScriptImportReader javaScriptImports,
    IExportConversionReader exports,
    ISymbolFormatter symbols) : IReachabilityImportClassifier
{
    private readonly INativeImportReader _nativeImports = nativeImports ?? throw new ArgumentNullException(nameof(nativeImports));
    private readonly IAsyncBoundaryReader _asyncBoundaries = asyncBoundaries ?? throw new ArgumentNullException(nameof(asyncBoundaries));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IIntrinsicRequirementReader _intrinsicRequirements = intrinsicRequirements ?? throw new ArgumentNullException(nameof(intrinsicRequirements));
    private readonly IJavaScriptImportReader _javaScriptImports = javaScriptImports ?? throw new ArgumentNullException(nameof(javaScriptImports));
    private readonly IExportConversionReader _exports = exports ?? throw new ArgumentNullException(nameof(exports));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public ReachabilityImportAnalysis Classify(ReachabilityImportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var method = request.Method.Definition;
        if (method.NativeImport is not null) return _nativeImports.Read(request);
        var requirements = new ReachabilityRequirements();
        var asyncBinding = _asyncBoundaries.Read(request, requirements);
        if (request.Method.DeclaringType.Shape == CliTypeShape.GenericInstantiation)
        {
            requirements.ConstructedTypes.Add(request.Method.DeclaringType);
        }
        if (_intrinsics.TryGetIntrinsic(method.Key, out var intrinsic))
        {
            var enumRequirements = _intrinsicRequirements.Read(request.Method, intrinsic, requirements);
            return Analysis(true, requirements, asyncBinding) with { EnumMetadataRequirements = enumRequirements };
        }
        if (method.JSImport is not null)
        {
            var conversions = _javaScriptImports.Read(method, asyncBinding, requirements);
            return Analysis(true, requirements, asyncBinding, javaScriptImport: method) with { Conversions = conversions };
        }
        if (method.WitImport is not null) return Analysis(true, requirements, asyncBinding, witImport: method);
        if (!method.HasManagedBody)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedMetadata,
                "reachable method has no CIL body and is not a declared runtime intrinsic",
                _symbols.Format(method)));
        }
        var exported = method.JSExport is not null && request.IsOutwardBoundary;
        // Collected before the analysis reads what is enqueued, which the conversions are among.
        var exportConversions = exported
            ? _exports.Read(method, asyncBinding, requirements)
            : ImmutableDictionary<string, MethodInstanceModel>.Empty;
        return Analysis(false, requirements, asyncBinding) with
        {
            Conversions = exportConversions,
            JavaScriptExportBoundary = exported,
        };
    }

    private static ReachabilityImportAnalysis Analysis(
        bool handled,
        ReachabilityRequirements requirements,
        JavaScriptAsyncMethodBinding? asyncBinding,
        MethodDefinitionModel? javaScriptImport = null,
        MethodDefinitionModel? witImport = null) =>
        new(
            handled,
            requirements.ConstructedTypes.ToImmutable(),
            requirements.AllocatedTypes.ToImmutable(),
            requirements.Types.ToImmutable(),
            requirements.Fields.ToImmutable(),
            requirements.EnqueuedMethods.ToImmutable(),
            requirements.Exceptions.ToImmutable(),
            javaScriptImport,
            witImport,
            requirements.HostCallbacks.ToImmutable(),
            asyncBinding);
}
