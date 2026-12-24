// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// A platform is a non-generic, non-abstract class deriving from NetWasmPlatform with a public parameterless constructor;
// under WASI it provides no timers.
internal sealed class PlatformConstructorResolver(
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols,
    IBaseTypeResolver baseTypes) : IPlatformConstructorResolver
{
    private const string PlatformBase = "System.Runtime.InteropServices.WebAssembly.NetWasmPlatform";

    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));

    public MethodInstanceModel Resolve(CliTypeIdentity platform, bool wasi)
    {
        ArgumentNullException.ThrowIfNull(platform);
        var definition = _typeDefinitions.ResolveTypeIdentity(platform);
        if (definition.IsInterface || definition.IsAbstract || definition.IsValueType || definition.GenericArity != 0)
        {
            throw InvalidPlatform.Because($"'{definition.FullName}' must be a non-generic, non-abstract class");
        }

        var providesTimers = false;
        var derives = false;
        for (CliTypeIdentity? current = platform; current is not null; current = _baseTypes.Resolve(current))
        {
            var type = _typeDefinitions.ResolveTypeIdentity(current);
            if (type.FullName == PlatformBase)
            {
                derives = true;
                break;
            }

            providesTimers |= type.Methods.Select(_methods.GetMethod).Any(method => method.Name == "get_Timers");
        }

        if (!derives)
        {
            throw InvalidPlatform.Because($"'{definition.FullName}' does not derive from NetWasmPlatform");
        }

        if (wasi && providesTimers)
        {
            throw InvalidPlatform.Because($"'{definition.FullName}' provides Timers, but a program with WASI runs its timers on the Component Model's event loop");
        }

        var constructor = definition.Methods
            .Select(_methods.GetMethod)
            .SingleOrDefault(method =>
                method.Name == ".ctor" && method.IsPublic && method.Signature.ParameterTypes.IsEmpty)
            ?? throw InvalidPlatform.Because($"'{definition.FullName}' has no public parameterless constructor");
        return _methodInstances.ResolveMethodInstance(
            constructor.Key.Assembly,
            constructor.Key.MetadataToken,
            _symbols.Format(constructor),
            0,
            new CliGenericContext([], []));
    }
}
