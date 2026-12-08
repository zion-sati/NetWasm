// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// A [JSImport] of NetWasm's own that no JavaScript host binds (UnboundJSImport), as in a WASI component, throws
// PlatformNotSupportedException when called, as .NET's binding does on its platforms without a browser, with the
// message CoreLib's JSHost and JSObject throw there (JSBindingSupport.NoHostMessage).
internal sealed class UnboundJSImportBodyBuilder(
    ITypeFinderFactory types,
    MetadataCompilationSnapshot snapshot,
    IMethodRepository methods) : IUnboundJSImportBodyBuilder
{
    internal const string Message =
        "JavaScript interop needs a JavaScript host, which a WASI component does not have; " +
        "build with NetWasmRawWasm=true to run in one.";

    private readonly Lazy<MethodInstanceModel> _constructor = new(() =>
    {
        var exception = types.Create(snapshot).FindType("System.PlatformNotSupportedException");
        // The type declares only its three constructors; this one takes the message.
        var constructor = exception.Methods.Select(methods.GetMethod)
            .Single(static method =>
                method.Signature.ParameterSignatureTypes is [{ CanonicalName: "primitive:string" }]);
        return new(constructor, CliTypeIdentity.FromDefinition(exception), [], constructor.Signature);
    });

    public CilMethodBody Build(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.UnboundJSImport is null)
        {
            throw new ArgumentException("The method is not an unbound JavaScript import.", nameof(method));
        }
        return new(method.Definition, 1, [],
        [
            new(0, 1, CilOperation.LoadString, new CilOperand.UserString(Message)),
            new(1, 2, CilOperation.NewObject, new CilOperand.MethodInstance(_constructor.Value)),
            new(2, 3, CilOperation.Throw, new CilOperand.None()),
        ])
        {
            MethodInstance = method,
        };
    }
}
