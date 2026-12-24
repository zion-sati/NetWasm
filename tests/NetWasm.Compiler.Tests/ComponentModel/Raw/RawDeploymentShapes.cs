// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.ComponentModel.Raw;

// An application plan binding one interface and a runtime plan binding another, with the fakes that stand for the WIT
// document reader, the catalog and plan builders and the signature validator.
internal static class RawDeploymentShapes
{
    public static WitTypeReference.Primitive Primitive(string name) =>
        new WitTypeReference.Primitive(name);

    public static WitFunction Function(
        string name,
        ImmutableArray<WitParameter> parameters,
        WitTypeReference? result) =>
        new(name, parameters, result, new("freestanding"));
}

internal sealed record RawDeploymentFixture(
    RawDeploymentDocumentReader Documents,
    RawDeploymentCatalogBuilder Catalogs,
    RawDeploymentPlanBuilder Plans,
    RawDeploymentSignatureValidator Signatures,
    RawValidatedBindingPlan Application,
    RawValidatedBindingPlan Runtime,
    RawCanonicalImportIdentity ApplicationIdentity,
    RawCanonicalImportIdentity RuntimeIdentity)
{
    public static RawDeploymentFixture Create(
        WitFunction? applicationFunction = null,
        WitFunction? runtimeFunction = null,
        string applicationInterface = "example:application/api@1.0.0",
        string runtimeInterface = "example:runtime/api@1.0.0")
    {
        applicationFunction ??= RawDeploymentShapes.Function("zeta", [], null);
        runtimeFunction ??= RawDeploymentShapes.Function(
            "alpha",
            [new("value", RawDeploymentShapes.Primitive("u32"))],
            RawDeploymentShapes.Primitive("s32"));
        var applicationIdentity = new RawCanonicalImportIdentity(
            "cm32p2|example:application/api@1",
            "application-call");
        var runtimeIdentity = new RawCanonicalImportIdentity(
            "cm32p2|example:runtime/api@1",
            "runtime-call");
        var unknownIdentity = new RawCanonicalImportIdentity("unknown", "ignored");
        var applicationDocument = Document("application");
        var runtimeDocument = Document("runtime");
        var application = Plan(
            applicationDocument,
            applicationIdentity,
            applicationInterface,
            applicationFunction,
            [
                Signature(unknownIdentity),
                Signature(applicationIdentity),
                Signature(runtimeIdentity),
            ]);
        var runtime = Plan(
            runtimeDocument,
            runtimeIdentity,
            runtimeInterface,
            runtimeFunction,
            [Signature(runtimeIdentity)]);
        var applicationDeclaration = application.Plan.Selection.Catalog.Imports[
            applicationIdentity];
        var runtimeCatalog = runtime.Plan.Selection.Catalog with
        {
            Imports = runtime.Plan.Selection.Catalog.Imports
                .Add(applicationIdentity, applicationDeclaration),
        };
        var documents = new RawDeploymentDocumentReader(runtimeDocument);
        var catalogs = new RawDeploymentCatalogBuilder(runtimeCatalog);
        var plans = new RawDeploymentPlanBuilder(runtime.Plan);
        var signatures = new RawDeploymentSignatureValidator(runtime);
        return new(
            documents,
            catalogs,
            plans,
            signatures,
            application,
            runtime,
            applicationIdentity,
            runtimeIdentity);
    }

    private static WitDocument Document(string worldName)
    {
        var world = new WitWorld(0, worldName, $"example:{worldName}@1.0.0", [], []);
        return new([], [], [world], [], $"{{\"world\":\"{worldName}\"}}");
    }

    private static RawValidatedBindingPlan Plan(
        WitDocument document,
        RawCanonicalImportIdentity identity,
        string deploymentInterface,
        WitFunction function,
        ImmutableArray<RawCoreFunctionImportSignature> observed)
    {
        var signature = new CanonicalAbiCoreSignature(
            [],
            CliValueKind.Void,
            [],
            [],
            false,
            false);
        var memory = new CanonicalAbiMemoryLayout(0, 1, []);
        var canonical = new CanonicalAbiFunction(
            deploymentInterface,
            function.Name,
            default,
            [],
            null);
        var functionLayout = new RawWitFunctionLayout(
            function,
            new(
                WasmTarget.Wasm32,
                canonical,
                identity.Module,
                identity.Name,
                signature,
                memory,
                null));
        var layout = new RawWitImportLayout.Callable(functionLayout);
        var declaration = new RawWitImportDeclaration.Callable(
            deploymentInterface,
            deploymentInterface,
            function);
        var world = document.Worlds[0];
        var catalog = new RawWitImportCatalog(
            document,
            world,
            WasmTarget.Wasm32,
            ImmutableDictionary<RawCanonicalImportIdentity, RawWitImportDeclaration>.Empty
                .Add(identity, declaration));
        var runtimeImports = observed
            .Where(import => import.Identity != identity)
            .Select(import => import.Identity)
            .ToImmutableArray();
        var selection = new RawImportBindingSelection(
            catalog,
            [identity],
            [],
            runtimeImports);
        var plan = new RawWitBindingPlan(selection, [layout]);
        return Validate(plan, observed);
    }

    public static RawValidatedBindingPlan Validate(
        RawWitBindingPlan plan,
        ImmutableArray<RawCoreFunctionImportSignature> observed)
    {
        var runtime = observed
            .Where(import => !plan.Selection.WitImports.Contains(import.Identity))
            .ToImmutableArray();
        return new RawFinalImportSignatureValidator(new RawCliCoreSignatureProjector())
            .Validate(new(plan, [], [], observed)
            {
                RuntimeCoreImports = runtime,
            });
    }

    private static RawCoreFunctionImportSignature Signature(
        RawCanonicalImportIdentity identity) => new(identity, [], []);
}

internal sealed class RawDeploymentDocumentReader(WitDocument document) : IWitDocumentReader
{
    public string? Path { get; private set; }

    public string? World { get; private set; }

    public WitDocument Read(string witPath) => document;

    public WitDocument Read(string witPath, string? world)
    {
        Path = witPath;
        World = world;
        return document;
    }
}

internal sealed class RawDeploymentCatalogBuilder(RawWitImportCatalog catalog) :
    IRawWitImportCatalogBuilder
{
    public RawWitImportCatalog Catalog => catalog;

    public RawWitImportCatalog Build(
        WitDocument document,
        WitWorld world,
        WasmTarget target) => catalog;
}

internal sealed class RawDeploymentPlanBuilder(RawWitBindingPlan plan) :
    IRawWitBindingPlanBuilder
{
    public RawImportBindingSelectionRequest? Request { get; private set; }

    public RawWitBindingPlan Build(RawImportBindingSelectionRequest request)
    {
        Request = request;
        return plan;
    }
}

internal sealed class RawDeploymentSignatureValidator(RawValidatedBindingPlan validated) :
    IRawFinalImportSignatureValidator
{
    public RawFinalImportSignatureValidationRequest? Request { get; private set; }

    public RawValidatedBindingPlan Validate(
        RawFinalImportSignatureValidationRequest request)
    {
        Request = request;
        return validated;
    }
}

internal sealed class RawDeploymentTypeFormatter : IWitTypeIdentityFormatter
{
    public string Format(WitDocument document, WitTypeReference reference) =>
        Assert.IsType<WitTypeReference.Primitive>(reference).Name;
}

