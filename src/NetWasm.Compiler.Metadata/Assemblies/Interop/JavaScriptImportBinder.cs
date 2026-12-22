// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// .NET's JSImport generator gives the method a body that binds the import through JSFunctionBinding and marks it
// [DebuggerNonUserCode]. With a JavaScript host the method is NetWasm's own import, its body set aside, when NetWasm's
// interop takes its shape; otherwise it is ordinary managed code, whose binding throws PlatformNotSupportedException, as on
// .NET's platforms without a browser. NetWasm's own [JSImport] has no body. Where no JavaScript host runs the program, as in
// a WASI component, nothing binds it: calling it throws (HostlessJavaScriptImportBodyBuilder), as a generated import's body
// does; its declaration passed the checks a bound one does, and the interop validators still check it. A body on a JSImport
// of NetWasm's own stays an error.
internal sealed class JavaScriptImportBinder : IJavaScriptImportBinder
{
    private readonly JavaScriptImportBinding _host;
    private readonly IJavaScriptImportSignatureValidator _signatures;

    public JavaScriptImportBinder(JavaScriptImportBinding host, IJavaScriptImportSignatureValidator signatures)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    }

    public InteropDeclarations Bind(InteropDeclarations declarations, bool hasBody, MethodSignatureModel signature)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(signature);
        if (declarations.Import is not { } import) return declarations;
        if (!hasBody)
        {
            return _host.BindsToHost
                ? declarations
                : declarations with { Import = null, UnboundImport = import, RequiresHost = true };
        }
        if (!declarations.IsGenerated) return declarations;
        if (!_host.BindsToHost) return declarations with { Import = null, RequiresHost = true };
        return _signatures.Validate(signature, import.MarshalAs, import.IsPromise,
            JavaScriptBoundaryShapes.StandardDelegateInvoke) is { } reason
                ? declarations with { Import = null, Declined = new("JSImport", reason) }
                : declarations with { SetsGeneratedBodyAside = true };
    }
}
