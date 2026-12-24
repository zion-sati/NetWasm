// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// Which async method builders the state machine and async iterator rewrites take.
internal static class AsyncMethodBuilders
{
    private const string Namespace = "System.Runtime.CompilerServices";

    private static readonly HashSet<string> Builders =
    [
        Namespace + ".AsyncTaskMethodBuilder", Namespace + ".AsyncTaskMethodBuilder`1",
        Namespace + ".AsyncValueTaskMethodBuilder", Namespace + ".AsyncValueTaskMethodBuilder`1",
    ];

    // Whether a builder is the async iterator builder whose machines the iterator lowering takes.
    public static bool TakesIteratorBuilder(CliTypeIdentity builder) =>
        builder.FullName == Namespace + ".AsyncIteratorMethodBuilder";

    // Whether a builder is one of the task builders a state machine rewrite takes; any other (a pooling or custom
    // builder, async void's) keeps its machine.
    public static bool TakesBuilder(CliTypeIdentity builder) =>
        (builder.Shape == CliTypeShape.GenericInstantiation ? builder.ElementType!.FullName : builder.FullName) is { } name &&
        Builders.Contains(name);
}
