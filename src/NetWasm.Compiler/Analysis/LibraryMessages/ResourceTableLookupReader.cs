// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

// The rest of the lookup every .NET library's SR members call: `string? text = null; try { text =
// ResourceManager.GetString(resourceKey); } catch (MissingManifestResourceException) { } return text!;`. For a key the
// table has, GetString returns and the catch never runs, so what the handler does is not read; a finally would run.
internal sealed class ResourceTableLookupReader(
    ISwitchDecidedEntryFinder entries,
    ICalledMethodResolver calledMethods,
    IResourceManagerTableReader accessors) : IResourceTableLookupReader
{
    private readonly ISwitchDecidedEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IResourceManagerTableReader _accessors = accessors ?? throw new ArgumentNullException(nameof(accessors));

    public CliTypeIdentity? Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.ExceptionRegions.Any(region => region.Kind != CilExceptionRegionKind.Catch) ||
            _entries.Find(body) is not { } entry ||
            body.Instructions.Skip(entry).Where(instruction => instruction.Operation != CilOperation.Nop).Take(7).ToArray() is not
            [
            { Operation: CilOperation.LoadNull },
            { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var cleared } },
            { Operation: CilOperation.Call } accessor,
            { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } },
            { Operation: CilOperation.CallVirtual } read,
            { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var text } },
            { Operation: CilOperation.Leave, Operand: CilOperand.BranchTarget { Offset: var after } },
            ] ||
            cleared != text ||
            body.Instructions.SkipWhile(instruction => instruction.Offset != after).Where(instruction => instruction.Operation != CilOperation.Nop)
                .Take(2).ToArray() is not
                [{ Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var returned } }, { Operation: CilOperation.Return }] ||
            returned != text ||
            _calledMethods.Resolve(read) is not
            {
                Definition: { Name: "GetString", Signature.ParameterSignatureTypes.Length: 1 },
                DeclaringType.FullName: "System.Resources.ResourceManager",
            } ||
            _calledMethods.Resolve(accessor) is not { } method)
        {
            return null;
        }
        return _accessors.Read(method);
    }
}
