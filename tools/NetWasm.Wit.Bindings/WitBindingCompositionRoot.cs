// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Functions;
using NetWasm.Wit.Bindings.Aliases;
using NetWasm.Wit.Bindings.Cancellation;
using NetWasm.Wit.Bindings.FlatSlots;
using NetWasm.Wit.Bindings.TypeDefinitions;

namespace NetWasm.Wit.Bindings;

public static class WitBindingCompositionRoot
{
    public static IWitCSharpBindingGenerator Create()
    {
        var definitions = new WitTypeDefinitionClassifier();
        var syntax = new WitBindingSyntaxFormatter(definitions);
        var writers = new CodeWriterFactory();
        var canonicalTypes = new WitCanonicalTypeResolver();
        var flattener = new CanonicalAbiTypeFlattener();
        var signatures = new CanonicalAbiSignaturePlanner(flattener);
        var layouts = new CanonicalAbiMemoryLayoutPlanner();
        var models = new WitBindingFunctionModelBuilder(new WitCanonicalFunctionBuilder(canonicalTypes), signatures);
        var slotCoercions = new WitFlatSlotCoercionFormatter();
        var sentHandles = new WitSentHandleFinder();

        var imports = new WitBindingImportSectionWriter(
            canonicalTypes,
            flattener,
            layouts,
            models,
            syntax,
            slotCoercions,
            sentHandles,
            writers,
            [new UncancellableWitImports(), new CancellableWitImports()]);
        var exports = new WitBindingExportSectionWriter(
            canonicalTypes,
            flattener,
            layouts,
            models,
            syntax,
            slotCoercions,
            sentHandles,
            writers);
        var methods = new WitBindingMethodWriter(
            imports,
            exports,
            new WitBindingIntrinsicsSectionWriter(canonicalTypes, layouts, syntax, writers));
        var types = new WitTypeDeclarationWriter(
            syntax,
            writers,
            new WitAliasValidator(syntax),
            definitions);
        var marshalling = new WitCanonicalMarshallingWriter(
            new WitCanonicalMarshallingTypeSectionWriter(
                canonicalTypes,
                layouts,
                new WitCanonicalTypeReachabilityResolver(),
                syntax,
                writers,
                sentHandles));

        return new WitCSharpBindingGenerator(
            new WitWorldValidator(),
            types,
            methods,
            marshalling,
            syntax,
            writers,
            definitions);
    }
}
