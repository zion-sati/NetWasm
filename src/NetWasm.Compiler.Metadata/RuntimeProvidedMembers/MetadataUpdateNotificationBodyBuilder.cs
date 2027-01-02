// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal sealed class MetadataUpdateNotificationBodyBuilder(IMetadataUpdateHandlerFinder handlers, MetadataCompilationSnapshot metadata,
    ITypeDefinitionResolver types, IMethodRepository methods) : IMetadataUpdateNotificationBodyBuilder
{
    internal const string Type = "System.Reflection.Metadata.MetadataUpdateNotification";
    internal const string NotifyAll = "NotifyAll";
    private const string Notify = "Notify";

    private readonly IMetadataUpdateHandlerFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly MetadataCompilationSnapshot _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public CilMethodBody? Build(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.DeclaringType.CoreLibFullName != Type || method.Definition.Name != NotifyAll) return null;
        var notify = _types.ResolveTypeIdentity(method.DeclaringType).Methods.Select(_methods.GetMethod)
            .ContractMember(static candidate => candidate.Name == Notify, Type, Notify);
        return RuntimeProvidedBody.Of(method, 1,
        [
            .. _handlers.Find(_metadata).SelectMany(handler => new[]
            {
                (CilOperation.LoadFunction, (CilOperand)new CilOperand.Entity(handler.Key)),
                (CilOperation.Call, new CilOperand.Entity(notify.Key)),
            }),
            (CilOperation.Return, new CilOperand.None()),
        ]);
    }
}
