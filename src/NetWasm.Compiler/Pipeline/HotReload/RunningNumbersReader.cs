// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class RunningNumbersReader(ISymbolSidecarReader sidecars, IManagedMethodIdentityFactory identities) : IRunningNumbersReader
{
    private readonly ISymbolSidecarReader _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));
    private readonly IManagedMethodIdentityFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public ProgramNumbers Read(KeptCompilation kept, MetadataCompilationSnapshot metadata, ITypeIdentityResolver types)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(types);
        var numbers = kept.Plans.Numbers;
        var ledger = kept.Facts.PatchLedger!;
        // An edit may have taken away a method that one before it added. Its function stays, and nothing calls it.
        var added = ledger.Functions.Select(static function => function.Method.Definition).ToHashSet();
        var defined = metadata.Methods.Where(method => added.Contains(method.Key)).ToDictionary(static method => method.Key, Name);
        return numbers with
        {
            NextAddress = ledger.NextAddress,
            // Nothing but this literal or Type object is ever placed under its name, so what follows it bounds its size.
            StaticData = numbers.StaticData.SetItems(ledger.Strings.Select(text => KeyValuePair.Create(
                new StaticDataKey(StaticDataKind.StringLiteral, new string(ImmutableCollectionsMarshal.AsArray(text.CodeUnits)!.Select(static unit => (char)unit).ToArray())),
                new StaticDataPlacement(text.Address, ledger.NextAddress - text.Address))))
                .SetItems(ledger.StaticFields.Select(static field => KeyValuePair.Create(field.Constructed is { } constructed
                    ? new StaticDataKey(StaticDataKind.ConstructedStaticField, constructed)
                    : new(StaticDataKind.StaticField, field.Field.ToString()), new StaticDataPlacement(field.Address, field.Size))))
                .SetItems(ledger.Types.Where(static type => type.TypeObject is not null).Select(type => KeyValuePair.Create(
                    new StaticDataKey(StaticDataKind.TypeObject, type.Identity.CanonicalName), new StaticDataPlacement(type.TypeObject!.Value, ledger.NextAddress - type.TypeObject.Value))))
                .SetItems(ledger.Initializers.Select(static added => KeyValuePair.Create(
                    new StaticDataKey(StaticDataKind.StaticInitializerGuard, added.GuardKey), new StaticDataPlacement(added.Guard, sizeof(int))))),
            StaticRoots = [.. numbers.StaticRoots, .. ledger.StaticFields.SelectMany(static field => field.Roots)],
            NextFunction = ledger.NextFunction,
            Filters = numbers.Filters.SetItems(ledger.Filters.Select(static filter => KeyValuePair.Create(filter.Name, filter.Number))),
            Functions = numbers.Functions
                .SetItems(ledger.Functions.Where(function => defined.ContainsKey(function.Method.Definition)).Select(function => KeyValuePair.Create(
                    WasmFunctionSymbolBuilder.MethodSymbol(function.Method.Constructed ?? defined[function.Method.Definition]), function.Index)))
                .SetItems(ledger.Dispatches.Select(static dispatch => KeyValuePair.Create(SharedVirtualDispatch.Symbol(dispatch.Declaration), dispatch.Index)))
                .SetItems(ledger.Initializers.Where(initializer => defined.ContainsKey(initializer.Constructor.Definition)).Select(initializer => KeyValuePair.Create(
                    StaticInitializerGuard.SymbolFor(initializer.Constructor.Constructed ?? defined[initializer.Constructor.Definition]), initializer.Function))),
            StackTraces = numbers.StackTraces is { } symbols ? Named(symbols, ledger.Symbols, kept.Facts.MethodSymbols!) : null,
        };

        string Name(MethodDefinitionModel method) => _identities.Create(method, types.GetTypeIdentity(method.DeclaringType)).CanonicalName;
    }

    private StackTraceNumbers Named(StackTraceNumbers symbols, PatchSymbolLedger? edits, byte[] sidecar)
    {
        var names = _sidecars.Read(sidecar).ToImmutableDictionary(static symbol => symbol.Id, static symbol => symbol.Name);
        return edits is null
            ? symbols with { Names = names }
            : new(names,
                symbols.Methods.SetItems(edits.Appended.Where(static method => method.Method.Constructed is null && method.Symbol is not null)
                    .Select(static method => KeyValuePair.Create(method.Method.Definition, method.Symbol!.Value))),
                symbols.Instances.SetItems(edits.Appended.Where(static method => method.Method.Constructed is not null && method.Symbol is not null)
                    .Select(static method => KeyValuePair.Create(method.Method.Constructed!, method.Symbol!.Value))),
                symbols.Lines.SetItems(edits.Methods.Select(static method => KeyValuePair.Create(method.Method, method))));
    }
}
