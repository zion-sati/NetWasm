// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Worlds;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Interop;

public interface IComponentContractResolver
{
    ComponentBoundaryContract Resolve(
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        CompilerOptions options);
}

internal sealed class ComponentContractResolver(
    IWitDocumentReader documents,
    ICanonicalAbiSignaturePlanner signatures,
    IWitCanonicalTypeResolver canonicalTypes,
    IWitManagedBindingSelector bindings,
    IWitWorldSelector worldSelector) : IComponentContractResolver
{
    private static readonly EntityKey UnboundImport = new(
        new AssemblyIdentity("<unbound-wit-import>"),
        0);

    private readonly IWitDocumentReader _documents = documents ??
        throw new ArgumentNullException(nameof(documents));
    private readonly ICanonicalAbiSignaturePlanner _signatures = signatures ??
        throw new ArgumentNullException(nameof(signatures));
    private readonly IWitCanonicalTypeResolver _canonicalTypes = canonicalTypes ??
        throw new ArgumentNullException(nameof(canonicalTypes));
    private readonly IWitManagedBindingSelector _bindings = bindings ??
        throw new ArgumentNullException(nameof(bindings));
    private readonly IWitWorldSelector _worldSelector = worldSelector ??
        throw new ArgumentNullException(nameof(worldSelector));

    public ComponentBoundaryContract Resolve(
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(options);
        if (options.WitPath is null)
        {
            if (options.WitWorld is not null)
            {
                throw Invalid("a WIT world cannot be selected without a WIT path");
            }
            return ComponentBoundaryContract.Empty;
        }

        var document = _documents.Read(options.WitPath, options.WitWorld);
        var world = _worldSelector.SelectWorld(document, options.WitWorld);
        var imports = ResolveFunctions(
                metadata,
                symbols,
                document,
                world.Imports,
                imported: true)
            .AddRange(ResolveResourceFunctions(
                metadata,
                symbols,
                document,
                world.Imports,
                CanonicalAbiFunctionKind.ImportedResourceDrop))
            .AddRange(ResolveWorldResourceDrops(metadata, symbols, document, world))
            .AddRange(ResolveResourceFunctions(
                metadata,
                symbols,
                document,
                world.Exports,
                CanonicalAbiFunctionKind.ExportedResourceNew))
            .AddRange(ResolveResourceFunctions(
                metadata,
                symbols,
                document,
                world.Exports,
                CanonicalAbiFunctionKind.ExportedResourceRep))
            .AddRange(ResolveResourceFunctions(
                metadata,
                symbols,
                document,
                world.Exports,
                CanonicalAbiFunctionKind.ExportedResourceDrop));
        var asyncExports = ImmutableArray.CreateBuilder<(string Name, EntityKey Method)>();
        var exports = ResolveFunctions(
                metadata,
                symbols,
                document,
                world.Exports,
                imported: false,
                asyncExports)
            .AddRange(ResolveResourceFunctions(
                metadata,
                symbols,
                document,
                world.Exports,
                CanonicalAbiFunctionKind.ExportedResourceDestructor));
        return new(
            world.Package,
            world.Name,
            [.. imports.OrderBy(function => function.InterfaceName, StringComparer.Ordinal)
                .ThenBy(function => function.FunctionName, StringComparer.Ordinal)],
            [.. exports.OrderBy(function => function.InterfaceName, StringComparer.Ordinal)
                .ThenBy(function => function.FunctionName, StringComparer.Ordinal)])
        {
            AsyncExports = [.. asyncExports.OrderBy(export => export.Name, StringComparer.Ordinal)],
        };
    }

    private ImmutableArray<CanonicalAbiFunction> ResolveResourceFunctions(
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        WitDocument document,
        ImmutableArray<WitWorldItem> items,
        CanonicalAbiFunctionKind kind)
    {
        var functions = ImmutableArray.CreateBuilder<CanonicalAbiFunction>();
        foreach (var item in items
                     .Where(item => item.InterfaceId is not null)
                     .OrderBy(item => item.InterfaceId))
        {
            var interfaceId = item.InterfaceId!.Value;
            var @interface = document.Interfaces[interfaceId];
            var interfaceName = item.Name;
            var coreInterfaceName = item.CoreBindingName ?? interfaceName;
            foreach (var resource in @interface.Types
                         .OrderBy(pair => pair.Value)
                         .Select(pair => document.Types[pair.Value])
                         .Where(type => type.Kind.ValueKind == System.Text.Json.JsonValueKind.String &&
                             type.Kind.GetString() == "resource"))
            {
                functions.Add(ResolveResourceFunction(
                    metadata,
                    symbols,
                    document,
                    interfaceName,
                    coreInterfaceName,
                    resource.Name!,
                    kind));
            }
        }
        return functions.ToImmutable();
    }

    // A resource the world declares itself is always imported, and its drop
    // comes from the root module.
    private ImmutableArray<CanonicalAbiFunction> ResolveWorldResourceDrops(
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        WitDocument document,
        WitWorld world) =>
        [
            .. world.Types
                .OrderBy(pair => pair.Value)
                .Select(pair => document.Types[pair.Value])
                .Where(type => type.Kind.ValueKind == System.Text.Json.JsonValueKind.String &&
                    type.Kind.GetString() == "resource")
                .Select(resource => ResolveResourceFunction(
                    metadata,
                    symbols,
                    document,
                    string.Empty,
                    string.Empty,
                    resource.Name!,
                    CanonicalAbiFunctionKind.ImportedResourceDrop)),
        ];

    private CanonicalAbiFunction ResolveResourceFunction(
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        WitDocument document,
        string interfaceName,
        string coreInterfaceName,
        string resourceName,
        CanonicalAbiFunctionKind kind)
    {
        var marker = string.Empty;
        switch (kind)
        {
            case CanonicalAbiFunctionKind.ImportedResourceDrop:
                marker = $"[resource-drop]{resourceName}";
                break;
            case CanonicalAbiFunctionKind.ExportedResourceNew:
                marker = $"[export-resource-new]{resourceName}";
                break;
            case CanonicalAbiFunctionKind.ExportedResourceRep:
                marker = $"[export-resource-rep]{resourceName}";
                break;
            case CanonicalAbiFunctionKind.ExportedResourceDrop:
                marker = $"[export-resource-drop]{resourceName}";
                break;
            case CanonicalAbiFunctionKind.ExportedResourceDestructor:
                marker = $"[resource-dtor]{resourceName}";
                break;
        }
        var imported = kind != CanonicalAbiFunctionKind.ExportedResourceDestructor;
        var matchingMethods = WitBindings(metadata).Find(imported ? WitBindingKind.Import : WitBindingKind.Export,
            interfaceName, marker);
        var candidates = _bindings.Select(metadata, matchingMethods);
        if (!imported && candidates.Length != 1)
        {
            throw Invalid(
                $"WIT resource intrinsic '{Display(interfaceName, marker)}' requires exactly one matching managed binding");
        }
        var value = _canonicalTypes.Resolve(
            document,
            new WitTypeReference.Primitive("u32"));
        var result = kind is CanonicalAbiFunctionKind.ExportedResourceNew or
            CanonicalAbiFunctionKind.ExportedResourceRep
                ? value
                : null;
        var binding = new CanonicalAbiFunction(
            interfaceName,
            marker,
            candidates.IsEmpty ? UnboundImport : candidates[0].Key,
            [new CanonicalAbiParameter("handle", value)],
            result)
        {
            CoreInterfaceName = coreInterfaceName,
            HasManagedBinding = !candidates.IsEmpty,
            Kind = kind,
            ResourceName = resourceName,
        };
        ValidateCanonicalSignatures(
            binding,
            imported ? matchingMethods : candidates,
            symbols,
            imported
                ? CanonicalAbiDirection.LoweredImport
                : CanonicalAbiDirection.LiftedExport);
        return binding;
    }

    private ImmutableArray<CanonicalAbiFunction> ResolveFunctions(
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        WitDocument document,
        ImmutableArray<WitWorldItem> items,
        bool imported,
        ImmutableArray<(string Name, EntityKey Method)>.Builder? asyncExports = null)
    {
        var functions = ImmutableArray.CreateBuilder<CanonicalAbiFunction>();
        foreach (var item in items)
        {
            if (item.Function is not null)
            {
                if (ResolveFunction(
                    metadata,
                    symbols,
                    document,
                    string.Empty,
                    string.Empty,
                    item.Function,
                    imported,
                    asyncExports) is { } worldFunction)
                {
                    functions.Add(worldFunction);
                }

                continue;
            }
            var @interface = document.Interfaces[item.InterfaceId!.Value];
            var interfaceName = item.Name;
            var coreInterfaceName = item.CoreBindingName ?? interfaceName;
            foreach (var function in @interface.Functions)
            {
                if (ResolveFunction(
                    metadata,
                    symbols,
                    document,
                    interfaceName,
                    coreInterfaceName,
                    function,
                    imported,
                    asyncExports) is { } interfaceFunction)
                {
                    functions.Add(interfaceFunction);
                }
            }
        }
        return functions
            .OrderBy(function => function.InterfaceName, StringComparer.Ordinal)
            .ThenBy(function => function.FunctionName, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    private void BindAsyncExport(
        MetadataCompilationSnapshot metadata,
        string name,
        ImmutableArray<(string Name, EntityKey Method)>.Builder exports)
    {
        var index = WitBindings(metadata);
        var lifts = _bindings.Select(metadata,
            index.Find(WitBindingKind.ComponentLift, string.Empty, name));
        if (lifts.IsEmpty)
        {
            return;
        }
        if (lifts.Length > 1)
        {
            throw Invalid(
                $"component export '{name}' has conflicting managed bindings in " +
                string.Join(", ", lifts.Select(method => method.Key.Assembly.Name)));
        }

        var lift = lifts[0].Key;
        exports.Add((name, lift));
        var callback = "[callback]" + name;
        foreach (var method in index.Find(WitBindingKind.ComponentLift, string.Empty, callback))
        {
            if (method.Key.Assembly == lift.Assembly)
            {
                exports.Add((callback, method.Key));
            }
        }
    }

    private CanonicalAbiFunction? ResolveFunction(
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        WitDocument document,
        string interfaceName,
        string coreInterfaceName,
        WitFunction function,
        bool imported,
        ImmutableArray<(string Name, EntityKey Method)>.Builder? asyncExports)
    {
        var matchingMethods = WitBindings(metadata).Find(imported ? WitBindingKind.Import : WitBindingKind.Export,
            interfaceName, function.Name);
        // An async func is bound through its canonical forms: an import's
        // [ComponentBuiltIn] `[async-lower]` call, an export's [ComponentExport]
        // `[async-lift]` start and callback, which wit-component checks against
        // the world. A synchronous WitImport or WitExport cannot bind one.
        if (function.Kind.Name.StartsWith("async", StringComparison.Ordinal))
        {
            if (matchingMethods.IsEmpty)
            {
                if (asyncExports is not null)
                {
                    BindAsyncExport(metadata, "[async-lift]" + Display(interfaceName, function.Name), asyncExports);
                }
                return null;
            }

            throw Invalid(
                $"the asynchronous WIT function '{function.Name}' in " +
                (interfaceName.Length == 0 ? "the world" : $"interface '{interfaceName}'") +
                $" cannot have a synchronous {(imported ? "WitImport" : "WitExport")}; regenerate its bindings");
        }
        var candidates = _bindings.Select(metadata, matchingMethods);
        if (!imported && candidates.Length != 1)
        {
            throw Invalid(
                $"WIT export '{Display(interfaceName, function.Name)}' requires exactly one matching managed binding");
        }
        var method = candidates.IsEmpty ? null : candidates[0];
        var parameters = function.Parameters.Select(parameter =>
            new CanonicalAbiParameter(
                parameter.Name,
                _canonicalTypes.Resolve(document, parameter.Type)))
            .ToImmutableArray();
        var result = function.Result is null
            ? null
            : _canonicalTypes.Resolve(document, function.Result);
        var binding = new CanonicalAbiFunction(
            interfaceName,
            function.Name,
            method?.Key ?? UnboundImport,
            parameters,
            result)
        {
            CoreInterfaceName = coreInterfaceName,
            HasManagedBinding = method is not null,
        };
        ValidateCanonicalSignatures(
            binding,
            imported ? matchingMethods : candidates,
            symbols,
            imported
                ? CanonicalAbiDirection.LoweredImport
                : CanonicalAbiDirection.LiftedExport);
        if (!imported)
        {
            var postReturns = _bindings.Select(metadata,
                WitBindings(metadata).Find(WitBindingKind.PostReturn, interfaceName, function.Name));
            if (postReturns.Length > 1)
            {
                throw Invalid(
                    $"WIT export '{Display(interfaceName, function.Name)}' has multiple post-return bindings");
            }
            if (postReturns.Length == 1)
            {
                ValidatePostReturnSignature(
                    binding,
                    postReturns[0],
                    symbols.Format(postReturns[0]));
                binding = binding with { PostReturnMethod = postReturns[0].Key };
            }
        }
        return binding;
    }

    private void ValidateCanonicalSignatures(
        CanonicalAbiFunction function,
        ImmutableArray<MethodDefinitionModel> methods,
        ISymbolFormatter symbols,
        CanonicalAbiDirection direction)
    {
        foreach (var method in methods)
        {
            ValidateCanonicalSignature(
                function,
                method,
                symbols.Format(method),
                direction);
        }
    }

    private void ValidateCanonicalSignature(
        CanonicalAbiFunction function,
        MethodDefinitionModel method,
        string methodName,
        CanonicalAbiDirection direction)
    {
        var expected = _signatures.Plan(function, direction);
        var parameters = expected.Parameters.Select(NormalizeAddress).ToArray();
        var result = NormalizeAddress(expected.Result);
        if (!method.Signature.ParameterTypes.AsSpan().SequenceEqual(parameters) ||
            method.Signature.ReturnType != result)
        {
            throw Invalid(
                $"WIT function '{Display(function.InterfaceName, function.FunctionName)}' requires canonical core signature ({string.Join(", ", parameters)}) -> {result}",
                methodName);
        }
    }

    private void ValidatePostReturnSignature(
        CanonicalAbiFunction function,
        MethodDefinitionModel method,
        string methodName)
    {
        var expected = CanonicalAbiSignaturePlanner
            .PostReturnParameters(_signatures.Plan(
                function,
                CanonicalAbiDirection.LiftedExport))
            .Select(NormalizeAddress)
            .ToArray();
        if (!method.Signature.ParameterTypes.AsSpan().SequenceEqual(expected) ||
            method.Signature.ReturnType != CliValueKind.Void)
        {
            throw Invalid(
                $"WIT post-return '{Display(function.InterfaceName, function.FunctionName)}' requires canonical core signature ({string.Join(", ", expected)}) -> Void",
                methodName);
        }
    }

    private static CliValueKind NormalizeAddress(CliValueKind kind) =>
        kind == CliValueKind.ManagedAddress ? CliValueKind.NativeInt : kind;

    private static string Display(string interfaceName, string functionName) =>
        interfaceName.Length == 0 ? functionName : $"{interfaceName}#{functionName}";

    private static CompilerException Invalid(string message, string? method = null) =>
        new(new CompilerDiagnostic(DiagnosticCode.ComponentContract, message, method));

    // The methods each WIT function binds to, found once per compile instead of scanning every
    // method for every function.
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<MetadataCompilationSnapshot, WitBindingIndex>
        _witBindings = new();

    private WitBindingIndex WitBindings(MetadataCompilationSnapshot metadata) =>
        _witBindings.GetValue(metadata, static snapshot => new(snapshot.Methods));

    private enum WitBindingKind
    {
        Import,
        Export,
        PostReturn,
        ComponentLift,
    }

    // Methods by binding kind, interface and function, in metadata order.
    private sealed class WitBindingIndex
    {
        private readonly Dictionary<(WitBindingKind Kind, string? Interface, string? Function), ImmutableArray<MethodDefinitionModel>.Builder>
            _methods = [];

        public WitBindingIndex(ImmutableArray<MethodDefinitionModel> methods)
        {
            foreach (var method in methods)
            {
                // A built-in is part of the canonical ABI, not a binding of a world function.
                if (method.WitImport is { IsCanonicalBuiltIn: false } import) Add(WitBindingKind.Import, import.InterfaceName, import.FunctionName, method);
                if (method.WitExport is { IsComponentLift: false } export) Add(WitBindingKind.Export, export.InterfaceName, export.FunctionName, method);
                if (method.WitExport is { IsComponentLift: true } lift) Add(WitBindingKind.ComponentLift, lift.InterfaceName, lift.FunctionName, method);
                if (method.WitPostReturn is { } postReturn)
                    Add(WitBindingKind.PostReturn, postReturn.InterfaceName, postReturn.FunctionName, method);
            }
        }

        internal ImmutableArray<MethodDefinitionModel> Find(WitBindingKind kind, string? @interface, string? function) =>
            _methods.TryGetValue((kind, @interface, function), out var found) ? found.ToImmutable() : [];

        private void Add(WitBindingKind kind, string? @interface, string? function, MethodDefinitionModel method)
        {
            if (!_methods.TryGetValue((kind, @interface, function), out var list))
                _methods[(kind, @interface, function)] = list = ImmutableArray.CreateBuilder<MethodDefinitionModel>();
            list.Add(method);
        }
    }
}
