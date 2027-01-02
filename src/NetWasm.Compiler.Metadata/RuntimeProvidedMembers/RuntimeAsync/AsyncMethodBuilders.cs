// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// Which async method builders the state machine and async iterator rewrites take.
internal static class AsyncMethodBuilders
{
    private const string Namespace = "System.Runtime.CompilerServices";

    // Each task builder and the task it makes.
    private static readonly Dictionary<string, string> Tasks = new(StringComparer.Ordinal)
    {
        [Namespace + ".AsyncTaskMethodBuilder"] = "System.Threading.Tasks.Task",
        [Namespace + ".AsyncTaskMethodBuilder`1"] = "System.Threading.Tasks.Task`1",
        [Namespace + ".AsyncValueTaskMethodBuilder"] = "System.Threading.Tasks.ValueTask",
        [Namespace + ".AsyncValueTaskMethodBuilder`1"] = "System.Threading.Tasks.ValueTask`1",
    };

    // Whether a builder is the async iterator builder whose machines the iterator lowering takes.
    public static bool TakesIteratorBuilder(CliTypeIdentity builder) =>
        builder.FullName == Namespace + ".AsyncIteratorMethodBuilder";

    // Whether a builder is one of the task builders a state machine rewrite takes; any other (a pooling or custom
    // builder, async void's) keeps its machine.
    public static bool TakesBuilder(CliTypeIdentity builder) => DefinitionName(builder) is { } name && Tasks.ContainsKey(name);

    // Whether a type is the task a builder TakesBuilder accepts makes. Another compiler may start a machine in a method that
    // returns something else, such as one that waits for the task itself.
    public static bool MakesTask(CliTypeIdentity builder, CliTypeIdentity type) =>
        DefinitionName(builder) is { } name && Tasks.TryGetValue(name, out var task) && DefinitionName(type) == task;

    private static string? DefinitionName(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation ? type.ElementType!.FullName : type.FullName;
}
