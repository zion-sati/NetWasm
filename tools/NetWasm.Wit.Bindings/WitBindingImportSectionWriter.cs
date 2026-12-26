// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Wit.Bindings.Cancellation;
using NetWasm.Wit.Bindings.FlatSlots;

namespace NetWasm.Wit.Bindings;

public interface IWitBindingImportSectionWriter
{
    string Generate(WitDocument document, WitWorld world);
}

public sealed class WitBindingImportSectionWriter(
    IWitCanonicalTypeResolver types,
    NetWasm.Compiler.Core.ICanonicalAbiTypeFlattener flattener,
    NetWasm.Compiler.Core.ICanonicalAbiMemoryLayoutPlanner layouts,
    IWitBindingFunctionModelBuilder models,
    IWitBindingSyntaxFormatter syntax,
    IWitFlatSlotCoercionFormatter slotCoercions,
    IWitSentHandleFinder sentHandles,
    ICodeWriterFactory writers,
    IReadOnlyList<IWitImportCancellation> asyncMethods) :
    WitBindingMethodSectionBase(
        types, flattener, layouts, models, syntax, slotCoercions, sentHandles),
    IWitBindingImportSectionWriter
{
    private readonly ICodeWriterFactory _writers = writers ??
        throw new ArgumentNullException(nameof(writers));
    // An async import has a method for each, so that a program which never cancels does not link what cancelling needs.
    private readonly IReadOnlyList<IWitImportCancellation> _asyncMethods = asyncMethods ??
        throw new ArgumentNullException(nameof(asyncMethods));

    public string Generate(WitDocument document, WitWorld world)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(world);
        var writer = _writers.Create();
        WriteImports(writer, document, world, _asyncMethods);
        return writer.Text;
    }
}
