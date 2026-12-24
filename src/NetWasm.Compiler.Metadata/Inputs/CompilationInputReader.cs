// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO.Hashing;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Threading.Tasks;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Inputs;

public interface ICompilationInputReader
{
    // This compile's inputs. An assembly's detail is read when its bytes differ from the
    // last compile's or the last compile has none for it; otherwise it is carried over.
    CompilationInputs Read(MetadataCompilationSnapshot snapshot, CompilationInputs previous);
}

/// <summary>
/// Fingerprints the input assemblies: each one's bytes, and for those that changed, its
/// shape and method bodies. The shape covers the definitions, and heaps by value (strings,
/// blobs) rather than by offset, since an edit to one body may move heap offsets used by
/// unrelated rows. The references are not shape: a body or definition that uses one covers
/// what it names. A body covers its IL with each string literal read as its text, its
/// locals, its exception regions and its header.
/// </summary>
public sealed class CompilationInputReader : ICompilationInputReader
{
    private readonly IStateMachineKickoffFinder _kickoffs;
    private readonly IAsyncIteratorMemberFinder _iterators;

    private readonly IEntityFingerprinterFactory _entities;
    private readonly IAssemblyShapeFingerprinter _shapes;
    private readonly IMethodBodyContentWriter _bodies;

    internal CompilationInputReader(IStateMachineKickoffFinder kickoffs, IAsyncIteratorMemberFinder iterators,
        IEntityFingerprinterFactory entities, IAssemblyShapeFingerprinter shapes, IMethodBodyContentWriter bodies)
    {
        _kickoffs = kickoffs ?? throw new ArgumentNullException(nameof(kickoffs));
        _iterators = iterators ?? throw new ArgumentNullException(nameof(iterators));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
        _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    }

    public CompilationInputs Read(MetadataCompilationSnapshot snapshot, CompilationInputs previous)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(previous);
        var assemblies = new AssemblyInputs[snapshot.Assemblies.Length];
        Parallel.For(0, assemblies.Length, index =>
        {
            var assembly = snapshot.Assemblies[index];
            var name = assembly.Identity.Name;
            var content = Fingerprint(assembly.Image);
            var before = previous.Find(name);
            var detail = before is not null && before.Content == content && before.Detail is not null
                ? before.Detail
                : ReadDetail(assembly);
            assemblies[index] = new(name, content, detail);
        });
        return new([.. assemblies]);
    }

    private static InputFingerprint Fingerprint(ReadOnlySpan<byte> bytes)
    {
        var digest = XxHash128.HashToUInt128(bytes);
        return new((ulong)(digest >> 64), (ulong)digest);
    }

    private AssemblyInputDetail ReadDetail(ManagedAssembly assembly)
    {
        var reader = assembly.Reader;
        var entities = _entities.Create(reader);
        var bodies = new Dictionary<int, InputFingerprint>(reader.MethodDefinitions.Count);
        var body = new ArrayBufferWriter<byte>();
        // An async method compiled to a state machine compiles from its MoveNext too (StateMachineRewriter), so its
        // fingerprint covers MoveNext's body: an edit to the method's code changes only MoveNext's IL.
        var stateMachines = _kickoffs.Find(reader);
        // So do an async iterator machine's MoveNextAsync and DisposeAsync (AsyncIteratorBodyBuilder).
        var iterators = _iterators.Find(reader);
        foreach (var handle in reader.MethodDefinitions)
        {
            var method = reader.GetMethodDefinition(handle);
            if (method.RelativeVirtualAddress == 0) continue;
            body.ResetWrittenCount();
            _bodies.Write(body, reader, assembly.PortableExecutableReader.GetMethodBody(method.RelativeVirtualAddress), entities);
            var compiledFrom = stateMachines.TryGetValue(handle, out var stateMachine) ? stateMachine.MoveNext
                : iterators.TryGetValue(handle, out var iterator) ? iterator.MoveNext
                : default;
            if (!compiledFrom.IsNil &&
                reader.GetMethodDefinition(compiledFrom).RelativeVirtualAddress is var moveNext && moveNext != 0)
            {
                _bodies.Write(body, reader, assembly.PortableExecutableReader.GetMethodBody(moveNext), entities);
            }
            bodies[MetadataTokens.GetToken(handle)] = Fingerprint(body.WrittenSpan);
        }
        return new(_shapes.Fingerprint(assembly, entities), bodies.ToFrozenDictionary());
    }
}
