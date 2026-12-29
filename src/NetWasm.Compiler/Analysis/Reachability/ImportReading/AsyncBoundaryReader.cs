// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class AsyncBoundaryReader(IJavaScriptAsyncBindingResolver bindings, ITypeDefinitionResolver typeDefinitions)
    : IAsyncBoundaryReader
{
    private readonly IJavaScriptAsyncBindingResolver _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public JavaScriptAsyncMethodBinding? Read(ReachabilityImportRequest request, ReachabilityRequirements into)
    {
        var method = request.Method.Definition;
        // A JSExport is a boundary where the program exports it, which it does wherever a JavaScript host runs the
        // program; without one, the method is an ordinary call, which a program may make from C#.
        var isAsyncExportBoundary = request.IsOutwardBoundary;
        var asyncBinding = method.JSImport is not null || isAsyncExportBoundary
            ? _bindings.Resolve(method)
            : null;
        if (asyncBinding is not null)
        {
            into.Types.Add(_typeDefinitions.ResolveTypeIdentity(asyncBinding.TaskType).Key);
            into.ConstructedTypes.Add(asyncBinding.TaskType);
            into.AllocatedTypes.Add(asyncBinding.TaskType);
            into.Fields.Add(asyncBinding.StatusField);
            if (request.IsProcessEntryPoint && asyncBinding.CommandEntry is { } commandEntry)
            {
                into.EnqueuedMethods.Add(commandEntry.Start);
                into.EnqueuedMethods.Add(commandEntry.Callback);
                into.EnqueuedMethods.Add(commandEntry.ExitCode);
            }
            else if (request.IsProcessEntryPoint || isAsyncExportBoundary)
            {
                into.EnqueuedMethods.Add(asyncBinding.GetVoidResult ??
                    throw new InvalidOperationException("An asynchronous boundary requires task fault observation."));
            }
            if (asyncBinding.ResultField is not null)
            {
                into.Fields.Add(asyncBinding.ResultField);
            }
            if (asyncBinding.ValueTaskTaskField is not null)
            {
                into.Fields.Add(asyncBinding.ValueTaskTaskField);
            }
            if (isAsyncExportBoundary && asyncBinding.ValueTaskAsTask is not null)
            {
                into.EnqueuedMethods.Add(asyncBinding.ValueTaskAsTask);
            }
            if (isAsyncExportBoundary)
            {
                into.EnqueuedMethods.Add(asyncBinding.NotifyCompletion ??
                    throw new InvalidOperationException("An asynchronous export requires task completion notification."));
                into.Exceptions.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                into.Exceptions.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
            }
        }
        return asyncBinding;
    }
}
