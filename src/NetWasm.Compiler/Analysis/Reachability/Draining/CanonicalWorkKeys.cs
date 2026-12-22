// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

// The canonical order of the closure's queued work: smaller instantiations first, then by name.
internal static class CanonicalWorkKeys
{
    public static int ByName(MethodInstanceModel first, MethodInstanceModel second) =>
        string.CompareOrdinal(first.CanonicalName, second.CanonicalName);

    public static int RequestSize(ReachableMethodRequest request) => InstantiationSize(request.Method);

    public static int ByRequestName(ReachableMethodRequest first, ReachableMethodRequest second) =>
        ByName(first.Method, second.Method);

    public static int InstantiationSize(MethodInstanceModel method)
    {
        var size = TypeSize(method.DeclaringType);
        foreach (var argument in method.MethodArguments)
        {
            size += TypeSize(argument);
        }
        return size;
    }

    public static int TypeSize(CliTypeIdentity type)
    {
        switch (type.Shape)
        {
            case CliTypeShape.GenericInstantiation:
                var size = 1;
                foreach (var argument in type.TypeArguments)
                {
                    size += TypeSize(argument);
                }
                return size;
            case CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.ManagedByReference or
                CliTypeShape.UnmanagedPointer or CliTypeShape.Modified:
                return 1 + TypeSize(type.ElementType!);
            default:
                return 1;
        }
    }

    public static int DispatchSize((DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver) work) =>
        TypeSize(work.Receiver) + InstantiationSize(work.Declaration.Declaration);

    public static int ByDispatchName(
        (DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver) first,
        (DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver) second)
    {
        var order = string.CompareOrdinal(first.Slot.Declaration, second.Slot.Declaration);
        if (order == 0) order = first.Slot.Operation.CompareTo(second.Slot.Operation);
        if (order == 0) order = string.CompareOrdinal(first.Receiver.CanonicalName, second.Receiver.CanonicalName);
        if (order == 0) order = first.Declaration.Operation.CompareTo(second.Declaration.Operation);
        if (order == 0) order = string.CompareOrdinal(first.Declaration.Declaration.CanonicalName, second.Declaration.Declaration.CanonicalName);
        if (order == 0) order = string.CompareOrdinal(first.Declaration.Caller, second.Declaration.Caller);
        return order == 0 ? first.Declaration.IlOffset.CompareTo(second.Declaration.IlOffset) : order;
    }
}
