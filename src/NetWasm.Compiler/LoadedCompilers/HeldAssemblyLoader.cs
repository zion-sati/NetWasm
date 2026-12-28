// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Gives an assembly as it was parsed for the last compile, if parsing it again would give the same: its file has the same bytes, the
/// names in it lead to the same assemblies, its definitions get the same numbers, and the native libraries say the same of its
/// imports. The options are the same for every compile here.
/// </summary>
internal sealed class HeldAssemblyLoader(IManagedAssemblyLoader files, IManagedAssemblyImageReader images, INotingVariadicCallPlannerFactory planners, HeldAssemblies held) : IManagedAssemblyLoader
{
    private readonly IManagedAssemblyLoader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IManagedAssemblyImageReader _images = images ?? throw new ArgumentNullException(nameof(images));
    private readonly INotingVariadicCallPlannerFactory _planners = planners ?? throw new ArgumentNullException(nameof(planners));
    private readonly HeldAssemblies _held = held ?? throw new ArgumentNullException(nameof(held));

    public ManagedAssembly Load(
        string path,
        ImmutableDictionary<string, string> referenceAssemblyAliases,
        ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>? typeForwarders = null,
        INativeImportBinder? nativeBinding = null,
        INativeVariadicCallPlanner? nativeVariadics = null,
        JavaScriptImportBinding? javaScriptBinding = null,
        IDefinitionAssigner? definitions = null)
    {
        // A compile that starts anew holds nothing.
        if (definitions is null) return _files.Load(path, referenceAssemblyAliases, typeForwarders, nativeBinding, nativeVariadics, javaScriptBinding);
        var variadics = _planners.Create(nativeVariadics ?? NoNativeVariadicCalls.Instance);
        if (_held.ByPath.TryGetValue(path, out var last) && ReferenceEquals(last.TypeForwarders, typeForwarders) &&
            AreEqual(last.Aliases, referenceAssemblyAliases) && last.Assembly.Image.SequenceEqual(_images.Read(path)) &&
            Number(last.Assembly, definitions).Equals(last.Definitions) &&
            last.VariadicCalls.All(call => variadics.FixedParameters(call.Library, call.EntryPoint, call.Declarations) == call.FixedParameters)) return last.Assembly.Lend();
        // It is let go before the new one is parsed.
        _held.ByPath.TryRemove(path, out _);
        variadics.Answered.Clear();
        var read = _files.Load(path, referenceAssemblyAliases, typeForwarders, nativeBinding, variadics, javaScriptBinding, definitions);
        if (read.HasStructsOfOthers) return read;
        _held.ByPath[path] = new(read, Number(read, definitions), referenceAssemblyAliases, typeForwarders, variadics.Answered);
        return read.Lend();
    }

    private static AssignedDefinitions Number(ManagedAssembly assembly, IDefinitionAssigner definitions) =>
        definitions.Assign(assembly.Identity, assembly.PortableExecutableReader, assembly.Reader);

    private static bool AreEqual(ImmutableDictionary<string, string> one, ImmutableDictionary<string, string> other) =>
        one.Count == other.Count && one.All(alias => other.TryGetValue(alias.Key, out var found) && found == alias.Value);
}
