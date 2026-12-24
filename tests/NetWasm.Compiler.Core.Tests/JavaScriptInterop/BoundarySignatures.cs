// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

// The types and signatures a JavaScript boundary's tests use.
internal static class BoundarySignatures
{
    private static readonly AssemblyIdentity CoreLibrary = new("NetWasm.CoreLib");

    internal static readonly CliTypeIdentity Nothing = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    internal static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Octet = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    internal static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    internal static readonly CliTypeIdentity Unsupported = Named("Fixture", "Unsupported");
    internal static readonly CliTypeIdentity Subscription = Named("System.Runtime.InteropServices.JavaScript", "JSSubscription");
    internal static readonly CliTypeIdentity PlainTask = Named("System.Threading.Tasks", "Task");
    internal static readonly CliTypeIdentity PlainAction = Named("System", "Action");
    internal static readonly CliTypeIdentity View =
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(CoreLibrary, "System", "Span`1", true), [Octet]);

    internal static CliTypeIdentity TaskOf(CliTypeIdentity result) => Generic("System.Threading.Tasks", "Task`1", result);
    internal static CliTypeIdentity ActionOf(params CliTypeIdentity[] arguments) => Generic("System", $"Action`{arguments.Length}", arguments);
    internal static CliTypeIdentity FuncOf(params CliTypeIdentity[] arguments) => Generic("System", $"Func`{arguments.Length}", arguments);

    internal static MethodSignatureModel Signature(CliTypeIdentity result, params CliTypeIdentity[] parameters) => new(result, [.. parameters]);

    private static CliTypeIdentity Named(string typeNamespace, string name) => CliTypeIdentity.Named(CoreLibrary, typeNamespace, name, false);

    private static CliTypeIdentity Generic(string typeNamespace, string name, params CliTypeIdentity[] arguments) =>
        CliTypeIdentity.GenericInstantiation(Named(typeNamespace, name), [.. arguments]);
}
