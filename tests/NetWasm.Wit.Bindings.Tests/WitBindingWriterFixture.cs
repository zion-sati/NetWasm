// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Functions;
using NetWasm.Wit.Bindings.FlatSlots;
using NetWasm.Compiler.Core;

using NetWasm.Wit.Bindings.TypeDefinitions;

namespace NetWasm.Wit.Bindings.Tests;

internal static class WitBindingWriterFixture
{
    public static IWitBindingImportSectionWriter CreateImports() =>
        CreateSections().Imports;

    public static IWitBindingExportSectionWriter CreateExports() =>
        CreateSections().Exports;

    public static IWitBindingMethodWriter Create()
    {
        var sections = CreateSections();
        return new WitBindingMethodWriter(sections.Imports, sections.Exports, CreateIntrinsics());
    }

    public static IWitBindingIntrinsicsSectionWriter CreateIntrinsics()
    {
        var syntax = new WitBindingSyntaxFormatter(new WitTypeDefinitionClassifier());
        return new WitBindingIntrinsicsSectionWriter(
            new WitCanonicalTypeResolver(),
            new CanonicalAbiMemoryLayoutPlanner(),
            syntax,
            new CodeWriterFactory());
    }

    private static (
        IWitBindingImportSectionWriter Imports,
        IWitBindingExportSectionWriter Exports) CreateSections()
    {
        var syntax = new WitBindingSyntaxFormatter(new WitTypeDefinitionClassifier());
        var types = new WitCanonicalTypeResolver();
        var flattener = new CanonicalAbiTypeFlattener();
        var signatures = new CanonicalAbiSignaturePlanner(flattener);
        var layouts = new CanonicalAbiMemoryLayoutPlanner();
        var models = new WitBindingFunctionModelBuilder(new WitCanonicalFunctionBuilder(types), signatures);
        var slotCoercions = new WitFlatSlotCoercionFormatter();
        return (
            new WitBindingImportSectionWriter(
                types,
                flattener,
                layouts,
                models,
                syntax,
                slotCoercions,
                new WitSentHandleFinder(),
                new CodeWriterFactory(),
                [new UncancellableWitImports(), new CancellableWitImports()]),
            new WitBindingExportSectionWriter(
                types,
                flattener,
                layouts,
                models,
                syntax,
                slotCoercions,
                new WitSentHandleFinder(),
                new CodeWriterFactory()));
    }
}
