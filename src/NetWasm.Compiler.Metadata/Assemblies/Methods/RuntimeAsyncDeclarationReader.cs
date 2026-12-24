// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// Three kinds of method compile as runtime async:
// - One written so. It can run its lowered body in a method beside it (RuntimeAsyncBodies), the method itself becoming the
//   entry, where the compilation separates bodies (RuntimeAsyncBodyPlacement). Its own protected blocks stay in the body;
//   only the lowering's catch moves to the entry, which a direct await skips.
// - One Roslyn compiled to a state machine over one of the task builders: its body is its MoveNext rewritten
//   (StateMachineRewriter). A struct's method keeps the machine, which works on a copy of the struct, and so does one that
//   does not return the task: runtime async returns nothing else.
// - An async iterator's machine's (a class over the iterator builder) MoveNextAsync and DisposeAsync: MoveNextAsync's body is
//   MoveNext's rewritten, DisposeAsync's awaits it in dispose mode (AsyncIteratorBodyBuilder). Both or neither, as the
//   machine's members.
internal sealed class RuntimeAsyncDeclarationReader : IRuntimeAsyncDeclarationReader
{
    // MethodImplAttributes.Async, which .NET 11's System.Reflection.Metadata names and .NET 10's does not.
    private const MethodImplAttributes RuntimeAsyncImplementation = (MethodImplAttributes)0x2000;

    private readonly IStateMachineBuilderReader _builders;

    public RuntimeAsyncDeclarationReader(IStateMachineBuilderReader builders)
    {
        _builders = builders ?? throw new ArgumentNullException(nameof(builders));
    }

    public RuntimeAsyncDeclaration Read(AssemblyDefinitionTables tables, bool declaresValueType, MethodDefinitionHandle handle,
        CliTypeIdentity returned)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(returned);
        var method = tables.Reader.GetMethodDefinition(handle);
        if ((method.ImplAttributes & RuntimeAsyncImplementation) != 0)
        {
            return new(true, method.RelativeVirtualAddress != 0
                ? new EntityKey(tables.Identity, RuntimeAsyncBodies.Token(MetadataTokens.GetToken(handle)))
                : null, null, null);
        }
        var moveNext = !declaresValueType && tables.StateMachines.TryGetValue(handle, out var stateMachine) &&
            _builders.Read(tables.Reader, stateMachine.Machine, tables.Signatures) is { } builder &&
            AsyncMethodBuilders.MakesTask(builder, returned)
                ? new EntityKey(tables.Identity, MetadataTokens.GetToken(stateMachine.MoveNext))
                : (EntityKey?)null;
        var member = tables.Iterators.TryGetValue(handle, out var iterator) &&
            _builders.Read(tables.Reader, iterator.Machine, tables.Signatures) is { } iteratorBuilder &&
            AsyncMethodBuilders.TakesIteratorBuilder(iteratorBuilder)
                ? iterator
                : (AsyncIteratorMember?)null;
        return new(moveNext is not null || member is not null, null, moveNext, member);
    }
}
