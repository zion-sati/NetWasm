// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

/// <summary>Mono's pairing of JSType markers with managed types.</summary>
public sealed class JavaScriptMarkerMismatchFinder : IJavaScriptMarkerMismatchFinder
{
    public string? Find(CliTypeIdentity type, string marker, Func<CliTypeIdentity, MethodSignatureModel?> invoke)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(marker);
        ArgumentNullException.ThrowIfNull(invoke);
        return Fits(type, JavaScriptMarker.Parse(marker), invoke) ? null : Expected(type, invoke);
    }

    private static bool Fits(CliTypeIdentity type, JavaScriptMarker marker, Func<CliTypeIdentity, MethodSignatureModel?> invoke)
    {
        if (JavaScriptNullable.Underlying(type) is { } underlying) type = underlying;
        if (invoke(type) is { } signature)
        {
            return marker.Name == "Function" && (marker.Arguments.IsEmpty || FitsFunction(signature, marker, invoke));
        }
        if (JavaScriptAsyncSignature.Classify(type) is { IsAsync: true } asyncReturn)
        {
            return marker is { Name: "Promise", Arguments: [var value] } &&
                (asyncReturn.ResultType is { } result
                    ? Fits(result, value, invoke)
                    : value is { Name: "Void", Arguments.IsEmpty: true });
        }
        if (JavaScriptValueArray.IsSupported(type) ||
            (JavaScriptConversion.IsHandleValue(type) && type.Shape == CliTypeShape.SzArray))
        {
            return marker is { Name: "Array", Arguments: [var item] } && Fits(type.ElementType!, item, invoke);
        }
        return marker.Arguments.IsEmpty && Simple(type).Contains(marker.Name);
    }

    // A Function lists the delegate's parameters, then its result unless it returns void.
    private static bool FitsFunction(
        MethodSignatureModel signature,
        JavaScriptMarker marker,
        Func<CliTypeIdentity, MethodSignatureModel?> invoke)
    {
        var values = signature.ParameterSignatureTypes.ToList();
        if (signature.ReturnType != CliValueKind.Void) values.Add(signature.ReturnSignatureType);
        return marker.Arguments.Length == values.Count &&
            values.Zip(marker.Arguments).All(pair => Fits(pair.First, pair.Second, invoke));
    }

    private static string[] Simple(CliTypeIdentity type) => type.CanonicalName switch
    {
        "primitive:void" => ["Void", "Discard", "DiscardNoWait"],
        "primitive:bool" => ["Boolean"],
        "primitive:char" or "primitive:string" => ["String"],
        "primitive:i8" => ["Number", "BigInt"],
        "primitive:u8" => ["BigInt"],
        "primitive:object" => ["Any"],
        _ when JavaScriptDirectImport.IsScalar(type) => ["Number"],
        _ when JavaScriptConversion.IsDate(type) => ["Date"],
        _ when JavaScriptMemoryView.IsSupported(type) || JavaScriptArraySegment.IsSupported(type) => ["MemoryView"],
        _ when type.FullName == "System.Exception" => ["Error"],
        _ when type.FullName == "System.Runtime.InteropServices.JavaScript.JSObject" => ["Object"],
        _ => [],
    };

    // The marker a type takes, for a mismatch's message.
    private static string Expected(CliTypeIdentity type, Func<CliTypeIdentity, MethodSignatureModel?> invoke)
    {
        if (JavaScriptNullable.Underlying(type) is { } underlying) type = underlying;
        if (invoke(type) is { } signature)
        {
            var values = signature.ParameterSignatureTypes.ToList();
            if (signature.ReturnType != CliValueKind.Void) values.Add(signature.ReturnSignatureType);
            return values.Count == 0 ? "Function" : $"Function<{string.Join(",", values.Select(value => Expected(value, invoke)))}>";
        }
        if (JavaScriptAsyncSignature.Classify(type) is { IsAsync: true } asyncReturn)
        {
            return $"Promise<{(asyncReturn.ResultType is { } result ? Expected(result, invoke) : "Void")}>";
        }
        if (type.Shape == CliTypeShape.SzArray && type.ElementType is { } element)
        {
            return $"Array<{Expected(element, invoke)}>";
        }
        return Simple(type) is [var first, ..] ? first : "no JSType";
    }
}
