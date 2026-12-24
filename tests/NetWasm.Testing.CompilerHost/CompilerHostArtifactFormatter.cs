// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Testing.CompilerHost;

internal sealed record CompilerHostArtifact(string Path, ImmutableArray<byte> Bytes);

internal interface ICompilerHostArtifactFormatter
{
    ImmutableArray<CompilerHostArtifact> Format(CompilationRequest request, CompilationResult result);
}

internal sealed class CompilerHostArtifactFormatter : ICompilerHostArtifactFormatter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
    };

    public ImmutableArray<CompilerHostArtifact> Format(CompilationRequest request, CompilationResult result)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(result);
        var artifacts = ImmutableArray.CreateBuilder<CompilerHostArtifact>();
        Add(request.ModulePath, result.ApplicationModule);
        if (request.EmitStackTrace)
        {
            Add(request.MethodSymbolsPath, result.MethodSymbols?.Bytes ??
                throw new InvalidOperationException("instrumented compilation produced no stack-trace sidecar"));
        }
        if (request.RuntimeLayoutPath is not null)
        {
            var target = request.Target switch
            {
                WasmTarget.Wasm32 => "wasm32",
                WasmTarget.Wasm64 => "wasm64",
                _ => throw new ArgumentOutOfRangeException(nameof(request), "unsupported runtime target"),
            };
            if (result.StaticDataEnd < 0)
                throw new InvalidOperationException("application static-data extent is negative");
            // The layout nwc writes (schema 3, or 4 with native callbacks): the runtime features the program uses, so the
            // linked test runtime keeps what the program's own build would, and the reached native imports (the C library
            // functions CoreLib's Math and MathF import, which the runtime exports; eng/build-netwasm-runtime.sh).
            var callbacks = result.NativeCallbackSupport;
            var layout = JsonSerializer.SerializeToNode(new
            {
                schemaVersion = callbacks is null ? 3 : 4,
                target,
                applicationStaticDataEnd = result.StaticDataEnd,
                managedExecutableEntryPoint = (object?)null,
                runtimeFeatures = result.RuntimeFeatures.Order(StringComparer.Ordinal).ToArray(),
                importModules = Array.Empty<string>(),
                nativeImports = result.NativeImports.Select(static import => new
                {
                    libraryName = import.LibraryName,
                    entryPoint = import.EntryPoint,
                    parameters = import.Parameters.Select(ValueTypeName).ToArray(),
                    returnType = import.ReturnType is { } returnType ? ValueTypeName(returnType) : null,
                }).ToArray(),
            }, JsonOptions)!;
            if (callbacks is not null)
            {
                var callbackObjectPath = Path.ChangeExtension(request.RuntimeLayoutPath, ".callbacks.o");
                layout["nativeCallbackSupport"] = CallbackSupport(callbacks, Path.GetFileName(callbackObjectPath));
                Add(callbackObjectPath, callbacks.ObjectBytes);
            }
            Add(request.RuntimeLayoutPath, JsonSerializer.SerializeToUtf8Bytes(layout, JsonOptions));
        }
        if (request.InteropManifestPath is not null)
        {
            ArgumentNullException.ThrowIfNull(result.InteropManifest);
            Add(request.InteropManifestPath, JsonSerializer.SerializeToUtf8Bytes(result.InteropManifest, JsonOptions));
        }
        return artifacts.ToImmutable();

        void Add(string? path, byte[] bytes)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            ArgumentNullException.ThrowIfNull(bytes);
            if (artifacts.Any(artifact => StringComparer.Ordinal.Equals(artifact.Path, path)))
                throw new ArgumentException("compiler artifact paths must be distinct", nameof(request));
            artifacts.Add(new(path, [.. bytes]));
        }
    }

    // The layout's account of the object file the native link takes the program's callbacks and trampolines from.
    private static JsonNode? CallbackSupport(WasmNativeCallbackSupportArtifact support, string objectFileName) =>
        JsonSerializer.SerializeToNode(new
        {
            fileName = objectFileName,
            sha256 = support.Sha256,
            callbacks = support.Callbacks.Select(static callback => new
            {
                nativeSymbol = callback.NativeSymbol,
                runtimeImportSymbol = callback.RuntimeImportSymbol,
                applicationExportName = callback.ApplicationExportName,
                runtimeGetterExportName = callback.RuntimeGetterExportName,
                parameters = callback.Parameters.Select(ValueTypeName).ToArray(),
                returnType = callback.ReturnType is { } returnType ? ValueTypeName(returnType) : null,
            }).ToArray(),
            temporaryApplicationExports = support.TemporaryApplicationExports,
            temporaryRuntimeExports = support.TemporaryRuntimeExports,
            trampolines = support.Trampolines,
            askingTrampolines = support.AskingTrampolines,
        }, JsonOptions);

    private static string ValueTypeName(WasmValueType type) => JsonNamingPolicy.CamelCase.ConvertName(type.ToString());
}
