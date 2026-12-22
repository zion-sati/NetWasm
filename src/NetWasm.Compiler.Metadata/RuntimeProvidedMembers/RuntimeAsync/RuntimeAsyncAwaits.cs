// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// The task types a runtime-async method returns and an await takes.
internal static class RuntimeAsyncAwaits
{
    internal enum ResultShape
    {
        Task,
        TaskOfResult,
        ValueTask,
        ValueTaskOfResult,
    }

    // The shape and result type of a Task or ValueTask type, or null for any other type.
    internal static (ResultShape Shape, CliTypeIdentity? Result)? Shape(CliTypeIdentity returnType)
    {
        var name = returnType.Shape == CliTypeShape.GenericInstantiation ? returnType.ElementType!.FullName : returnType.FullName;
        return name switch
        {
            "System.Threading.Tasks.Task" => (ResultShape.Task, null),
            "System.Threading.Tasks.Task`1" => (ResultShape.TaskOfResult, returnType.TypeArguments[0]),
            "System.Threading.Tasks.ValueTask" => (ResultShape.ValueTask, null),
            "System.Threading.Tasks.ValueTask`1" => (ResultShape.ValueTaskOfResult, returnType.TypeArguments[0]),
            _ => null,
        };
    }
}
