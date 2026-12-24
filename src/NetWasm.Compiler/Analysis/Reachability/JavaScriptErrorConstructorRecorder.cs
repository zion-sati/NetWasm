// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability;

// The closure reached a method: JSException's error constructor makes the program one that builds JavaScript errors.
internal sealed class JavaScriptErrorConstructorRecorder(
    ITypeFinder types,
    IMethodRepository methods,
    IJavaScriptExportFailureRooter rooter) : IJavaScriptErrorConstructorRecorder
{
    private const string JSExceptionType = "System.Runtime.InteropServices.JavaScript.JSException";
    private static readonly string StringParameter =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false).CanonicalName;
    private static readonly string HandleParameter = CliTypeIdentity.FromStackKind(CliValueKind.I4).CanonicalName;

    private readonly ITypeFinder _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ??
        throw new ArgumentNullException(nameof(methods));
    private readonly IJavaScriptExportFailureRooter _rooter = rooter ??
        throw new ArgumentNullException(nameof(rooter));

    // Set, with _resolved, the first time a candidate is asked about.
    private EntityKey _errorConstructor;
    private bool _resolved;

    public void Record(ReachabilitySession session, MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(method);
        if (session.State.ProducesJavaScriptErrors || !IsErrorConstructor(method.Definition))
        {
            return;
        }
        session.State.ProducesJavaScriptErrors = true;
        _rooter.Root(session);
    }

    // JSException(string message, int error): its shape is checked first, so the type is looked up only for a
    // constructor that could be it.
    private bool IsErrorConstructor(MethodDefinitionModel method)
    {
        if (method.Name != ".ctor" || method.Signature.ParameterSignatureTypes is not [var message, var error] ||
            message.CanonicalName != StringParameter || error.CanonicalName != HandleParameter)
        {
            return false;
        }
        if (!_resolved)
        {
            _resolved = true;
            _errorConstructor = _types.FindType(JSExceptionType, "a JavaScript import, whose failure is an exception").Methods
                .Select(_methods.GetMethod)
                .ContractMember(candidate => candidate.Name == ".ctor" &&
                    candidate.Signature.ParameterSignatureTypes is [var first, var second] &&
                    first.CanonicalName == StringParameter && second.CanonicalName == HandleParameter,
                    JSExceptionType, ".ctor", "taking a message and a JavaScript handle")
                .Key;
        }
        return method.Key == _errorConstructor;
    }
}
