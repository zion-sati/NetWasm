// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// The values a JSImport or JSExport passes. A JavaScript boundary passes primitive scalars, dates and their nullables
// by value, and strings, number arrays, JSObject and the objects, exceptions and reference arrays CoreLib converts as
// host handles.
public static class JavaScriptBoundaryShapes
{
    public static bool IsHostScalar(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.StackKind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or
            CliValueKind.NativeInt;
    }

    public static bool IsString(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.CanonicalName == "primitive:string";
    }

    // A JavaScript boundary also passes a date, as a Date, and either as nullable.
    public static bool IsJavaScriptScalar(CliTypeIdentity type) =>
        IsHostScalar(type) || JavaScriptConversion.IsDate(type) || JavaScriptNullable.IsSupported(type);

    public static bool IsValueArray(CliTypeIdentity type) => JavaScriptValueArray.IsSupported(type);

    public static bool IsMemoryView(CliTypeIdentity type) => JavaScriptMemoryView.IsSupported(type);

    public static bool IsJSObject(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.FullName == "System.Runtime.InteropServices.JavaScript.JSObject";
    }

    public static bool IsJSSubscription(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.FullName == "System.Runtime.InteropServices.JavaScript.JSSubscription";
    }

    public static bool IsHostObject(CliTypeIdentity type) => IsJSObject(type) || IsJSSubscription(type);

    public static bool IsReturnedHandleValue(CliTypeIdentity type) =>
        JavaScriptConversion.IsHandleValue(type) && !JavaScriptArraySegment.IsSupported(type);

    // A value an import returns. An ArraySegment's view only goes to JavaScript.
    public static bool IsHostValue(CliTypeIdentity type) =>
        IsJavaScriptScalar(type) || IsString(type) || IsValueArray(type) || IsHostObject(type) ||
        IsReturnedHandleValue(type);

    // A value that crosses as a host handle: a string, number array or JSObject, or an object, exception or array of
    // references that CoreLib converts.
    public static bool IsExportReference(CliTypeIdentity type) =>
        IsString(type) || IsValueArray(type) || IsJSObject(type) || IsReturnedHandleValue(type);

    // The Invoke signature of System.Action and System.Func, the delegates .NET's JavaScript binding generator accepts,
    // read from their type arguments; null for any other type.
    public static MethodSignatureModel? StandardDelegateInvoke(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.FullName == "System.Action" && type.Shape == CliTypeShape.Named)
            return new(CliValueKind.Void, []);
        if (type.Shape != CliTypeShape.GenericInstantiation)
            return null;
        var definition = type.ElementType!.FullName;
        var arguments = type.TypeArguments;
        if (definition == $"System.Action`{arguments.Length}")
            return new(CliTypeIdentity.FromStackKind(CliValueKind.Void), arguments);
        // A Func has its result last; no Func`0 exists.
        if (definition == $"System.Func`{arguments.Length}")
            return new(arguments[^1], arguments[..^1]);
        return null;
    }
}
