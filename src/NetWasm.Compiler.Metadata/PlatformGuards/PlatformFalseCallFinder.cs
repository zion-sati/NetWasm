// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal sealed class PlatformFalseCallFinder : IPlatformFalseCallFinder
{
    public ImmutableDictionary<int, int> Find(MetadataAssemblySnapshot source, byte[] bytes,
        ImmutableArray<RawCilInstruction> raw, ImmutableArray<ExceptionRegion> regions)
    {
        // A call something else enters does not follow the instruction before it.
        var entries = raw.SelectMany(instruction => instruction.BranchTargets).ToHashSet();
        foreach (var region in regions)
        {
            entries.Add(region.HandlerOffset);
            if (region.Kind == ExceptionRegionKind.Filter) entries.Add(region.FilterOffset);
        }
        var falseCalls = ImmutableDictionary.CreateBuilder<int, int>();
        for (var index = 0; index < raw.Length; index++)
        {
            if (FalseCall(source, raw, index, bytes, entries) is { } arguments) falseCalls[raw[index].Offset] = arguments;
        }
        return falseCalls.ToImmutable();
    }

    // The arguments a call that is false on every NetWasm host consumes, or null for any other instruction: a
    // capability NetWasm lacks (RuntimeFeature's), an OperatingSystem check for another operating system or one of
    // its version forms, and a platform test whose literal name or OSPlatform property, loaded just before it with no
    // branch between, is neither WASI nor the browser (NetWasmPlatformChecks).
    private static int? FalseCall(MetadataAssemblySnapshot source, ImmutableArray<RawCilInstruction> raw, int index,
        byte[] bytes, HashSet<int> entries)
    {
        if (StaticCoreLibCall(source, raw[index]) is not var (owner, name, signature) ||
            signature.ReturnType.CanonicalName != "primitive:bool")
            return null;
        var parameters = signature.ParameterTypes;
        var platform = index > 0 && !entries.Contains(raw[index].Offset) ? raw[index - 1] : (RawCilInstruction?)null;
        return (owner, name) switch
        {
            (NetWasmPlatformChecks.RuntimeFeature, _) when NetWasmPlatformChecks.IsNeverTrueRuntimeFeature(name) &&
                parameters.IsEmpty => 0,
            (NetWasmPlatformChecks.OperatingSystem, _) when NetWasmPlatformChecks.IsNeverTrueOperatingSystemCheck(name) &&
                parameters.All(parameter => parameter.CanonicalName == "primitive:i4") => parameters.Length,
            (NetWasmPlatformChecks.OperatingSystem, "IsOSPlatform")
                when parameters is [{ CanonicalName: "primitive:string" }] &&
                    Literal(source, platform, bytes) is { } literal && NetWasmPlatformChecks.IsNeverMatchingPlatformName(literal) => 1,
            (NetWasmPlatformChecks.RuntimeInformation, "IsOSPlatform")
                when parameters is [{ FullName: NetWasmPlatformChecks.OSPlatform }] && platform is { } getter &&
                    StaticCoreLibCall(source, getter) is (NetWasmPlatformChecks.OSPlatform, var property, { ParameterTypes.IsEmpty: true }) &&
                    NetWasmPlatformChecks.IsNeverMatchingOSPlatformGetter(property) => 1,
            _ => null,
        };
    }

    // A call of a static, non-generic method of NetWasm.CoreLib by member reference: its type, name and signature.
    // Other tables and malformed tokens stay with the ordinary decoder's metadata diagnostics.
    private static (string Owner, string Name, MethodSignature<CliTypeIdentity> Signature)? StaticCoreLibCall(
        MetadataAssemblySnapshot source, RawCilInstruction instruction)
    {
        if (instruction.OpCode != OpCodes.Call || instruction.Token is not { } token ||
            token >>> 24 != (int)TableIndex.MemberRef || (token & 0xffffff) == 0)
            return null;
        try
        {
            var reference = source.Reader.GetMemberReference(MetadataTokens.MemberReferenceHandle(token & 0xffffff));
            if (reference.Parent.Kind != HandleKind.TypeReference) return null;
            var provider = SignatureTypeProviderFactory.Create(source.Identity, source.Reader, source.AssemblyIdentityAliases, names: source.Names);
            // A referenced type is named, so it always has its assembly.
            var owner = provider.GetTypeFromReference(source.Reader, (TypeReferenceHandle)reference.Parent, 0x12);
            if (owner.Assembly.GetValueOrDefault().Name != CoreLibrary.Name) return null;
            var signature = reference.DecodeMethodSignature(provider, CliGenericContext.Empty);
            return !signature.Header.IsInstance && signature.GenericParameterCount == 0 &&
                signature.Header.CallingConvention == SignatureCallingConvention.Default
                    ? (owner.FullName!, source.Reader.GetString(reference.Name), signature)
                    : null;
        }
        catch (BadImageFormatException) { return null; }
    }

    // The string an ldstr loads; the raw reader keeps only metadata tokens, so its operand is read from the bytes.
    private static string? Literal(MetadataAssemblySnapshot source, RawCilInstruction? instruction, byte[] bytes)
    {
        if (instruction is not { } load || load.OpCode != OpCodes.Ldstr) return null;
        var token = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(load.Offset + 1));
        if (token >>> 24 != 0x70) return null;
        try { return source.Reader.GetUserString(MetadataTokens.UserStringHandle(token & 0xffffff)); }
        catch (BadImageFormatException) { return null; }
    }
}
