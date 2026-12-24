// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal sealed class AsyncExportFramePlanner(
    IJavaScriptValueFramePlanner valueFrames,
    IValueTypeResultConventionFactory resultConventions) : IAsyncExportFramePlanner
{
    private readonly IJavaScriptValueFramePlanner _valueFrames = valueFrames ?? throw new ArgumentNullException(nameof(valueFrames));
    private readonly IValueTypeResultConventionFactory _resultConventions =
        resultConventions ?? throw new ArgumentNullException(nameof(resultConventions));

    public AsyncExportFrame Plan(AsyncExport export)
    {
        ArgumentNullException.ThrowIfNull(export);
        var signature = export.Method.Signature;
        // At a JavaScript boundary a nullable parameter arrives as two Wasm values.
        ImmutableArray<int> parameterLocals = export.InteropImports is not null
            ? [.. InteropTypeClassifier.TransportLocals(signature.ParameterSignatureTypes, 0)]
            : [.. Enumerable.Range(0, signature.ParameterTypes.Length + 1)];
        var converts = export.ArgumentFactory is null && export.InteropImports is not null;
        // String, array, and JSObject parameters arrive as host handles. They become
        // managed objects in an argument root frame that lives until the method returns.
        var references = !converts
            ? ImmutableSortedDictionary<int, AsyncExportReference>.Empty
            : signature.ParameterSignatureTypes
                .Select(static (type, index) => (Type: type, Index: index))
                .Where(static parameter => InteropTypeClassifier.IsJavaScriptReference(parameter.Type))
                .Select(static (parameter, slot) => (parameter.Index, Reference: new AsyncExportReference(parameter.Type, slot)))
                .ToImmutableSortedDictionary(static parameter => parameter.Index, static parameter => parameter.Reference);
        // Date and nullable parameters become structs in a value frame that lives until
        // the method returns its task. The result is read from the task later.
        var converted = converts
            ? _valueFrames.Plan(signature.ParameterSignatureTypes, CliTypeIdentity.FromStackKind(CliValueKind.Void))
            : null;
        // A value task returned by its fields is stored in the frame after the call, through locals after the rest.
        var resultFieldKinds = export.Binding.Return.Kind == JavaScriptAsyncReturnKind.ValueTask
            ? _resultConventions.Create(signature.ReturnSignatureType).FieldLocalKinds
            : [];
        return new(parameterLocals, export.ArgumentFactory is null ? parameterLocals[^1] : 0, references, converted, resultFieldKinds,
        [
            CliValueKind.ManagedReference,
            CliValueKind.I4,
            CliValueKind.ManagedAddress,
            CliValueKind.ManagedAddress,
            CliValueKind.ManagedReference,
            CliValueKind.I4,
            .. references.IsEmpty
                ? ImmutableArray<CliValueKind>.Empty
                : [CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference],
            .. converted is null ? ImmutableArray<CliValueKind>.Empty : [CliValueKind.ManagedAddress],
            .. resultFieldKinds,
        ]);
    }
}
