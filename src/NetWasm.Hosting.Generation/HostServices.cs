// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>The services the runtime imports from the host, each with the JavaScript function that serves it.</summary>
public static class HostServices
{
    public static FrozenDictionary<string, HostExpression> All { get; } = new Dictionary<string, HostExpression>
    {
        // JavaScript errors.
        ["error_offer_export"] = Error("error_offer_export"),
        ["error_pending_managed"] = new("pendingManagedError(host)", [new HostHelper("host-error-services.mjs", "pendingManagedError")]),
        ["error_pending_message"] = Error("error_pending_message"),
        ["error_same"] = Error("error_same"),
        ["error_stack"] = Error("error_stack"),
        ["error_take"] = Error("error_take"),
        ["value_copy"] = Value("copyValue"),
        ["value_release"] = Value("releaseValue"),
        // The task of an async export.
        ["task_completed"] = new("taskCompleted(host)", [new HostHelper("host-async-export.mjs", "taskCompleted")]),
        // The program's names of its types and methods.
        ["symbols_read"] = new("readSymbols(host)", [new HostHelper("host-symbol-files.mjs", "readSymbols")]),
        // Console output, unless the app serves it.
        ["output_write"] = new("writeOutput(host)", [new HostHelper("host-output.mjs", "writeOutput")]),
        // JSHost and JSObject.
        ["host_global_this"] = Object("globalObject"),
        ["host_module"] = new("boundModule(modules)", [new("host-object-services.mjs", "boundModule") { ReadsModules = true }]),
        ["object_has_property"] = Object("hasProperty"),
        ["object_type_of_property"] = Object("typeOfProperty"),
        ["object_get_boolean"] = Object("getProperty"),
        ["object_get_int32"] = Object("getProperty"),
        ["object_get_double"] = Object("getProperty"),
        ["object_get_string"] = Object("getProperty"),
        ["object_get_object"] = Object("getProperty"),
        ["object_get_bytes"] = Object("getProperty"),
        ["object_set_boolean"] = Object("setProperty"),
        ["object_set_int32"] = Object("setProperty"),
        ["object_set_double"] = Object("setProperty"),
        ["object_set_string"] = Object("setProperty"),
        ["object_set_object"] = Object("setProperty"),
        ["object_set_bytes"] = Object("setProperty"),
        // The values of object, exception, array and memory view types.
        ["value_kind"] = Value("valueKind"),
        ["value_number"] = Value("valueNumber"),
        ["value_bigint"] = Value("valueBigInt"),
        ["value_string"] = Value("valueString"),
        ["value_message"] = Value("valueMessage"),
        ["value_bytes"] = Value("readValue"),
        ["value_int32s"] = Value("readValue"),
        ["value_doubles"] = Value("readValue"),
        ["value_object"] = Value("readValue"),
        ["value_length"] = Value("valueLength"),
        ["value_element"] = Value("valueElement"),
        ["value_managed"] = Value("valueManaged"),
        ["value_from_number"] = Value("makeValue"),
        ["value_from_boolean"] = Value("makeValue"),
        ["value_from_string"] = Value("makeValue"),
        ["value_from_bytes"] = Value("makeValue"),
        ["value_from_int32s"] = Value("makeValue"),
        ["value_from_doubles"] = Value("makeValue"),
        ["value_from_object"] = Value("makeValue"),
        ["value_from_date"] = Value("makeDate"),
        ["value_new_array"] = Value("makeArray"),
        ["value_set_element"] = Value("setValueElement"),
        ["value_from_managed"] = Value("makeManagedObject"),
        ["value_from_managed_error"] = Value("makeManagedError"),
        ["value_from_memory_view"] = Value("makeMemoryView"),
        ["value_collected"] = Value("takeCollected"),

        // The parts of a split program.
        ["split_is_loaded"] = Piece("isPieceLoaded"),
        ["split_load"] = Piece("loadPiece"),
        ["split_not_loaded"] = Piece("reportPieceNotLoaded"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // A program that imports one has the channel (HostImportTableWriter).
    private static HostExpression Error(string name) => new($"host.errors.services.{name}");

    private static HostExpression Object(string function) => new(function, [new("host-object-services.mjs", function)]);

    // The function that serves it belongs to the running instance.
    private static HostExpression Value(string function) => new($"{function}(host)", [new("host-value-services.mjs", function)]);
    private static HostExpression Piece(string function) => new($"{function}(host)", [new("host-pieces.mjs", function)]);
}
