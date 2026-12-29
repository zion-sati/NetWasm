// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

/// <summary>Every value a model holds, as text: two models are the same when their texts are.</summary>
internal static class ModelText
{
    public static string Of(object? value)
    {
        var text = new StringBuilder();
        Write(value, text);
        return text.ToString();
    }

    private static void Write(object? value, StringBuilder text)
    {
        switch (value)
        {
            case null:
                text.Append("null");
                break;
            case string or Enum or AssemblyIdentity or EntityKey:
                text.Append(value);
                break;
            case IFormattable number:
                text.Append(number.ToString(null, CultureInfo.InvariantCulture));
                break;
            case bool flag:
                text.Append(flag);
                break;
            case CliTypeIdentity type:
                text.Append(CultureInfo.InvariantCulture, $"{type.CanonicalName}/{type.StackKind}/{type.IsValueType}");
                break;
            case MethodDefinitionModel method:
                text.Append(method.Key);
                break;
            case FieldDefinitionModel field:
                text.Append(field.Key);
                break;
            case byte[] file:
                text.Append(Convert.ToHexString(file));
                break;
            case ReadOnlyMemory<byte> bytes:
                text.Append(Convert.ToHexString(bytes.Span));
                break;
            // Its items are fields, which Members does not read.
            case ITuple tuple:
                Write(Enumerable.Range(0, tuple.Length).Select(index => tuple[index]), text);
                break;
            case IEnumerable items:
                Write(items, text);
                break;
            default:
                Members(value, text);
                break;
        }
    }

    // A program's sets and dictionaries keep an order, and so do its lists; the immutable and the frozen ones have none.
    private static void Write(IEnumerable items, StringBuilder text)
    {
        var type = items.GetType();
        if (type.GetProperty("IsDefault")?.GetValue(items) is true)
        {
            text.Append("default");
            return;
        }
        var parts = items.Cast<object?>().Select(Of);
        var unordered = type.Name.StartsWith("ImmutableHashSet", StringComparison.Ordinal) || type.Name.StartsWith("ImmutableDictionary", StringComparison.Ordinal) ||
            type.Name.Contains("Frozen", StringComparison.Ordinal);
        text.Append('[').AppendJoin(", ", unordered ? parts.Order(StringComparer.Ordinal) : parts).Append(']');
    }

    // A model may have members that only some of its kind have.
    private static object? Value(PropertyInfo property, object value)
    {
        try
        {
            return property.GetValue(value);
        }
        catch (TargetInvocationException exception)
        {
            return exception.InnerException!.Message;
        }
    }

    private static void Members(object value, StringBuilder text)
    {
        text.Append(value.GetType().Name).Append('{');
        foreach (var property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (property.GetIndexParameters().Length != 0 || property.Name == "EqualityContract") continue;
            text.Append(property.Name).Append('=');
            Write(Value(property, value), text);
            text.Append("; ");
        }
        text.Append('}');
    }
}
