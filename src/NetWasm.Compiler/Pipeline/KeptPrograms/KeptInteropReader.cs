// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads what the program calls of its host, and what of it the host calls.</summary>
internal sealed class KeptInteropReader(IMethodRepository methods) : IKeptProgramPartReader
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ReachableProgram Read(ReachableProgram program, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(reader);
        return program with
        {
            JSImportMethods = reader.Many(() => _methods.GetMethod(reader.Entity())),
            WitImportMethods = reader.Many(() => _methods.GetMethod(reader.Entity())),
            NativeCallbacks = reader.Values(reader.Method, static method => method.CanonicalName),
            HostCallbacks = reader.Many(() => new HostCallbackDeclaration(reader.Entity(), reader.Int(), reader.Method())),
            JavaScriptAsyncBindings = reader.Values(() => ReadBinding(reader), static binding => binding.Method),
            JavaScriptConversions = reader.Pairs(reader.String, reader.Method),
            ProducesJavaScriptErrors = reader.Bool(),
        };
    }

    private static JavaScriptAsyncMethodBinding ReadBinding(KeptProgramReader reader) => new(
        reader.Entity(), new((JavaScriptAsyncReturnKind)reader.Int(), reader.OptionalType()), reader.Type(), reader.Method(), reader.Method(), reader.Method())
    {
        ValueTaskTaskField = reader.Optional(reader.Field),
        ValueTaskAsTask = reader.Optional(reader.Method),
        StatusField = reader.Field(),
        ResultField = reader.Optional(reader.Field),
        GetVoidResult = reader.Optional(reader.Method),
        NotifyCompletion = reader.Optional(reader.Method),
        CommandEntry = reader.Optional(() => new CommandEntryBinding(reader.Method(), reader.Method(), reader.Method())),
    };
}
