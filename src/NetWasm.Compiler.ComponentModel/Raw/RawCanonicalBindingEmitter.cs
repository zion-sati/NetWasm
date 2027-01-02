// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// Emits each callable import's canonical-ABI lifting and lowering as
/// specialized JavaScript, so the host runs no generic interpreter. The code
/// calls the helpers in raw-adapter-runtime.mjs and follows the canonical ABI
/// as that interpreter did: arguments lift before owned handles transfer, a
/// result's resources register before its sequences allocate, and a failed
/// lowering frees and releases what it took.
/// </summary>
internal sealed class RawCanonicalBindingEmitter
{
    private readonly bool _wasm64;
    private readonly RawAdapterValueLayoutPlanner _layouts;
    private readonly RawAdapterValueFlattener _flattener;
    private readonly StringBuilder _functions = new();
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
    private int _next;

    public RawCanonicalBindingEmitter(bool wasm64)
    {
        _wasm64 = wasm64;
        _layouts = new RawAdapterValueLayoutPlanner(wasm64 ? 8 : 4);
        _flattener = new RawAdapterValueFlattener(wasm64 ? 8 : 4);
    }

    /// <summary>The shared lifting and lowering functions the emitted bindings call.</summary>
    public string Functions => _functions.ToString();

    private string Zero => _wasm64 ? "0n" : "0";

    /// <summary>Emits <c>function bindCallable{index}(host)</c> for one callable binding plan.</summary>
    public string EmitCallable(int index, JsonElement binding)
    {
        var provider = binding.GetProperty("provider");
        var parameters = binding.GetProperty("parameters").EnumerateArray()
            .Select(parameter => RawAdapterValueType.Read(parameter.GetProperty("type")))
            .ToImmutableArray();
        var result = RawAdapterValueType.ReadOptional(binding.GetProperty("result"));
        var signature = binding.GetProperty("canonicalSignature");
        var arity = signature.GetProperty("parameters").GetArrayLength();
        var indirectParameters = signature.GetProperty("indirectParameters").GetBoolean();
        // Without a result there is no return area to write.
        var indirectResult = result is not null && signature.GetProperty("indirectResult").GetBoolean();
        var flatParameters = signature.GetProperty("flatParameters").EnumerateArray()
            .Select(value => value.GetString()!).ToImmutableArray();
        var asynchronous = binding.TryGetProperty("asynchronous", out var lowering) && lowering.GetBoolean();
        var arguments = Enumerable.Range(0, arity).Select(argument => $"a{Int(argument)}").ToArray();

        var source = new StringBuilder();
        source.Append("function bindCallable").Append(Int(index)).AppendLine("(host) {");
        source.Append("  const invoke = ").Append(Provider(provider)).AppendLine(";");
        source.Append("  return function (").Append(string.Join(", ", arguments)).AppendLine(") {");
        source.AppendLine("    const memory = host.memory();");
        source.AppendLine("    const store = host.store();");
        if (indirectResult)
        {
            var layout = _layouts.Layout(result!);
            source.Append("    const out = rcIndex(memory, ").Append(arguments[^1]).Append(", ")
                .Append(Int(layout.Alignment)).Append(", ").Append(Int(layout.Size)).AppendLine(");");
        }

        var lifted = parameters.Any(HoldsResource);
        source.AppendLine(lifted
            ? "    const lift = rcLiftTransaction(host, store);"
            : "    const lift = undefined;");
        var names = new List<string>(parameters.Length);
        if (indirectParameters)
        {
            var tuple = RawAdapterValueType.Tuple(parameters);
            var layout = _layouts.Layout(tuple);
            source.Append("    const parameters = ").Append(Reader(tuple))
                .Append("(memory, rcIndex(memory, a0, ").Append(Int(layout.Alignment)).Append(", ")
                .Append(Int(layout.Size)).AppendLine("), lift, host);");
            names.AddRange(parameters.Select((_, parameter) => $"parameters[{Int(parameter)}]"));
        }
        else
        {
            var slots = new Queue<Slot>(flatParameters.Select((core, slot) => new Slot(arguments[slot], core)));
            for (var parameter = 0; parameter < parameters.Length; parameter++)
            {
                var expected = _flattener.Flatten(parameters[parameter]);
                if (!slots.Take(expected.Length).Select(slot => slot.Core).SequenceEqual(expected))
                {
                    throw new InvalidOperationException("raw adapter flat parameters disagree with their types");
                }
                source.Append("    const p").Append(Int(parameter)).Append(" = ")
                    .Append(LiftFlat(parameters[parameter], slots)).AppendLine(";");
                names.Add($"p{Int(parameter)}");
            }
            if (slots.Count != 0) throw new InvalidOperationException("raw adapter flat parameters disagree with their types");
        }
        if (lifted) source.AppendLine("    lift.commit();");

        var call = $"invoke({string.Join(", ", names)})";
        if (asynchronous)
        {
            // The provider's value, or the promise of one, reaches the guest's return area
            // now or when the subtask returns.
            var start = result?.Kind == CanonicalAbiTypeKind.Result
                ? $"rcSettleResult(() => {call}, {Bool(result.Ok is not null)}, {Bool(result.Error is not null)})"
                : call;
            source.Append("    return host.componentModel.callAsync(() => ").Append(start).Append(", ");
            if (result is null)
            {
                source.AppendLine("() => undefined);");
            }
            else
            {
                source.AppendLine("value => {");
                EmitLowering(source, result, true);
                source.AppendLine("    });");
            }
        }
        else if (result is null)
        {
            source.Append("    ").Append(call).AppendLine(";");
            source.AppendLine("    return undefined;");
        }
        else
        {
            if (result.Kind == CanonicalAbiTypeKind.Result)
            {
                // A provider returns a result, or its ok payload, and throws its error.
                source.AppendLine("    let value;");
                source.Append("    try { value = rcResultValue(").Append(call).Append(", ")
                    .Append(Bool(result.Ok is not null)).AppendLine("); }");
                source.Append("    catch (error) { value = rcTaggedResult(\"err\", ").Append(Bool(result.Error is not null))
                    .AppendLine(", rcErrorPayload(error)); }");
            }
            else
            {
                source.Append("    const value = ").Append(call).AppendLine(";");
            }
            EmitLowering(source, result, indirectResult);
        }
        source.AppendLine("  };");
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>
    /// Emits <c>function bindCallable{index}(host)</c> for a stream or future built-in: the
    /// host's Component Model performs it with the element codec of the binding's type.
    /// </summary>
    public string EmitPayload(int index, JsonElement binding)
    {
        var type = RawAdapterValueType.Read(binding.GetProperty("type"));
        var family = type.Kind switch
        {
            CanonicalAbiTypeKind.Stream => "stream",
            CanonicalAbiTypeKind.Future => "future",
            _ => throw new InvalidOperationException("raw adapter payload built-in needs a stream or future type"),
        };
        var (parameters, operation) = (binding.GetProperty("operation").GetString(), family) switch
        {
            ("new", _) => ("", "new(codec)"),
            ("read", "stream") => ("a0, a1, a2", "read(codec, a0, a1, a2)"),
            ("write", "stream") => ("a0, a1, a2", "write(codec, a0, a1, a2)"),
            ("read", _) => ("a0, a1", "read(codec, a0, a1)"),
            ("write", _) => ("a0, a1", "write(codec, a0, a1)"),
            ("cancel-read", "stream") => ("a0", "cancelRead(a0)"),
            ("cancel-write", "stream") => ("a0", "cancelWrite(a0)"),
            ("drop-readable", _) => ("a0", "dropReadable(a0)"),
            ("drop-writable", _) => ("a0", "dropWritable(a0)"),
            var (name, _) => throw new InvalidOperationException($"raw adapter payload operation '{name}' is unsupported"),
        };
        var source = new StringBuilder();
        source.Append("function bindCallable").Append(Int(index)).AppendLine("(host) {");
        source.Append("  const codec = ").Append(Codec(type.Element)).AppendLine("(host);");
        source.Append("  const operations = host.componentModel.").Append(family).AppendLine(";");
        source.Append("  return function (").Append(parameters).Append(") { return operations.")
            .Append(operation).AppendLine("; };");
        source.AppendLine("}");
        return source.ToString();
    }

    // codecN(host): how a stream's or future's elements of one type move through memory.
    private string Codec(RawAdapterValueType? element)
    {
        var type = element ?? new RawAdapterValueType { Kind = CanonicalAbiTypeKind.Unit };
        return Shared("codec", type, name =>
        {
            var layout = _layouts.Layout(type);
            var bytes = type.Underlying.Kind == CanonicalAbiTypeKind.U8;
            var body = new StringBuilder();
            body.Append("function ").Append(name).AppendLine("(host) {");
            body.Append("  return Object.freeze({ size: ").Append(Int(layout.Size)).Append(", align: ")
                .Append(Int(layout.Alignment)).Append(", bytes: ").Append(Bool(bytes)).AppendLine(",");
            body.AppendLine("    lift: (memory, index) => {");
            if (HoldsResource(type))
            {
                body.AppendLine("      const lift = rcLiftTransaction(host, host.store());");
                body.Append("      const value = ").Append(Read(type, "index")).AppendLine(";");
                body.AppendLine("      lift.commit();");
                body.AppendLine("      return value;");
            }
            else
            {
                body.AppendLine("      const lift = undefined;");
                body.Append("      return ").Append(Read(type, "index")).AppendLine(";");
            }
            body.AppendLine("    },");
            body.AppendLine("    lower: (memory, index, value) => {");
            var lowering = new StringBuilder();
            lowering.AppendLine("    const store = host.store();");
            lowering.AppendLine("    const out = index;");
            EmitLowering(lowering, type, true);
            body.Append(lowering.ToString().Replace("\n    ", "\n      ", StringComparison.Ordinal)
                .Insert(0, "  "));
            body.AppendLine("    },");
            body.AppendLine("  });");
            body.AppendLine("}");
            return body.ToString();
        });
    }

    private void EmitLowering(StringBuilder source, RawAdapterValueType result, bool indirect)
    {
        var flat = indirect ? 0 : _flattener.Flatten(result).Length;
        if (!indirect && flat > 1)
        {
            throw new InvalidOperationException("raw adapter flat results carry more than one core value");
        }
        var transactional = HoldsResource(result) || result.Allocates;
        var indent = transactional ? "      " : "    ";
        if (transactional)
        {
            source.Append("    const tx = rcLowerTransaction(host, memory, store, ").Append(Bool(_wasm64)).AppendLine(");");
            source.AppendLine("    try {");
        }
        else
        {
            source.AppendLine("    const tx = undefined;");
        }
        source.Append(indent).Append("const plan = ").Append(Plan(result, "value")).AppendLine(";");
        if (transactional) source.Append(indent).AppendLine("tx.register();");
        if (result.Allocates) source.Append(indent).Append(Materializer(result)).AppendLine("(memory, plan, tx);");
        string returned;
        if (indirect)
        {
            source.Append(indent).Append(Write(result, "out", "plan")).AppendLine();
            returned = "undefined";
        }
        else
        {
            returned = flat == 0 ? "undefined" : FlatResult(result, "plan");
        }
        if (transactional)
        {
            source.Append(indent).Append("const core = ").Append(returned).AppendLine(";");
            source.Append(indent).AppendLine("tx.commit();");
            source.Append(indent).AppendLine("return core;");
            source.AppendLine("    } catch (error) {");
            source.AppendLine("      tx.rollback(error);");
            source.AppendLine("    }");
        }
        else
        {
            source.Append("    return ").Append(returned).AppendLine(";");
        }
    }

    private static string Provider(JsonElement provider)
    {
        var interfaceName = Json(provider.GetProperty("interface").GetString()!);
        var name = Json(provider.GetProperty("javascriptName").GetString()!);
        var kind = provider.GetProperty("functionKind").GetString();
        if (kind == "freestanding") return $"rcFunction(host.providers, {interfaceName}, {name})";
        var resource = provider.GetProperty("resourceJavaScriptName");
        if (resource.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException("raw adapter resource provider has no JavaScript class");
        }
        var resourceName = Json(resource.GetString()!);
        return kind switch
        {
            "constructor" when name == resourceName => $"rcConstructor(host.providers, {interfaceName}, {resourceName})",
            "static" => $"rcStatic(host.providers, {interfaceName}, {resourceName}, {name})",
            "method" => $"rcMethod(host.providers, {interfaceName}, {resourceName}, {name})",
            _ => throw new InvalidOperationException($"raw adapter provider kind '{kind}' is unsupported"),
        };
    }

    // Lifting flat core values, which a WebAssembly call has already typed.
    private string LiftFlat(RawAdapterValueType type, Queue<Slot> slots)
    {
        switch (type.Kind)
        {
            case CanonicalAbiTypeKind.Unit: return "undefined";
            case CanonicalAbiTypeKind.Bool: return $"({slots.Dequeue().Name} !== 0)";
            case CanonicalAbiTypeKind.S8: return $"({slots.Dequeue().Name} << 24 >> 24)";
            case CanonicalAbiTypeKind.U8: return $"({slots.Dequeue().Name} & 0xff)";
            case CanonicalAbiTypeKind.S16: return $"({slots.Dequeue().Name} << 16 >> 16)";
            case CanonicalAbiTypeKind.U16: return $"({slots.Dequeue().Name} & 0xffff)";
            case CanonicalAbiTypeKind.S32: return $"({slots.Dequeue().Name} | 0)";
            case CanonicalAbiTypeKind.U32: return $"({slots.Dequeue().Name} >>> 0)";
            case CanonicalAbiTypeKind.S64: return $"BigInt.asIntN(64, {slots.Dequeue().Name})";
            case CanonicalAbiTypeKind.U64: return $"BigInt.asUintN(64, {slots.Dequeue().Name})";
            case CanonicalAbiTypeKind.F32: return $"Math.fround({slots.Dequeue().Name})";
            case CanonicalAbiTypeKind.F64: return slots.Dequeue().Name;
            case CanonicalAbiTypeKind.Character: return $"rcCharacter({slots.Dequeue().Name} >>> 0)";
            case CanonicalAbiTypeKind.Alias: return LiftFlat(type.Element!, slots);
            case CanonicalAbiTypeKind.Text:
                return $"rcReadText(memory, {slots.Dequeue().Name}, {slots.Dequeue().Name})";
            case CanonicalAbiTypeKind.List:
                return type.Element!.Underlying.Kind == CanonicalAbiTypeKind.U8
                    ? $"rcReadBytes(memory, {slots.Dequeue().Name}, {slots.Dequeue().Name})"
                    : $"{ListReader(type)}(memory, {slots.Dequeue().Name}, {slots.Dequeue().Name}, lift, host)";
            case CanonicalAbiTypeKind.Record:
                return "{ " + string.Join(", ", type.Fields.Select(field =>
                    $"{Json(field.JavaScriptName!)}: {LiftFlat(field.Type, slots)}")) + " }";
            case CanonicalAbiTypeKind.Tuple:
                return "[" + string.Join(", ", type.Fields.Select(field => LiftFlat(field.Type, slots))) + "]";
            case CanonicalAbiTypeKind.Option or CanonicalAbiTypeKind.Result or CanonicalAbiTypeKind.Variant:
                {
                    var count = 1 + _flattener.JoinedSlots(type.SelectionTypes).Length;
                    var values = Enumerable.Range(0, count).Select(_ => slots.Dequeue().Name);
                    return $"{FlatVariantLifter(type)}(memory, lift, host, {string.Join(", ", values)})";
                }
            case CanonicalAbiTypeKind.Enum: return $"rcEnumCase({Names(type.Cases.Select(item => item.Name))}, {slots.Dequeue().Name} >>> 0)";
            case CanonicalAbiTypeKind.Flags:
                {
                    var words = _flattener.Flatten(type).Select(_ => $"{slots.Dequeue().Name} >>> 0");
                    return $"rcFlags({Names(type.Flags)}, [{string.Join(", ", words)}])";
                }
            case CanonicalAbiTypeKind.OwnedResource: return $"lift.own({Int(type.ResourceType)}, {slots.Dequeue().Name} >>> 0)";
            case CanonicalAbiTypeKind.Stream: return $"host.componentModel.liftStream({slots.Dequeue().Name} >>> 0)";
            case CanonicalAbiTypeKind.Future: return $"host.componentModel.liftFuture({slots.Dequeue().Name} >>> 0)";
            default: return $"lift.borrow({Int(type.ResourceType)}, {slots.Dequeue().Name} >>> 0)"; // A borrowed resource.
        }
    }

    // liftN(memory, lift, discriminant, ...joined slots) for an option, result or variant.
    private string FlatVariantLifter(RawAdapterValueType type) => Shared("lift", type, name =>
    {
        var caseTypes = type.SelectionTypes;
        var joined = _flattener.JoinedSlots(caseTypes);
        var slotNames = joined.Select((_, slot) => $"s{Int(slot)}").ToArray();
        var body = new StringBuilder();
        body.Append("function ").Append(name).Append("(memory, lift, host, d")
            .Append(string.Concat(slotNames.Select(slot => ", " + slot))).AppendLine(") {");
        body.AppendLine("  switch (d >>> 0) {");
        for (var index = 0; index < caseTypes.Length; index++)
        {
            string? payload = null;
            if (caseTypes[index] is { } caseType)
            {
                var caseSlots = _flattener.Flatten(caseType);
                var slots = new Queue<Slot>(caseSlots.Select((core, slot) =>
                    new Slot(Coerce(slotNames[slot], joined[slot], core), core)));
                payload = LiftFlat(caseType, slots);
            }
            body.Append("    case ").Append(Int(index)).Append(": return ")
                .Append(Selected(type, index, payload)).AppendLine(";");
        }
        body.AppendLine("    default: throw new TypeError(\"raw canonical variant discriminant is invalid\");");
        body.AppendLine("  }");
        body.AppendLine("}");
        return body.ToString();
    });

    internal static string Coerce(string value, string joined, string selected) => (joined, selected) switch
    {
        _ when joined == selected => value,
        ("i32", "f32") => $"rcF32FromI32({value})",
        ("i64", "i32") => $"rcI32FromI64({value})",
        ("i64", "f32") => $"rcF32FromI64({value})",
        ("i64", "f64") => $"rcF64FromI64({value})",
        ("f64", "f32") => $"Math.fround({value})",
        _ => throw new InvalidOperationException($"raw adapter cannot coerce {joined} to {selected}"),
    };

    // A lifted option, result or variant case: none is undefined unless options nest.
    private static string Selected(RawAdapterValueType type, int index, string? payload)
    {
        if (type.IsUntaggedOption)
        {
            return index == 0 ? "undefined" : payload!;
        }
        var tag = type.Kind switch
        {
            CanonicalAbiTypeKind.Option => index == 0 ? "none" : "some",
            CanonicalAbiTypeKind.Result => index == 0 ? "ok" : "err",
            _ => type.Cases[index].Name,
        };
        return payload is null ? $"{{ tag: {Json(tag)} }}" : $"{{ tag: {Json(tag)}, val: {payload} }}";
    }

    // An expression reading a value of `type` at byte `index` of linear memory.
    private string Read(RawAdapterValueType type, string index) => type.Kind switch
    {
        CanonicalAbiTypeKind.Unit => "undefined",
        CanonicalAbiTypeKind.Bool => $"(rcView(memory).getUint8({index}) !== 0)",
        CanonicalAbiTypeKind.S8 => $"rcView(memory).getInt8({index})",
        CanonicalAbiTypeKind.U8 => $"rcView(memory).getUint8({index})",
        CanonicalAbiTypeKind.S16 => $"rcView(memory).getInt16({index}, true)",
        CanonicalAbiTypeKind.U16 => $"rcView(memory).getUint16({index}, true)",
        CanonicalAbiTypeKind.S32 => $"rcView(memory).getInt32({index}, true)",
        CanonicalAbiTypeKind.U32 => $"rcView(memory).getUint32({index}, true)",
        CanonicalAbiTypeKind.S64 => $"rcView(memory).getBigInt64({index}, true)",
        CanonicalAbiTypeKind.U64 => $"rcView(memory).getBigUint64({index}, true)",
        CanonicalAbiTypeKind.F32 => $"rcView(memory).getFloat32({index}, true)",
        CanonicalAbiTypeKind.F64 => $"rcView(memory).getFloat64({index}, true)",
        CanonicalAbiTypeKind.Character => $"rcCharacter(rcView(memory).getUint32({index}, true))",
        CanonicalAbiTypeKind.Alias => Read(type.Element!, index),
        CanonicalAbiTypeKind.OwnedResource => $"lift.own({Int(type.ResourceType)}, rcView(memory).getUint32({index}, true))",
        CanonicalAbiTypeKind.BorrowedResource => $"lift.borrow({Int(type.ResourceType)}, rcView(memory).getUint32({index}, true))",
        CanonicalAbiTypeKind.Stream => $"host.componentModel.liftStream(rcView(memory).getUint32({index}, true))",
        CanonicalAbiTypeKind.Future => $"host.componentModel.liftFuture(rcView(memory).getUint32({index}, true))",
        _ => $"{Reader(type)}(memory, {index}, lift, host)",
    };

    // readN(memory, index, lift) for a value that is not a scalar.
    private string Reader(RawAdapterValueType type) => Shared("read", type, name =>
    {
        var body = new StringBuilder();
        body.Append("function ").Append(name).AppendLine("(memory, index, lift, host) {");
        var layout = _layouts.Layout(type);
        switch (type.Kind)
        {
            case CanonicalAbiTypeKind.Text:
                body.Append("  return rcReadText(memory, ").Append(PointerRead("index")).Append(", ")
                    .Append(PointerRead($"index + {Int(_layouts.AddressSize)}")).AppendLine(");");
                break;
            case CanonicalAbiTypeKind.List when type.Element!.Underlying.Kind == CanonicalAbiTypeKind.U8:
                body.Append("  return rcReadBytes(memory, ").Append(PointerRead("index")).Append(", ")
                    .Append(PointerRead($"index + {Int(_layouts.AddressSize)}")).AppendLine(");");
                break;
            case CanonicalAbiTypeKind.List:
                body.Append("  return ").Append(ListReader(type)).Append("(memory, ").Append(PointerRead("index"))
                    .Append(", ").Append(PointerRead($"index + {Int(_layouts.AddressSize)}")).AppendLine(", lift, host);");
                break;
            case CanonicalAbiTypeKind.Record:
                body.Append("  return { ").Append(string.Join(", ", type.Fields.Select((field, item) =>
                    $"{Json(field.JavaScriptName!)}: {Read(field.Type, Offset("index", layout.FieldOffsets[item]))}")))
                    .AppendLine(" };");
                break;
            case CanonicalAbiTypeKind.Tuple:
                body.Append("  return [").Append(string.Join(", ", type.Fields.Select((field, item) =>
                    Read(field.Type, Offset("index", layout.FieldOffsets[item]))))).AppendLine("];");
                break;
            case CanonicalAbiTypeKind.Option or CanonicalAbiTypeKind.Result or CanonicalAbiTypeKind.Variant:
                {
                    var caseTypes = type.SelectionTypes;
                    body.Append("  switch (").Append(Discriminant(layout.DiscriminantSize, "index")).AppendLine(") {");
                    for (var item = 0; item < caseTypes.Length; item++)
                    {
                        var payload = caseTypes[item] is { } caseType
                            ? Read(caseType, Offset("index", layout.PayloadOffset))
                            : null;
                        body.Append("    case ").Append(Int(item)).Append(": return ")
                            .Append(Selected(type, item, payload)).AppendLine(";");
                    }
                    body.AppendLine("    default: throw new TypeError(\"raw canonical variant discriminant is invalid\");");
                    body.AppendLine("  }");
                    break;
                }
            case CanonicalAbiTypeKind.Enum:
                body.Append("  return rcEnumCase(").Append(Names(type.Cases.Select(item => item.Name))).Append(", ")
                    .Append(Discriminant(layout.Size, "index")).AppendLine(");");
                break;
            default:
                {
                    // The remaining kind, flags.
                    var words = layout.Size switch
                    {
                        1 => "rcView(memory).getUint8(index)",
                        2 => "rcView(memory).getUint16(index, true)",
                        _ => string.Join(", ", Enumerable.Range(0, layout.Size / 4)
                            .Select(word => $"rcView(memory).getUint32({Offset("index", word * 4)}, true)")),
                    };
                    body.Append("  return rcFlags(").Append(Names(type.Flags)).Append(", [").Append(words).AppendLine("]);");
                    break;
                }
        }
        body.AppendLine("}");
        return body.ToString();
    });

    // listN(memory, address, length, lift) for a list of anything but bytes.
    private string ListReader(RawAdapterValueType type) => Shared("list", type, name =>
    {
        var element = _layouts.Layout(type.Element!);
        var body = new StringBuilder();
        body.Append("function ").Append(name).AppendLine("(memory, address, rawLength, lift, host) {");
        body.AppendLine("  const length = rcSequenceLength(rawLength, \"list\");");
        body.Append("  const byteLength = rcListByteLength(").Append(Int(element.Size)).AppendLine(", length);");
        body.Append("  const base = rcIndex(memory, address, ").Append(Int(element.Alignment)).AppendLine(", byteLength);");
        body.AppendLine("  const items = new Array(length);");
        body.Append("  for (let item = 0; item < length; item++) items[item] = ")
            .Append(Read(type.Element!, $"base + item * {Int(element.Size)}")).AppendLine(";");
        body.AppendLine("  return items;");
        body.AppendLine("}");
        return body.ToString();
    });

    // An expression validating a host value of `type` into its lowering plan.
    private string Plan(RawAdapterValueType type, string value) => type.Kind switch
    {
        CanonicalAbiTypeKind.Unit => $"rcUnit({value})",
        CanonicalAbiTypeKind.Bool => $"rcBool({value})",
        CanonicalAbiTypeKind.S8 => $"rcInteger({value}, -128, 127, \"s8\")",
        CanonicalAbiTypeKind.U8 => $"rcInteger({value}, 0, 255, \"u8\")",
        CanonicalAbiTypeKind.S16 => $"rcInteger({value}, -32768, 32767, \"s16\")",
        CanonicalAbiTypeKind.U16 => $"rcInteger({value}, 0, 65535, \"u16\")",
        CanonicalAbiTypeKind.S32 => $"rcInteger({value}, -2147483648, 2147483647, \"s32\")",
        CanonicalAbiTypeKind.U32 => $"rcInteger({value}, 0, 4294967295, \"u32\")",
        CanonicalAbiTypeKind.S64 => $"rcBigInteger({value}, -9223372036854775808n, 9223372036854775807n, \"s64\")",
        CanonicalAbiTypeKind.U64 => $"rcBigInteger({value}, 0n, 18446744073709551615n, \"u64\")",
        CanonicalAbiTypeKind.F32 => $"rcFloat32({value})",
        CanonicalAbiTypeKind.F64 => $"rcFloat64({value})",
        CanonicalAbiTypeKind.Character => $"rcCodePoint({value})",
        CanonicalAbiTypeKind.Text => $"{{ bytes: rcEncodeText({value}), address: {Zero} }}",
        CanonicalAbiTypeKind.List when type.Element!.Underlying.Kind == CanonicalAbiTypeKind.U8 => $"{{ bytes: rcByteList({value}), address: {Zero} }}",
        CanonicalAbiTypeKind.Alias => Plan(type.Element!, value),
        CanonicalAbiTypeKind.Enum => $"rcEnumIndex({value}, {Names(type.Cases.Select(item => item.Name))})",
        CanonicalAbiTypeKind.Flags => $"rcFlagWords({value}, {Names(type.Flags)}, {Int(_flattener.Flatten(type).Length)})",
        CanonicalAbiTypeKind.OwnedResource => $"tx.acquire({Int(type.ResourceType)}, {value})",
        CanonicalAbiTypeKind.BorrowedResource => "rcBorrowedResult()",
        CanonicalAbiTypeKind.Stream => $"host.componentModel.lowerStream({value}, {Codec(type.Element)}(host))",
        CanonicalAbiTypeKind.Future => $"host.componentModel.lowerFuture({value}, {Codec(type.Element)}(host))",
        _ => $"{Planner(type)}({value}, tx, host)",
    };

    // planN(value, tx) for a list, record, tuple, option, result or variant.
    private string Planner(RawAdapterValueType type) => Shared("plan", type, name =>
    {
        var body = new StringBuilder();
        body.Append("function ").Append(name).AppendLine("(value, tx, host) {");
        switch (type.Kind)
        {
            case CanonicalAbiTypeKind.List:
                {
                    var element = type.Element!.Underlying.Kind;
                    var snapshot = NumericListArrays.TryGetValue(element, out var typedArray)
                        ? $"rcNumberList(value, {typedArray})"
                        : "rcArray(value, undefined, \"list\")";
                    body.Append("  const values = ").Append(snapshot).AppendLine(";");
                    body.Append("  const byteLength = rcLoweredListByteLength(")
                        .Append(Int(_layouts.Layout(type.Element!).Size)).AppendLine(", values.length);");
                    body.Append("  return { items: values.map(item => (").Append(Plan(type.Element!, "item"))
                        .Append(")), byteLength, length: values.length, address: ").Append(Zero).AppendLine(" };");
                    break;
                }
            case CanonicalAbiTypeKind.Record:
                body.Append("  const values = rcObject(value, ")
                    .Append(Names(type.Fields.Select(field => field.JavaScriptName!))).Append(", \"record\"");
                var optional = type.Fields.Where(field => field.Type.Underlying.IsUntaggedOption).ToArray();
                if (optional.Length != 0)
                {
                    body.Append(", ").Append(Names(optional.Select(field => field.JavaScriptName!)));
                }
                body.AppendLine(");");
                body.Append("  return [").Append(string.Join(", ", type.Fields.Select((field, item) =>
                    Plan(field.Type, $"values[{Int(item)}]")))).AppendLine("];");
                break;
            case CanonicalAbiTypeKind.Tuple:
                body.Append("  const values = rcArray(value, ").Append(Int(type.Fields.Length)).AppendLine(", \"tuple\");");
                body.Append("  return [").Append(string.Join(", ", type.Fields.Select((field, item) =>
                    Plan(field.Type, $"values[{Int(item)}]")))).AppendLine("];");
                break;
            case CanonicalAbiTypeKind.Option when type.IsUntaggedOption:
                // As JavaScript Component Model hosts read an option, undefined or null is none.
                body.Append("  return value === undefined || value === null ? { index: 0 } : { index: 1, payload: ")
                    .Append(Plan(type.Element!, "value")).AppendLine(" };");
                break;
            default:
                {
                    // An option of an option, a result or a variant.
                    var caseTypes = type.SelectionTypes;
                    var (kind, tags) = type.Kind switch
                    {
                        CanonicalAbiTypeKind.Option => ("option", (string[])["none", "some"]),
                        CanonicalAbiTypeKind.Result => ("result", ["ok", "err"]),
                        _ => ("variant", type.Cases.Select(item => item.Name).ToArray()),
                    };
                    body.Append("  const selected = rcTagged(value, ").Append(Names(tags)).Append(", [")
                        .Append(string.Join(", ", caseTypes.Select(caseType => Bool(caseType is not null))))
                        .Append("], ").Append(Json(kind)).AppendLine(");");
                    body.AppendLine("  switch (selected.index) {");
                    for (var item = 0; item < caseTypes.Length; item++)
                    {
                        body.Append("    case ").Append(Int(item)).Append(": return ");
                        if (caseTypes[item] is { } caseType)
                        {
                            body.Append("{ index: ").Append(Int(item)).Append(", payload: ")
                                .Append(Plan(caseType, "selected.value")).AppendLine(" };");
                        }
                        else
                        {
                            body.Append("{ index: ").Append(Int(item)).AppendLine(" };");
                        }
                    }
                    body.AppendLine("  }");
                    break;
                }
        }
        body.AppendLine("}");
        return body.ToString();
    });

    // materializeN(memory, plan, tx): allocates a plan's sequences and fills those of a list.
    private string Materializer(RawAdapterValueType type) => type.Kind == CanonicalAbiTypeKind.Alias ? Materializer(type.Element!) : Shared("materialize", type, name =>
    {
        var body = new StringBuilder();
        body.Append("function ").Append(name).AppendLine("(memory, plan, tx) {");
        switch (type.Kind)
        {
            case CanonicalAbiTypeKind.Text:
            case CanonicalAbiTypeKind.List when type.Element!.Underlying.Kind == CanonicalAbiTypeKind.U8:
                body.AppendLine("  const length = plan.bytes.length;");
                body.AppendLine("  plan.address = tx.allocate(1, length);");
                body.AppendLine("  if (length !== 0) new Uint8Array(memory.buffer, rcIndex(memory, plan.address, 1, length), length).set(plan.bytes);");
                break;
            case CanonicalAbiTypeKind.List:
                {
                    var element = _layouts.Layout(type.Element!);
                    body.Append("  plan.address = tx.allocate(").Append(Int(element.Alignment)).AppendLine(", plan.byteLength);");
                    if (type.Element!.Allocates)
                    {
                        body.Append("  for (const item of plan.items) ").Append(Materializer(type.Element!)).AppendLine("(memory, item, tx);");
                    }
                    body.AppendLine("  if (plan.byteLength !== 0) {");
                    body.Append("    const base = rcIndex(memory, plan.address, ").Append(Int(element.Alignment)).AppendLine(", plan.byteLength);");
                    body.Append("    for (let item = 0; item < plan.length; item++) ")
                        .AppendLine(Write(type.Element!, $"base + item * {Int(element.Size)}", "plan.items[item]"));
                    body.AppendLine("  }");
                    break;
                }
            case CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple:
                for (var item = 0; item < type.Fields.Length; item++)
                {
                    if (!type.Fields[item].Type.Allocates) continue;
                    body.Append("  ").Append(Materializer(type.Fields[item].Type))
                        .Append("(memory, plan[").Append(Int(item)).AppendLine("], tx);");
                }
                break;
            default:
                {
                    // An option, result or variant.
                    var caseTypes = type.SelectionTypes;
                    for (var item = 0; item < caseTypes.Length; item++)
                    {
                        if (caseTypes[item]?.Allocates != true) continue;
                        body.Append("  if (plan.index === ").Append(Int(item)).Append(") ")
                            .Append(Materializer(caseTypes[item]!)).AppendLine("(memory, plan.payload, tx);");
                    }
                    break;
                }
        }
        body.AppendLine("}");
        return body.ToString();
    });

    // A statement writing a lowering plan of `type` at byte `index` of linear memory.
    private string Write(RawAdapterValueType type, string index, string plan) => type.Kind switch
    {
        CanonicalAbiTypeKind.Unit => ";",
        CanonicalAbiTypeKind.Bool or CanonicalAbiTypeKind.U8 => $"rcView(memory).setUint8({index}, {plan});",
        CanonicalAbiTypeKind.S8 => $"rcView(memory).setInt8({index}, {plan});",
        CanonicalAbiTypeKind.S16 => $"rcView(memory).setInt16({index}, {plan}, true);",
        CanonicalAbiTypeKind.U16 => $"rcView(memory).setUint16({index}, {plan}, true);",
        CanonicalAbiTypeKind.S32 => $"rcView(memory).setInt32({index}, {plan}, true);",
        CanonicalAbiTypeKind.U32 or CanonicalAbiTypeKind.Character => $"rcView(memory).setUint32({index}, {plan}, true);",
        CanonicalAbiTypeKind.S64 => $"rcView(memory).setBigInt64({index}, {plan}, true);",
        CanonicalAbiTypeKind.U64 => $"rcView(memory).setBigUint64({index}, {plan}, true);",
        CanonicalAbiTypeKind.F32 => $"rcView(memory).setFloat32({index}, {plan}, true);",
        CanonicalAbiTypeKind.F64 => $"rcView(memory).setFloat64({index}, {plan}, true);",
        CanonicalAbiTypeKind.Alias => Write(type.Element!, index, plan),
        CanonicalAbiTypeKind.Enum => $"{DiscriminantWrite(_layouts.Layout(type).Size, index, plan)};",
        CanonicalAbiTypeKind.OwnedResource => $"rcView(memory).setUint32({index}, {plan}.handle, true);",
        CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future => $"rcView(memory).setUint32({index}, {plan}, true);",
        // Planning a borrowed handle as a result already threw.
        CanonicalAbiTypeKind.BorrowedResource => ";",
        _ => $"{Writer(type)}(memory, {index}, {plan});",
    };

    // writeN(memory, index, plan) for a value that is not a scalar.
    private string Writer(RawAdapterValueType type) => Shared("write", type, name =>
    {
        var body = new StringBuilder();
        body.Append("function ").Append(name).AppendLine("(memory, index, plan) {");
        var layout = _layouts.Layout(type);
        switch (type.Kind)
        {
            case CanonicalAbiTypeKind.Text or CanonicalAbiTypeKind.List:
                {
                    var length = type.Kind == CanonicalAbiTypeKind.Text || type.Element!.Underlying.Kind == CanonicalAbiTypeKind.U8 ? "plan.bytes.length" : "plan.length";
                    body.Append("  ").Append(PointerWrite("index", "plan.address")).AppendLine(";");
                    body.Append("  ").Append(PointerWrite($"index + {Int(_layouts.AddressSize)}", length)).AppendLine(";");
                    break;
                }
            case CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple:
                for (var item = 0; item < type.Fields.Length; item++)
                {
                    body.Append("  ").AppendLine(Write(type.Fields[item].Type,
                        Offset("index", layout.FieldOffsets[item]), $"plan[{Int(item)}]"));
                }
                break;
            case CanonicalAbiTypeKind.Option or CanonicalAbiTypeKind.Result or CanonicalAbiTypeKind.Variant:
                {
                    var caseTypes = type.SelectionTypes;
                    for (var item = 0; item < caseTypes.Length; item++)
                    {
                        if (caseTypes[item] is not { } caseType) continue;
                        body.Append("  if (plan.index === ").Append(Int(item)).Append(") ")
                            .AppendLine(Write(caseType, Offset("index", layout.PayloadOffset), "plan.payload"));
                    }
                    body.Append("  ").Append(DiscriminantWrite(layout.DiscriminantSize, "index", "plan.index")).AppendLine(";");
                    break;
                }
            default:
                // The remaining kind, flags.
                if (layout.Size == 1) body.AppendLine("  rcView(memory).setUint8(index, plan[0]);");
                else if (layout.Size == 2) body.AppendLine("  rcView(memory).setUint16(index, plan[0], true);");
                else
                {
                    body.AppendLine("  for (let word = 0; word < plan.length; word++) rcView(memory).setUint32(index + word * 4, plan[word], true);");
                }
                break;
        }
        body.AppendLine("}");
        return body.ToString();
    });

    // The single core value of a flat result's lowering plan.
    private string FlatResult(RawAdapterValueType type, string plan) => type.Kind switch
    {
        CanonicalAbiTypeKind.Bool or CanonicalAbiTypeKind.S8 or CanonicalAbiTypeKind.U8 or CanonicalAbiTypeKind.S16 or CanonicalAbiTypeKind.U16 or CanonicalAbiTypeKind.S32 or CanonicalAbiTypeKind.U32 or CanonicalAbiTypeKind.Character
            or CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future => $"{plan} | 0",
        CanonicalAbiTypeKind.S64 or CanonicalAbiTypeKind.U64 => $"BigInt.asIntN(64, {plan})",
        CanonicalAbiTypeKind.F32 or CanonicalAbiTypeKind.F64 or CanonicalAbiTypeKind.Enum => plan,
        CanonicalAbiTypeKind.Flags => $"{plan}[0] | 0",
        CanonicalAbiTypeKind.OwnedResource => $"{plan}.handle | 0",
        CanonicalAbiTypeKind.BorrowedResource => "0",
        CanonicalAbiTypeKind.Alias => FlatResult(type.Element!, plan),
        CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple => type.Fields
            .Select((field, item) => (field, item))
            .Where(entry => _flattener.Flatten(entry.field.Type).Length == 1)
            .Select(entry => FlatResult(entry.field.Type, $"{plan}[{Int(entry.item)}]"))
            .Single(),
        // An option, result or variant whose cases carry no flat payload.
        _ => $"{plan}.index",
    };

    private string PointerRead(string index) => _wasm64
        ? $"rcView(memory).getBigUint64({index}, true)"
        : $"rcView(memory).getUint32({index}, true)";

    private string PointerWrite(string index, string value) => _wasm64
        ? $"rcView(memory).setBigUint64({index}, BigInt.asUintN(64, BigInt({value})), true)"
        : $"rcView(memory).setUint32({index}, {value} >>> 0, true)";

    private static string Discriminant(int size, string index) => size switch
    {
        1 => $"rcView(memory).getUint8({index})",
        2 => $"rcView(memory).getUint16({index}, true)",
        _ => $"rcView(memory).getUint32({index}, true)",
    };

    private static string DiscriminantWrite(int size, string index, string value) => size switch
    {
        1 => $"rcView(memory).setUint8({index}, {value})",
        2 => $"rcView(memory).setUint16({index}, {value}, true)",
        _ => $"rcView(memory).setUint32({index}, {value}, true)",
    };

    private static bool HoldsResource(RawAdapterValueType type) => type.Kind switch
    {
        CanonicalAbiTypeKind.OwnedResource or CanonicalAbiTypeKind.BorrowedResource => true,
        CanonicalAbiTypeKind.Alias or CanonicalAbiTypeKind.List or CanonicalAbiTypeKind.Option => HoldsResource(type.Element!),
        CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple => type.Fields.Any(field => HoldsResource(field.Type)),
        CanonicalAbiTypeKind.Result => type.Ok is { } ok && HoldsResource(ok) || type.Error is { } error && HoldsResource(error),
        CanonicalAbiTypeKind.Variant => type.Cases.Any(item => item.Type is { } payload && HoldsResource(payload)),
        _ => false,
    };

    private string Shared(string role, RawAdapterValueType type, Func<string, string> emit)
    {
        var key = $"{role}:{type.Key}";
        if (_names.TryGetValue(key, out var existing)) return existing;
        var name = $"{role}{Int(_next++)}";
        _names.Add(key, name);
        _functions.AppendLine().Append(emit(name));
        return name;
    }

    private static readonly Dictionary<CanonicalAbiTypeKind, string> NumericListArrays = new()
    {
        [CanonicalAbiTypeKind.S8] = "Int8Array",
        [CanonicalAbiTypeKind.U16] = "Uint16Array",
        [CanonicalAbiTypeKind.S16] = "Int16Array",
        [CanonicalAbiTypeKind.U32] = "Uint32Array",
        [CanonicalAbiTypeKind.S32] = "Int32Array",
        [CanonicalAbiTypeKind.U64] = "BigUint64Array",
        [CanonicalAbiTypeKind.S64] = "BigInt64Array",
        [CanonicalAbiTypeKind.F32] = "Float32Array",
        [CanonicalAbiTypeKind.F64] = "Float64Array",
    };

    private static string Offset(string index, int offset) => offset == 0 ? index : $"{index} + {Int(offset)}";

    private static string Names(IEnumerable<string> names) =>
        JsonSerializer.Serialize([.. names], RawCanonicalBindingJsonContext.Default.StringArray);

    private static string Json(string value) =>
        JsonSerializer.Serialize(value, RawCanonicalBindingJsonContext.Default.String);

    private static string Bool(bool value) => value ? "true" : "false";

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed record Slot(string Name, string Core);
}
