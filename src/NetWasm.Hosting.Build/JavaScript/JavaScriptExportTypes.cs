// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The text of an export's TypeScript signature and types, which every generated host shares.</summary>
internal static class JavaScriptExportTypes
{
    public static string Signature(
        WorkerJavaScriptExport export,
        ImmutableArray<string> names,
        IEnumerable<string> trailing)
    {
        var parameters = export.Parameters
            .Select((type, index) =>
                $"{names[index]}: {TypeScriptType(type, allowVoid: false, export.IsNullableParameter(index))}")
            .Concat(trailing);
        return $"{JsonSerializer.Serialize(export.Name, HostingBuildJsonContext.Default.String)}({string.Join(", ", parameters)})";
    }

    /// <summary>
    /// Maps an ABI type to TypeScript. A string, array or JSObject is <c>| null</c>
    /// unless C# declares it non-nullable.
    /// </summary>
    public static string TypeScriptType(string value, bool allowVoid, bool nullable = true)
    {
        // A nullable scalar or date, "i32?", is the scalar or null.
        if (value.EndsWith('?')) return TypeScriptType(value[..^1], allowVoid: false) + " | null";
        var reference = value switch
        {
            "string" => "string",
            "object" => "object",
            "bytes" => "Uint8Array",
            "i8[]" => "Int8Array",
            "i16[]" => "Int16Array",
            "u16[]" => "Uint16Array",
            "i32[]" => "Int32Array",
            "u32[]" => "Uint32Array",
            "i64[]" => "BigInt64Array",
            "u64[]" => "BigUint64Array",
            "f32[]" => "Float32Array",
            "f64[]" => "Float64Array",
            "error" => "Error",
            "string[]" => "(string | null)[]",
            "object[]" => "(object | null)[]",
            "any[]" => "unknown[]",
            _ => null,
        };
        if (reference is not null) return nullable ? reference + " | null" : reference;
        return value switch
        {
            "void" when allowVoid => "void",
            "any" => "unknown",
            "bool" => "boolean",
            "char" => "string",
            "i64" or "u64" => "bigint",
            "i8" or "u8" or "i16" or "u16" or "i32" or "u32" or "f32" or "f64" or "i52" => "number",
            "date" => "Date",
            _ => throw new InvalidTaskInputException($"JavaScript export ABI type '{value}' is unsupported."),
        };
    }
}
