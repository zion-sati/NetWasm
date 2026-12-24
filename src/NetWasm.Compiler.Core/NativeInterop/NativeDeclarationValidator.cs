// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;

namespace NetWasm.Compiler.Core.NativeInterop;

public sealed class NativeDeclarationValidator : INativeDeclarationValidator
{
    public void Validate(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var definition = method.Definition;
        var import = definition.NativeImport ?? throw Unsupported(method,
            "The method is not a static native declaration.");
        if (string.IsNullOrWhiteSpace(import.LibraryName) ||
            string.IsNullOrWhiteSpace(import.EntryPoint) ||
            import.LibraryName.Contains('\0') || import.EntryPoint.Contains('\0'))
        {
            throw Unsupported(method, "A native library and entry symbol must be explicitly named.");
        }
        if (import.HasWasmImportLinkage && IsReservedImportModule(import.LibraryName))
        {
            throw Unsupported(method,
                "A [WasmImportLinkage] library name cannot be a NetWasm or WASI import module.");
        }
        if (!definition.IsStatic || definition.IsAbstract || definition.HasBody ||
            definition.GenericArity != 0 || method.DeclaringType.ContainsGenericParameters ||
            method.DeclaringType.Shape == CliTypeShape.GenericInstantiation ||
            !method.MethodArguments.IsDefaultOrEmpty)
        {
            throw Unsupported(method, "Native declarations must be non-generic static extern methods.");
        }
        if (definition.JSImport is not null || definition.UnboundJSImport is not null ||
            definition.JSExport is not null ||
            definition.WitImport is not null || definition.WitExport is not null ||
            definition.WitPostReturn is not null)
        {
            throw Unsupported(method, "A native declaration cannot also be a host or component boundary.");
        }
        // Under disabled runtime marshalling [MarshalAs] has no effect, as on desktop .NET.
        if (import.IsVarArg || import.TranslatesHResult ||
            import.HasMarshalling && definition.NativeMarshalling == NativeMarshallingRules.Runtime)
        {
            throw Unsupported(method, "Native varargs and runtime marshalling are unsupported.");
        }
        // With runtime marshalling the import's stub keeps errno (NativeMarshallingStub); desktop .NET's call without it
        // throws MarshalDirectiveException.
        if ((import.Attributes & MethodImportAttributes.SetLastError) != 0 &&
            definition.NativeMarshalling == NativeMarshallingRules.Disabled)
        {
            throw Unsupported(method,
                "SetLastError on a DllImport needs runtime marshalling, which the assembly disables; use LibraryImport.");
        }
        // Winapi, Cdecl, StdCall and ThisCall are each the C ABI, as on desktop .NET's 64-bit
        // platforms (UnmanagedCallingConventions), which fail FastCall. A suppressed GC transition
        // is a promise the call may ignore, so the call keeps its own.
        var unsupported = import.UnsupportedCallingConvention ??
            (import.Attributes & MethodImportAttributes.CallingConventionMask) switch
            {
                MethodImportAttributes.CallingConventionWinApi or
                    MethodImportAttributes.CallingConventionCDecl or
                    MethodImportAttributes.CallingConventionStdCall or
                    MethodImportAttributes.CallingConventionThisCall => null,
                var convention => $"calling convention '{convention}' is not supported",
            };
        if (unsupported is not null)
        {
            throw Unsupported(method,
                $"The native import's {unsupported}; a native import is called with the C ABI: " +
                "Winapi, Cdecl, StdCall or ThisCall, with SuppressGCTransition or MemberFunction.");
        }
        // CharSet, BestFitMapping and ThrowOnUnmappableChar shape only the char and string marshalling
        // NetWasm does not have, so a signature it accepts is the same with them, as on desktop .NET.
        if ((import.Attributes & ~(MethodImportAttributes.CallingConventionMask |
            MethodImportAttributes.ExactSpelling | MethodImportAttributes.CharSetMask |
            MethodImportAttributes.BestFitMappingMask | MethodImportAttributes.ThrowOnUnmappableCharMask |
            MethodImportAttributes.SetLastError)) != 0)
        {
            throw Unsupported(method,
                "Only the C ABI with no additional native import semantics is supported.");
        }
    }

    // NetWasm's own modules and WASI interfaces are supplied by the runtime and
    // the component model, never by an application import.
    public static bool IsReservedImportModule(string module) =>
        module.StartsWith("netwasm.", StringComparison.Ordinal) ||
        module.StartsWith("netwasm:", StringComparison.Ordinal) ||
        module.StartsWith("wasi:", StringComparison.Ordinal) ||
        module.StartsWith("wasi_", StringComparison.Ordinal);

    private static CompilerException Unsupported(MethodInstanceModel method, string message) =>
        new(new(DiagnosticCode.NativeInterop, message, method.CanonicalName));
}
