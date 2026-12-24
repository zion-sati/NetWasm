// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

// `s_resourceManager ?? (s_resourceManager = new ResourceManager(typeof(FxResources.<Library>.SR)))`, instruction for
// instruction: nothing else in a library stores that private field, and only .NET's build names a type FxResources.*.SR.
internal sealed class ResourceManagerTableReader(ICalledMethodResolver calledMethods, ICalleeMethodBodyReader calleeBodies) : IResourceManagerTableReader
{
    private const string TablePrefix = "FxResources.";
    private const string TableSuffix = ".SR";

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeMethodBodyReader _calleeBodies = calleeBodies ?? throw new ArgumentNullException(nameof(calleeBodies));

    public CliTypeIdentity? Read(MethodInstanceModel accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        if (!accessor.Definition.IsStatic || !_calleeBodies.TryReadMethodBody(accessor, out var body))
        {
            return null;
        }
        return body.Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).ToArray() is
            [
            { Operation: CilOperation.LoadStaticField, Operand: var loaded },
            { Operation: CilOperation.Duplicate },
            { Operation: CilOperation.BranchIfTrue, Operand: CilOperand.BranchTarget { Offset: var end } },
            { Operation: CilOperation.Pop },
            { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: var table } },
            { Operation: CilOperation.Call } type,
            { Operation: CilOperation.NewObject } create,
            { Operation: CilOperation.Duplicate },
            { Operation: CilOperation.StoreStaticField, Operand: var stored },
            { Operation: CilOperation.Return, Offset: var last },
            ] && end == last && Equals(loaded, stored) &&
            table.FullName is { } name && name.StartsWith(TablePrefix, StringComparison.Ordinal) && name.EndsWith(TableSuffix, StringComparison.Ordinal) &&
            Calls(type, "System.Type", "GetTypeFromHandle") && Calls(create, "System.Resources.ResourceManager", ".ctor")
                ? table
                : null;
    }

    private bool Calls(CilInstruction instruction, string type, string name) =>
        _calledMethods.Resolve(instruction) is { } method && method.Definition.Name == name &&
        method.DeclaringType.FullName == type && method.Definition.Signature.ParameterSignatureTypes.Length == 1;
}
