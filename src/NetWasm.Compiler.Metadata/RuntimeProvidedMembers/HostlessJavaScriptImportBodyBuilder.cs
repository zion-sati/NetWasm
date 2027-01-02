// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// NetWasm's own JSImport, where no JavaScript host runs the program, throws the PlatformNotSupportedException the core
// library's JavaScript interop throws there (JSBindingSupport.Unsupported), as .NET's JSImport does off the browser.
internal sealed class HostlessJavaScriptImportBodyBuilder(
    ITypeFinderFactory types,
    MetadataCompilationSnapshot snapshot,
    IMethodRepository methods) : IHostlessJavaScriptImportBodyBuilder
{
    private readonly Lazy<MethodInstanceModel> _unsupported = new(() =>
    {
        var support = types.Create(snapshot).FindType("System.Runtime.InteropServices.JavaScript.JSBindingSupport",
            "a [JSImport] method of a program without a JavaScript host");
        var unsupported = support.Methods.Select(methods.GetMethod)
            .ContractMember(static method => method.Name == "Unsupported" && method.Signature.ParameterTypes.IsEmpty,
                support.FullName, "Unsupported", "of no parameters");
        return new(unsupported, CliTypeIdentity.FromDefinition(support), [], unsupported.Signature);
    });

    public CilMethodBody Build(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition is not ({ HasBody: false, RequiresJavaScriptHost: true } or
            { HasBody: false, UnboundJSImport: not null }))
        {
            throw new ArgumentException("The method is not a JavaScript import without a JavaScript host.",
                nameof(method));
        }
        return new(method.Definition, 1, [],
        [
            new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(_unsupported.Value)),
            new(1, 2, CilOperation.Throw, new CilOperand.None()),
        ])
        {
            MethodInstance = method,
        };
    }
}
