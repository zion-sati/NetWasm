// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;
using System.Text.Json.Nodes;
using NetWasm.Compiler.Core;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class RuntimeLayoutReaderTests
{
    private static readonly string[] ApplicationCallbackExports = ["application"];
    private static readonly string[] RuntimeCallbackExports = ["getter"];

    [Fact]
    public void ReadsCompilerRuntimeLayoutEvidence()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.Write("runtime-layout.json", JsonSerializer.Serialize(new
        {
            schemaVersion = 3,
            target = "wasm64",
            applicationStaticDataEnd = 65_537,
            managedExecutableEntryPoint = (object?)null,
            runtimeFeatures = Array.Empty<string>(),
            nativeImports = Array.Empty<object>(),
            importModules = Array.Empty<string>(),
        }));

        var reader = Assert.IsAssignableFrom<IRuntimeLayoutReader>(new RuntimeLayoutReader());
        var layout = reader.Read(path);

        Assert.Equal(3, layout.SchemaVersion);
        Assert.Equal("wasm64", layout.Target);
        Assert.Equal(65_537, layout.ApplicationStaticDataEnd);
        Assert.Empty(layout.NativeImports);
        Assert.Empty(layout.RuntimeFeatures);
        Assert.False(layout.RuntimeFeatures.IsDefault);
    }

    [Fact]
    public void ReadsCanonicalRuntimeFeaturesAndDistinguishesAnExplicitEmptySet()
    {
        using var directory = new TemporaryDirectory();
        var selectedPath = directory.Write("selected.json", """
            {"schemaVersion":3,"target":"wasm32","applicationStaticDataEnd":0,
             "importModules":[],
             "runtimeFeatures":["ephemeron-handles","finalization","structured-command-diagnostics","weak-handles"],
             "nativeImports":[]}
            """);
        var emptyPath = directory.Write("empty.json", """
            {"schemaVersion":3,"target":"wasm32","applicationStaticDataEnd":0,
             "importModules":[],
             "runtimeFeatures":[],"nativeImports":[]}
            """);

        var reader = new RuntimeLayoutReader();
        Assert.Equal(
            ["ephemeron-handles", "finalization", "structured-command-diagnostics", "weak-handles"],
            reader.Read(selectedPath).RuntimeFeatures.ToArray());
        Assert.Empty(reader.Read(emptyPath).RuntimeFeatures);
        Assert.False(reader.Read(emptyPath).RuntimeFeatures.IsDefault);
    }

    [Fact]
    public void ReadsTheImportModulesTheHostSupplies()
    {
        using var directory = new TemporaryDirectory();
        var declared = directory.Write("declared.json", """
            {"schemaVersion":3,"target":"wasm32","applicationStaticDataEnd":0,
             "runtimeFeatures":[],"nativeImports":[],"importModules":["host_gl","host_ui"]}
            """);
        var omitted = directory.Write("omitted.json", """
            {"schemaVersion":3,"target":"wasm32","applicationStaticDataEnd":0,
             "runtimeFeatures":[],"nativeImports":[]}
            """);

        var reader = new RuntimeLayoutReader();
        Assert.Equal(["host_gl", "host_ui"], reader.Read(declared).ImportModules.ToArray());
        Assert.Throws<InvalidOperationException>(() => reader.Read(omitted));
        foreach (var modules in new[] { "\"host_ui\"", "[1]", "[\"\"]", "[\"host_ui\",\"host_ui\"]" })
        {
            var invalid = directory.Write("invalid.json", $$"""
                {"schemaVersion":3,"target":"wasm32","applicationStaticDataEnd":0,
                 "runtimeFeatures":[],"nativeImports":[],"importModules":{{modules}}}
                """);
            Assert.Throws<InvalidOperationException>(() => reader.Read(invalid));
        }
    }

    [Fact]
    public void ReadsEveryRuntimeFeatureTheCompilerCanRecord()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.Write("layout.json", JsonSerializer.Serialize(new
        {
            schemaVersion = 3,
            target = "wasm32",
            applicationStaticDataEnd = 0,
            runtimeFeatures = NetWasmRuntimeFeatureIds.All,
            nativeImports = Array.Empty<object>(),
            importModules = Array.Empty<string>(),
        }));

        Assert.Equal(
            NetWasmRuntimeFeatureIds.All.ToArray(),
            new RuntimeLayoutReader().Read(path).RuntimeFeatures.ToArray());
    }

    [Theory]
    [InlineData("[\"structured-command-diagnostics\",\"ephemeron-handles\"]")]
    [InlineData("[\"ephemeron-handles\",\"ephemeron-handles\"]")]
    [InlineData("[\"future-feature\"]")]
    public void RejectsNonCanonicalRuntimeFeatures(string features)
    {
        using var directory = new TemporaryDirectory();
        var layout = $$"""
            {"schemaVersion":3,"target":"wasm32","applicationStaticDataEnd":0,
             "importModules":[],
             "runtimeFeatures":{{features}},"nativeImports":[]}
            """;

        Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write("layout.json", layout)));
    }

    [Fact]
    public void ReadsExplicitPhysicalNativeSignaturesAndVoidReturn()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.Write("layout.json", """
            {"schemaVersion":3,"target":"wasm64","applicationStaticDataEnd":123,
             "runtimeFeatures":[],"importModules":[],
             "nativeImports":[
               {"libraryName":"mule","entryPoint":"compute","parameters":["i32","i64","f32","f64"],"returnType":"i64"},
               {"libraryName":"__Internal","entryPoint":"reset","parameters":[],"returnType":null}]}
            """);

        var layout = new RuntimeLayoutReader().Read(path);

        Assert.Equal(3, layout.SchemaVersion);
        Assert.Equal(2, layout.NativeImports.Length);
        var first = layout.NativeImports[0];
        Assert.Equal("mule", first.LibraryName);
        Assert.Equal("compute", first.EntryPoint);
        Assert.Equal([RuntimeNativeValueType.I32, RuntimeNativeValueType.I64, RuntimeNativeValueType.F32,
            RuntimeNativeValueType.F64], first.Parameters.ToArray());
        Assert.Equal(RuntimeNativeValueType.I64, first.ReturnType);
        Assert.Equal("__Internal", layout.NativeImports[1].LibraryName);
        Assert.Equal("reset", layout.NativeImports[1].EntryPoint);
        Assert.Empty(layout.NativeImports[1].Parameters);
        Assert.Null(layout.NativeImports[1].ReturnType);
    }

    [Fact]
    public void ReadsExactCompilerOwnedCallbackSupport()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.Write("layout.json", """
            {"schemaVersion":4,"target":"wasm64","applicationStaticDataEnd":123,
             "runtimeFeatures":[],"importModules":[],
             "nativeImports":[],
             "nativeCallbackSupport":{
               "fileName":"application.callbacks.o",
               "sha256":"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
               "callbacks":[{"nativeSymbol":"native_0","runtimeImportSymbol":"runtime_0",
                 "applicationExportName":"application_0",
                 "runtimeGetterExportName":"getter_0","parameters":["i32","i64"],"returnType":"f64"}],
               "temporaryApplicationExports":["application_0"],
               "temporaryRuntimeExports":["getter_0","netwasm_calli_ii"],
               "trampolines":["netwasm_calli_ii"],"askingTrampolines":[]}}
            """);

        var layout = new RuntimeLayoutReader().Read(path);

        Assert.Equal(4, layout.SchemaVersion);
        var support = Assert.IsType<RuntimeNativeCallbackSupport>(layout.NativeCallbackSupport);
        Assert.Equal("application.callbacks.o", support.FileName);
        Assert.Equal(
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            support.Sha256);
        var callback = Assert.Single(support.Callbacks);
        Assert.Equal("native_0", callback.NativeSymbol);
        Assert.Equal("runtime_0", callback.RuntimeImportSymbol);
        Assert.Equal("application_0", callback.ApplicationExportName);
        Assert.Equal("getter_0", callback.RuntimeGetterExportName);
        Assert.Equal(
            [RuntimeNativeValueType.I32, RuntimeNativeValueType.I64],
            callback.Parameters.ToArray());
        Assert.Equal(RuntimeNativeValueType.F64, callback.ReturnType);
        Assert.Equal(["application_0"], support.TemporaryApplicationExports.ToArray());
        Assert.Equal(["getter_0", "netwasm_calli_ii"], support.TemporaryRuntimeExports.ToArray());
        Assert.Equal(["netwasm_calli_ii"], support.Trampolines.ToArray());
    }

    [Theory]
    [InlineData("../callback.o", "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("callback.o", "ABCDEF6789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("callback.o", "short")]
    public void RejectsInvalidCallbackSupportIdentity(string fileName, string digest)
    {
        using var directory = new TemporaryDirectory();
        var content = JsonSerializer.Serialize(new
        {
            schemaVersion = 4,
            target = "wasm32",
            applicationStaticDataEnd = 0,
            nativeImports = Array.Empty<object>(),
            runtimeFeatures = Array.Empty<string>(),
            importModules = Array.Empty<string>(),
            nativeCallbackSupport = new
            {
                fileName,
                sha256 = digest,
                callbacks = new[]
                {
                    new
                    {
                        nativeSymbol = "native",
                        runtimeImportSymbol = "runtime",
                        applicationExportName = "application",
                        runtimeGetterExportName = "getter",
                        parameters = Array.Empty<string>(),
                        returnType = (string?)null,
                    },
                },
                temporaryApplicationExports = ApplicationCallbackExports,
                temporaryRuntimeExports = RuntimeCallbackExports,
                trampolines = Array.Empty<string>(),
                askingTrampolines = Array.Empty<string>(),
            },
        });

        Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write("layout.json", content)));
    }

    [Fact]
    public void RejectsInvalidOrCollidingCallbackSymbols()
    {
        using var directory = new TemporaryDirectory();
        var invalidName = CallbackLayout([
            new
            {
                nativeSymbol = "native",
                runtimeImportSymbol = " ",
                applicationExportName = "application",
                runtimeGetterExportName = "getter",
                parameters = Array.Empty<string>(),
                returnType = (string?)null,
            },
        ], ["application"], ["getter"]);
        Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write(
                "invalid-name.json",
                invalidName)));

        var collidingLinkerSymbol = CallbackLayout([
            new
            {
                nativeSymbol = "native_1",
                runtimeImportSymbol = "native_1",
                applicationExportName = "application_1",
                runtimeGetterExportName = "getter_1",
                parameters = Array.Empty<string>(),
                returnType = (string?)null,
            },
            new
            {
                nativeSymbol = "native_2",
                runtimeImportSymbol = "native_1",
                applicationExportName = "application_2",
                runtimeGetterExportName = "getter_2",
                parameters = Array.Empty<string>(),
                returnType = (string?)null,
            },
        ], ["application_1", "application_2"], ["getter_1", "getter_2"]);
        Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write(
                "colliding-linker-symbol.json",
                collidingLinkerSymbol)));

        var collidingApplicationExport = CallbackLayout([
            new
            {
                nativeSymbol = "native_1",
                runtimeImportSymbol = "runtime_1",
                applicationExportName = "application",
                runtimeGetterExportName = "getter_1",
                parameters = Array.Empty<string>(),
                returnType = (string?)null,
            },
            new
            {
                nativeSymbol = "native_2",
                runtimeImportSymbol = "runtime_2",
                applicationExportName = "application",
                runtimeGetterExportName = "getter_2",
                parameters = Array.Empty<string>(),
                returnType = (string?)null,
            },
        ], ["application", "application"], ["getter_1", "getter_2"]);
        Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write(
                "colliding-application-export.json",
                collidingApplicationExport)));
    }

    // Issue 226: an object may define only unmanaged calli trampolines, which follow the getters
    // among the temporary runtime exports.
    [Fact]
    public void BindsTrampolinesAfterTheGetters()
    {
        using var directory = new TemporaryDirectory();
        var reader = new RuntimeLayoutReader();

        var layout = reader.Read(directory.Write("trampolines-only.json",
            CallbackLayout([], [], ["netwasm_calli_ii"], ["netwasm_calli_ii"])));

        Assert.Empty(layout.NativeCallbackSupport!.Callbacks);
        Assert.Equal(["netwasm_calli_ii"], layout.NativeCallbackSupport.Trampolines.ToArray());
        foreach (var (name, content) in new[]
        {
            ("none.json", CallbackLayout([], [], [])),
            ("unlisted.json", CallbackLayout([], [], [], ["netwasm_calli_ii"])),
            ("invalid-name.json", CallbackLayout([], [], [" "], [" "])),
            ("duplicate.json", CallbackLayout([], [], ["netwasm_calli_ii", "netwasm_calli_ii"],
                ["netwasm_calli_ii", "netwasm_calli_ii"])),
        })
        {
            Assert.Throws<InvalidOperationException>(() => reader.Read(directory.Write(name, content)));
        }
    }

    // The trampolines that ask are some of the object's own, in their order.
    [Fact]
    public void TheAskingTrampolinesAreTheObjectsOwn()
    {
        using var directory = new TemporaryDirectory();
        var reader = new RuntimeLayoutReader();
        string[] all = ["netwasm_calli_i", "netwasm_calli_ii", "netwasm_calli_v"];

        var layout = reader.Read(directory.Write("asking.json", CallbackLayout([], [], all, all, [all[0], all[2]])));

        Assert.Equal([all[0], all[2]], layout.NativeCallbackSupport!.AskingTrampolines.ToArray());
        foreach (var asking in new string[][] { ["netwasm_calli_d"], [all[2], all[0]], [all[0], all[0]] })
        {
            Assert.Throws<InvalidOperationException>(() =>
                reader.Read(directory.Write("wrong.json", CallbackLayout([], [], all, all, asking))));
        }
    }

    [Fact]
    public void RejectsCallbackSupportOutsideSchemaFour()
    {
        using var directory = new TemporaryDirectory();
        var root = JsonNode.Parse(ValidCallbackLayout())!.AsObject();
        root["schemaVersion"] = 3;

        Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write(
                "schema-three-callback.json",
                root.ToJsonString())));
    }

    [Theory]
    [InlineData("missing-field")]
    [InlineData("file-name-kind")]
    [InlineData("digest-kind")]
    [InlineData("callbacks-kind")]
    [InlineData("application-exports-kind")]
    [InlineData("runtime-exports-kind")]
    [InlineData("trampolines-kind")]
    [InlineData("asking-trampolines-kind")]
    [InlineData("callback-missing-field")]
    [InlineData("callback-parameters-kind")]
    public void RejectsMalformedCallbackContractShapes(string defect)
    {
        using var directory = new TemporaryDirectory();
        var root = JsonNode.Parse(ValidCallbackLayout())!.AsObject();
        var support = root["nativeCallbackSupport"]!.AsObject();
        var callback = support["callbacks"]!.AsArray()[0]!.AsObject();
        switch (defect)
        {
            case "missing-field":
                support.Remove("fileName");
                break;
            case "file-name-kind":
                support["fileName"] = 0;
                break;
            case "digest-kind":
                support["sha256"] = 0;
                break;
            case "callbacks-kind":
                support["callbacks"] = new JsonObject();
                break;
            case "application-exports-kind":
                support["temporaryApplicationExports"] = new JsonObject();
                break;
            case "runtime-exports-kind":
                support["temporaryRuntimeExports"] = new JsonObject();
                break;
            case "trampolines-kind":
                support["trampolines"] = new JsonObject();
                break;
            case "asking-trampolines-kind":
                support["askingTrampolines"] = new JsonObject();
                break;
            case "callback-missing-field":
                callback.Remove("nativeSymbol");
                break;
            case "callback-parameters-kind":
                callback["parameters"] = new JsonObject();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(defect));
        }

        Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write(
                defect + ".json",
                root.ToJsonString())));
    }

    [Fact]
    public void ReadsExplicitEmptyNativeImports()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.Write("layout.json", JsonSerializer.Serialize(new
        {
            schemaVersion = 3,
            target = "wasm32",
            applicationStaticDataEnd = 0,
            nativeImports = Array.Empty<object>(),
            runtimeFeatures = Array.Empty<string>(),
            importModules = Array.Empty<string>(),
        }));

        Assert.Empty(new RuntimeLayoutReader().Read(path).NativeImports);
    }

    [Theory]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":null}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":{}}")]
    [InlineData("{\"schemaVersion\":3,\"SchemaVersion\":2,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"target\":\"wasm64\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[],\"NativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":\"3\",\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"nativeImports\":[]}")]
    public void RejectsIncompleteOrContradictorySchemaThreeContracts(string content)
    {
        using var directory = new TemporaryDirectory();
        var error = Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write("layout.json", content)));
        Assert.Equal("The NetWasm runtime layout evidence is invalid.", error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"libraryName\":\"mule\",\"entryPoint\":\"compute\",\"parameters\":[]}")]
    [InlineData("{\"libraryName\":\"mule\",\"entryPoint\":\"compute\",\"returnType\":null}")]
    [InlineData("{\"libraryName\":\"mule\",\"entryPoint\":\"compute\",\"parameters\":null,\"returnType\":null}")]
    [InlineData("{\"libraryName\":\"mule\",\"entryPoint\":\"compute\",\"parameters\":[],\"returnType\":null,\"ReturnType\":\"i32\"}")]
    [InlineData("{\"libraryName\":\"mule\",\"LibraryName\":\"other\",\"entryPoint\":\"compute\",\"parameters\":[],\"returnType\":null}")]
    [InlineData("{\"libraryName\":\" \",\"entryPoint\":\"compute\",\"parameters\":[],\"returnType\":null}")]
    [InlineData("{\"libraryName\":\"mule\",\"entryPoint\":null,\"parameters\":[],\"returnType\":null}")]
    public void RejectsIncompleteOrContradictoryNativeImportRecords(string import)
    {
        using var directory = new TemporaryDirectory();
        var content = "{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[" + import + "]}";
        var error = Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write("layout.json", content)));
        Assert.Equal("The NetWasm runtime layout evidence is invalid.", error.Message);
    }

    [Theory]
    [InlineData("[\"v128\"]", "null")]
    [InlineData("[0]", "null")]
    [InlineData("[]", "\"nativeInt\"")]
    [InlineData("[]", "123")]
    public void RejectsUnqualifiedPhysicalValueTypes(string parameters, string result)
    {
        using var directory = new TemporaryDirectory();
        var content = "{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[{\"libraryName\":\"mule\",\"entryPoint\":\"compute\",\"parameters\":" + parameters + ",\"returnType\":" + result + "}]}";
        var error = Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write("layout.json", content)));
        Assert.Equal("The NetWasm runtime layout evidence is malformed.", error.Message);
    }

    [Fact]
    public void RejectsMissingLayoutEvidence()
    {
        using var directory = new TemporaryDirectory();
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.PathTo("missing.json")));
        Assert.Equal("The NetWasm runtime layout evidence is missing.", exception.Message);
    }

    [Fact]
    public void RejectsMalformedLayoutEvidence()
    {
        using var directory = new TemporaryDirectory();
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write("layout.json", "{")));
        Assert.Equal("The NetWasm runtime layout evidence is malformed.", exception.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"schemaVersion\":1,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0}")]
    [InlineData("{\"schemaVersion\":1,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":4,\"target\":\"wasm64\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\" \",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":-1,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[]}")]
    // Schema 2, and schema 3 without the runtime features or import modules every compiler writes.
    [InlineData("{\"schemaVersion\":2,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"importModules\":[],\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"importModules\":[],\"nativeImports\":[]}")]
    [InlineData("{\"schemaVersion\":3,\"target\":\"wasm32\",\"applicationStaticDataEnd\":0,\"runtimeFeatures\":[],\"nativeImports\":[]}")]
    public void RejectsInvalidLayoutEvidence(string content)
    {
        using var directory = new TemporaryDirectory();
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new RuntimeLayoutReader().Read(directory.Write("layout.json", content)));
        Assert.Equal("The NetWasm runtime layout evidence is invalid.", exception.Message);
    }

    [Fact]
    public void RejectsMissingPath() =>
        Assert.Throws<ArgumentException>(() => new RuntimeLayoutReader().Read(" "));

    private static string CallbackLayout(
        object[] callbacks,
        string[] temporaryApplicationExports,
        string[] temporaryRuntimeExports,
        string[]? trampolines = null,
        string[]? askingTrampolines = null) => JsonSerializer.Serialize(new
        {
            schemaVersion = 4,
            target = "wasm32",
            applicationStaticDataEnd = 0,
            nativeImports = Array.Empty<object>(),
            runtimeFeatures = Array.Empty<string>(),
            importModules = Array.Empty<string>(),
            nativeCallbackSupport = new
            {
                fileName = "application.callbacks.o",
                sha256 =
                    "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                callbacks,
                temporaryApplicationExports,
                temporaryRuntimeExports,
                trampolines = trampolines ?? [],
                askingTrampolines = askingTrampolines ?? [],
            },
        });

    private static string ValidCallbackLayout() => CallbackLayout([
        new
        {
            nativeSymbol = "native",
            runtimeImportSymbol = "runtime",
            applicationExportName = "application",
            runtimeGetterExportName = "getter",
            parameters = Array.Empty<string>(),
            returnType = (string?)null,
        },
    ], ApplicationCallbackExports, RuntimeCallbackExports);
}
