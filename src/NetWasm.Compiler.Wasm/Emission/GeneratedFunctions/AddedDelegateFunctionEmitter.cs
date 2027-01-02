// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// No target has a case of its own: each is called by the index that the delegate holds (KeptDelegateTargetEmitter).
internal sealed class AddedDelegateFunctionEmitter(IDelegateFunctionAppender functions, IKeptDelegateTargetTypeReader targets, ITargetLayout layouts) : IAddedDelegateFunctionEmitter
{
    private readonly IDelegateFunctionAppender _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly IKeptDelegateTargetTypeReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public AddedDelegateCode Emit(AddedDelegates added, IEntryLookup<string, StaticInitializerGuard> guards, IFunctionIndexResolver functions)
    {
        ArgumentNullException.ThrowIfNull(added);
        ArgumentNullException.ThrowIfNull(guards);
        ArgumentNullException.ThrowIfNull(functions);
        var called = _targets.Read(added.Invokes, PatchReserve.HotReload).Select(type => (Type: type, Bytes: WasmFunctionTypeBytes.Encode(type, _layouts.Target))).ToArray();
        var module = added.ModuleTypes.Select(static type => Convert.ToHexString(type.Span)).ToHashSet(StringComparer.Ordinal);
        var missing = called.Select(static type => type.Bytes).Where(type => module.Add(Convert.ToHexString(type))).ToImmutableArray();
        var places = added.ModuleTypes.Concat(missing.Select(static type => (ReadOnlyMemory<byte>)type))
            .Select(static (type, index) => (Type: Convert.ToHexString(type.Span), Index: index)).DistinctBy(static type => type.Type)
            .ToDictionary(static type => type.Type, static type => type.Index, StringComparer.Ordinal);
        var emitted = new List<WasmFunctionDefinition>(2 * added.Invokes.Length);
        _functions.Append(emitted, added.Invokes, new([], guards)
        {
            KeptTargetTypes = new([.. called.Select(type => new NumberedFunctionType(type.Type, places[Convert.ToHexString(type.Bytes)]))]),
        }, added.Functions, functions);
        return new([.. emitted], missing);
    }
}
