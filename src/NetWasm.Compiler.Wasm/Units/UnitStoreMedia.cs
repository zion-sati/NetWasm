// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// One compile's change to its store: the segments it adds, as many as its units need (issue
/// 229), the manifest that replaces the old one (null when the store is unchanged), the sequences
/// the manifest keeps alive, and a plain summary of the compile's reuse.
/// </summary>
internal readonly record struct UnitStoreChange(
    ImmutableArray<UnitStoreSegment> Segments,
    byte[]? Manifest,
    IReadOnlySet<int> LiveSequences,
    string Summary)
{
    // The compile whose manifest the store has after the change.
    public Guid Compile { get; init; }
}

/// <summary>
/// A segment a compile adds, under its sequence: its unit count, length, query count and entries, and its writer while its bytes
/// are still to be written. A segment sealed while the compile ran (it filled before emission ended) is already in the
/// store's medium under its sequence, unlisted until the manifest names it, and has no writer.
/// </summary>
internal sealed record UnitStoreSegment(
    int Sequence,
    int Count,
    long Length,
    int QueryCount,
    IReadOnlyList<(ulong Hash, int Offset)> Entries,
    UnitSegmentWriter? Writer)
{
    internal static UnitStoreSegment Of(int sequence, UnitSegmentWriter writer) =>
        new(sequence, writer.Count, writer.Length, writer.QueryCount, writer.Entries, writer);
}

internal interface IUnitSegmentSealer
{
    // Writes a full segment into the store's medium under its sequence, before the compile commits; the manifest the
    // commit writes is what makes it part of the store, and a compile that never commits leaves it for the next
    // commit to drop.
    void Seal(string location, int sequence, UnitSegmentWriter writer);
}

// A desktop compile writes the segment where the store keeps it, beside its final name and moved into place.
internal sealed class FileUnitSegmentSealer(IUnitFileWriter files) : IUnitSegmentSealer
{
    private readonly IUnitFileWriter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Seal(string location, int sequence, UnitSegmentWriter writer)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        ArgumentNullException.ThrowIfNull(writer);
        var directory = UnitStoreFiles.Directory(location);
        System.IO.Directory.CreateDirectory(directory);
        _files.Write(UnitStoreFiles.Segment(directory, sequence), writer.WriteTo);
    }
}

// A browser session keeps the segment as the store keeps its segments, a pinned array.
internal sealed class MemoryUnitSegmentSealer(UnitStoreMemory memory) : IUnitSegmentSealer
{
    public void Seal(string location, int sequence, UnitSegmentWriter writer)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        ArgumentNullException.ThrowIfNull(writer);
        memory.Seal(location, sequence, UnitStoreMemory.Bytes(writer));
    }
}

/// <summary>
/// A compile as a later one can patch it: its module, each method's function index in it
/// (<see cref="UnitFunctionIndices"/>), its whole-program plans (<see cref="UnitPlanCodec"/>)
/// and the facts of its result a host writes beside the module, of which the symbols sidecars are kept as they are.
/// </summary>
internal sealed record UnitKeptCompile(byte[] Module, byte[] FunctionIndices, ImmutableArray<ReadOnlyMemory<byte>> Plans, byte[] Facts)
{
    public byte[]? TypeSymbols { get; init; }
    public byte[]? MethodSymbols { get; init; }
    // The compile these are of, which is that of the inputs kept beside them.
    public Guid Compile { get; init; }
    // The compile whose manifest lists the units its plans' answers are in.
    public Guid Units { get; init; }
    // The program its analysis settled on, for a compile that analyzes only the methods edited since. Default where it is the
    // one kept already, as after a compile served from this one; empty where none is kept.
    public ImmutableArray<ReadOnlyMemory<byte>> Program { get; init; }
    // The numbers in its plans, where they are decoded already.
    public ProgramNumbers? Numbers { get; init; }
    // The compile whose analysis the kept program is of.
    public Guid Analyzed { get; init; }
    // For a compile that was patched from the kept one.
    public UnitCarriedFiles? Carried { get; init; }
}

/// <summary>The inputs of a compile, and the compile they are of.</summary>
internal sealed record UnitKeptInputs(byte[] Bytes, Guid Compile);

internal interface IUnitKeptCompileInvalidator
{
    // No compile is kept for a location from here to the next commit, whatever stops the writes between.
    void Invalidate(string location);
}

internal interface IUnitKeptCompileCommitter
{
    // Replaces the compile kept for a location.
    void Commit(string location, UnitKeptCompile kept);
}

internal interface IUnitKeptCompileRemover
{
    // Removes the compile kept for a location, where there is one.
    void Remove(string location);
}

internal interface IUnitStoreLoader
{
    // The store kept for a location; empty when there is none or it is of another version.
    UnitStore Load(string location);
}

internal interface IUnitKeptCompileLoader
{
    // The last compile kept for a location, or none.
    UnitKeptCompile? Load(string location);
}

internal interface IUnitKeptProgramLoader
{
    // The program kept for a location, where it is of the compile that analyzed it, or none.
    ImmutableArray<ReadOnlyMemory<byte>> Load(string location, Guid analyzed);
}

internal interface IUnitStoreCommitter
{
    // Adds the change's segment, replaces the manifest and drops the segments it no longer lists.
    void Commit(string location, UnitStoreChange change);
}

/// <summary>Where a desktop compile keeps its units: beside its intermediate output.</summary>
internal static class UnitStoreFiles
{
    private const string SegmentPrefix = "units-";
    private const string SegmentExtension = ".seg";

    public static string Directory(string location) => Path.Combine(location, "netwasm-units");

    public static string Manifest(string directory) => Path.Combine(directory, "units.manifest");

    // The compile's inputs, kept beside its units.
    public static string InputsPath(string location) => Path.Combine(Directory(location), "inputs.bin");

    // The compile's module and each method's function index in it.
    public static string ModulePath(string location) => Path.Combine(Directory(location), "module.wasm");

    public static string FunctionIndicesPath(string location) => Path.Combine(Directory(location), "functions.bin");

    public static string PlansPath(string location) => Path.Combine(Directory(location), "plans.bin");

    public static string ProgramPath(string location) => Path.Combine(Directory(location), "program.bin");

    public static string FactsPath(string location) => Path.Combine(Directory(location), "facts.bin");

    public static string TypeSymbolsPath(string location) => Path.Combine(Directory(location), "type-symbols.bin");

    public static string MethodSymbolsPath(string location) => Path.Combine(Directory(location), "method-symbols.bin");

    public static string Segment(string directory, int sequence) =>
        Path.Combine(directory, SegmentPrefix + sequence.ToString(CultureInfo.InvariantCulture) + SegmentExtension);

    public static bool TryParseSequence(string path, out int sequence)
    {
        var name = Path.GetFileName(path.AsSpan());
        sequence = 0;
        return name.StartsWith(SegmentPrefix, StringComparison.Ordinal) &&
               name.EndsWith(SegmentExtension, StringComparison.Ordinal) &&
               int.TryParse(name[SegmentPrefix.Length..^SegmentExtension.Length], NumberStyles.None,
                   CultureInfo.InvariantCulture, out sequence);
    }
}

/// <summary>
/// Desktop loading: the manifest is read, and each segment is memory-mapped read-only, so
/// its pages come straight from the page cache the last compile filled and nothing lands on
/// the GC heap. The OS is asked to read each mapping ahead.
/// </summary>
internal sealed class MappedFileUnitStoreLoader(IUnitMemoryPrefetcher prefetcher) : IUnitStoreLoader
{
    private readonly IUnitMemoryPrefetcher _prefetcher = prefetcher ?? throw new ArgumentNullException(nameof(prefetcher));

    public UnitStore Load(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        var directory = UnitStoreFiles.Directory(location);
        var manifest = UnitStoreFiles.Manifest(directory);
        if (!UnitStoreFormat.IsSupported || !File.Exists(manifest))
            return UnitStore.Empty;
        return UnitStoreReader.Read(File.ReadAllBytes(manifest),
            sequence => new MappedUnitSegmentMemory(UnitStoreFiles.Segment(directory, sequence), _prefetcher));
    }
}

/// <summary>
/// Desktop: without its facts a compile is not read, so they are removed before anything that belongs to them changes.
/// </summary>
internal sealed class FileUnitKeptCompileInvalidator(IUnitFileDeleter files) : IUnitKeptCompileInvalidator
{
    private readonly IUnitFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Invalidate(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        // Without the directory there is no such file to delete.
        if (System.IO.Directory.Exists(UnitStoreFiles.Directory(location))) _files.Delete(UnitStoreFiles.FactsPath(location));
    }
}

/// <summary>
/// Desktop: the kept compile's files beside the units, each written beside its name and moved into place, and each ending in the
/// compile it is of (<see cref="UnitCompileStamp"/>). The facts are removed first and written last, so a compile that is stopped
/// midway leaves none; the stamps tell files apart that the disk kept in another order, or that two compiles wrote at once.
/// A file with the same content as the last compile's stays, and gets only the new stamp.
/// </summary>
internal sealed class FileUnitKeptCompileCommitter(IUnitKeptCompileInvalidator facts, IUnitFileWriter files, IUnitFileRestamper stamps, IUnitKeptPlanLoader plans, IUnitFileDeleter deleter, IUnitFolderCreator folders) : IUnitKeptCompileCommitter
{
    private readonly IUnitKeptCompileInvalidator _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IUnitFileWriter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IUnitFileRestamper _stamps = stamps ?? throw new ArgumentNullException(nameof(stamps));
    private readonly IUnitKeptPlanLoader _plans = plans ?? throw new ArgumentNullException(nameof(plans));
    private readonly IUnitFileDeleter _deleter = deleter ?? throw new ArgumentNullException(nameof(deleter));
    private readonly IUnitFolderCreator _folders = folders ?? throw new ArgumentNullException(nameof(folders));

    public void Commit(string location, UnitKeptCompile kept)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        ArgumentNullException.ThrowIfNull(kept);
        _folders.Create(location);
        _facts.Invalidate(location);
        Write(UnitStoreFiles.ModulePath(location), kept, stream => stream.Write(kept.Module));
        if (!IsCarried(UnitStoreFiles.FunctionIndicesPath(location), kept)) Write(UnitStoreFiles.FunctionIndicesPath(location), kept, stream => stream.Write(kept.FunctionIndices));
        if (!IsCarried(UnitStoreFiles.PlansPath(location), kept)) WritePlans(location, kept);
        if (!kept.Program.IsDefault) Write(UnitStoreFiles.ProgramPath(location), kept, kept.Program);
        if (kept.Carried is not { TypeSymbols: true } || !IsCarried(UnitStoreFiles.TypeSymbolsPath(location), kept)) Write(UnitStoreFiles.TypeSymbolsPath(location), kept, kept.TypeSymbols);
        if (kept.Carried is not { MethodSymbols: true } || !IsCarried(UnitStoreFiles.MethodSymbolsPath(location), kept)) Write(UnitStoreFiles.MethodSymbolsPath(location), kept, kept.MethodSymbols);
        Write(UnitStoreFiles.FactsPath(location), kept, stream =>
        {
            stream.Write(kept.Facts);
            UnitCompileStamp.Write(stream, kept.Units);
            UnitCompileStamp.Write(stream, kept.Analyzed);
        });
    }

    private bool IsCarried(string path, UnitKeptCompile kept) => kept.Carried is { } carried && _stamps.Restamp(path, carried.Compile, kept.Compile);

    private void WritePlans(string location, UnitKeptCompile kept)
    {
        // A loaded compiler does not hold their bytes, so they are read back.
        var plans = kept.Plans.IsEmpty && kept.Carried is { } carried ? _plans.Load(location, carried.Compile) : kept.Plans;
        // Without them the next edit is compiled in full.
        if (plans.IsEmpty && kept.Carried is not null) throw new IOException("The plans of the last compile are gone.");
        Write(UnitStoreFiles.PlansPath(location), kept, plans);
    }

    private void Write(string path, UnitKeptCompile kept, ImmutableArray<ReadOnlyMemory<byte>> pieces) => Write(path, kept, stream =>
    {
        foreach (var piece in pieces) stream.Write(piece.Span);
    });

    private void Write(string path, UnitKeptCompile kept, Action<Stream> write) => _files.Write(path, stream =>
    {
        write(stream);
        UnitCompileStamp.Write(stream, kept.Compile);
    });

    // An earlier compile's file goes where this one has none.
    private void Write(string path, UnitKeptCompile kept, byte[]? bytes)
    {
        if (bytes is null)
            _deleter.Delete(path);
        else
            Write(path, kept, stream => stream.Write(bytes));
    }
}

/// <summary>Desktop: the kept compile's files beside the units; the facts first, so a reader finds a whole compile or none.</summary>
internal sealed class FileUnitKeptCompileRemover(IUnitKeptCompileInvalidator facts, IUnitFileDeleter files) : IUnitKeptCompileRemover
{
    private readonly IUnitKeptCompileInvalidator _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IUnitFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Remove(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        _facts.Invalidate(location);
        if (!System.IO.Directory.Exists(UnitStoreFiles.Directory(location))) return;
        foreach (var path in (string[])[UnitStoreFiles.ModulePath(location), UnitStoreFiles.FunctionIndicesPath(location),
            UnitStoreFiles.PlansPath(location), UnitStoreFiles.ProgramPath(location),
            UnitStoreFiles.TypeSymbolsPath(location), UnitStoreFiles.MethodSymbolsPath(location)])
        {
            _files.Delete(path);
        }
    }
}

/// <summary>
/// Desktop: the kept compile's files beside the units, when every one of them ends in the compile the facts are of.
/// </summary>
internal sealed class FileUnitKeptCompileLoader(IUnitFilePieceReader pieces, IUnitStampedFileReader files) : IUnitKeptCompileLoader
{
    private readonly IUnitFilePieceReader _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
    private readonly IUnitStampedFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public UnitKeptCompile? Load(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        try
        {
            if (_files.Read(UnitStoreFiles.FactsPath(location)) is not { Bytes.Length: >= 2 * UnitCompileStamp.Size } facts) return null;
            var plans = _pieces.Read(UnitStoreFiles.PlansPath(location));
            if (_files.Read(UnitStoreFiles.ModulePath(location)) is not { } module || module.Compile != facts.Compile ||
                _files.Read(UnitStoreFiles.FunctionIndicesPath(location)) is not { } functions || functions.Compile != facts.Compile ||
                plans.Compile != facts.Compile ||
                !Holds(UnitStoreFiles.TypeSymbolsPath(location), facts.Compile, out var types) ||
                !Holds(UnitStoreFiles.MethodSymbolsPath(location), facts.Compile, out var methods))
            {
                return null;
            }
            return new(module.Bytes, functions.Bytes, plans.Pieces, facts.Bytes[..^(2 * UnitCompileStamp.Size)])
            {
                TypeSymbols = types,
                MethodSymbols = methods,
                Compile = facts.Compile,
                Units = new(facts.Bytes.AsSpan()[^(2 * UnitCompileStamp.Size)..^UnitCompileStamp.Size]),
                Analyzed = new(facts.Bytes.AsSpan()[^UnitCompileStamp.Size..]),
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // A file of the compile, or none where it kept none.
    private bool Holds(string path, Guid compile, out byte[]? bytes)
    {
        bytes = null;
        if (!File.Exists(path)) return true;
        if (_files.Read(path) is not { } file || file.Compile != compile) return false;
        bytes = file.Bytes;
        return true;
    }
}

/// <summary>Desktop: the kept program beside the kept compile, which most compiles do not read.</summary>
internal sealed class FileUnitKeptProgramLoader(IUnitFilePieceReader pieces) : IUnitKeptProgramLoader
{
    private readonly IUnitFilePieceReader _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));

    public ImmutableArray<ReadOnlyMemory<byte>> Load(string location, Guid analyzed)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        try
        {
            var program = _pieces.Read(UnitStoreFiles.ProgramPath(location));
            return program.Compile == analyzed ? program.Pieces : [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}

/// <summary>
/// Desktop committing: the new segment and the manifest are each written in one sequential
/// pass beside their final name and moved into place, so a reader never sees a partial file;
/// then the segments the manifest no longer lists are deleted, and what a stopped compile left
/// unfinished. A segment another process still holds stays for the next compile to delete, and
/// the summary names it.
/// </summary>
internal sealed class FileUnitStoreCommitter(IUnitFileDeleter files, IUnitFileWriter writer, IAbandonedUnitFileFinder abandoned) : IUnitStoreCommitter
{
    private readonly IUnitFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IUnitFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IAbandonedUnitFileFinder _abandoned = abandoned ?? throw new ArgumentNullException(nameof(abandoned));

    public void Commit(string location, UnitStoreChange change)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        var directory = UnitStoreFiles.Directory(location);
        System.IO.Directory.CreateDirectory(directory);
        var summary = change.Summary;
        if (change.Manifest is { } manifest)
        {
            // A segment sealed while the compile ran is in place already.
            foreach (var segment in change.Segments)
            {
                if (segment.Writer is { } units)
                    _writer.Write(UnitStoreFiles.Segment(directory, segment.Sequence), units.WriteTo);
            }
            _writer.Write(UnitStoreFiles.Manifest(directory), stream => stream.Write(manifest));
            var stale = new List<string>(_abandoned.Find(directory));
            foreach (var file in System.IO.Directory.EnumerateFiles(directory, "units-*.seg"))
            {
                if (!UnitStoreFiles.TryParseSequence(file, out var sequence) ||
                    !change.LiveSequences.Contains(sequence))
                {
                    stale.Add(file);
                }
            }
            foreach (var file in stale)
            {
                try
                {
                    _files.Delete(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    summary += $"kept {Path.GetFileName(file)}: another process holds it\n";
                }
            }
        }
        File.WriteAllText(Path.Combine(directory, "last-compile.txt"), summary);
    }
}

internal interface IUnitFileDeleter
{
    // Deletes a file, if there is one; throws IOException or UnauthorizedAccessException
    // when another process holds it.
    void Delete(string path);
}

internal sealed class UnitFileDeleter : IUnitFileDeleter
{
    public void Delete(string path) => File.Delete(path);
}

/// <summary>A segment file mapped read-only into the address space.</summary>
internal sealed unsafe class MappedUnitSegmentMemory : UnitSegmentMemory
{
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly byte* _pointer;
    private readonly long _length;
    private bool _acquired;

    public MappedUnitSegmentMemory(string path, IUnitMemoryPrefetcher prefetcher)
    {
        ArgumentNullException.ThrowIfNull(prefetcher);
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read | FileShare.Delete, 1, FileOptions.None);
        MemoryMappedFile? file = null;
        MemoryMappedViewAccessor? view = null;
        try
        {
            _length = stream.Length;
            if (_length == 0)
                throw new InvalidDataException("A unit segment is empty.");
            file = MemoryMappedFile.CreateFromFile(stream, null, 0, MemoryMappedFileAccess.Read,
                HandleInheritability.None, leaveOpen: false);
            view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            byte* address = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref address);
            _acquired = true;
            _pointer = address + view.PointerOffset;
            _ = prefetcher.Prefetch(address, (nuint)(_length + view.PointerOffset));
        }
        catch
        {
            if (_acquired) view!.SafeMemoryMappedViewHandle.ReleasePointer();
            view?.Dispose();
            if (file is null) stream.Dispose();
            file?.Dispose();
            throw;
        }
        _file = file;
        _view = view;
    }

    public override byte* Pointer => _pointer;
    public override long Length => _length;

    public override void Dispose()
    {
        if (_acquired)
        {
            _view.SafeMemoryMappedViewHandle.ReleasePointer();
            _acquired = false;
        }
        _view.Dispose();
        _file.Dispose();
    }
}

/// <summary>
/// Asks the OS to read a mapped range ahead, so a cold segment streams in sequentially
/// instead of faulting page by page.
/// </summary>
internal unsafe interface IUnitMemoryPrefetcher
{
    // Whether the OS took the request; a mapping reads on demand either way.
    bool Prefetch(byte* address, nuint length);
}

/// <summary>madvise(MADV_WILLNEED), on Linux and macOS.</summary>
internal sealed unsafe class AdvisingUnitMemoryPrefetcher(nint madvise) : IUnitMemoryPrefetcher
{
    private const int WillNeed = 3;

    public bool Prefetch(byte* address, nuint length) =>
        ((delegate* unmanaged<void*, nuint, int, int>)madvise)(address, length, WillNeed) == 0;
}

/// <summary>PrefetchVirtualMemory, on Windows, for the current process.</summary>
internal sealed unsafe class VirtualMemoryUnitMemoryPrefetcher(nint prefetchVirtualMemory) : IUnitMemoryPrefetcher
{
    // The current process's pseudo-handle.
    private const nint CurrentProcess = -1;

    public bool Prefetch(byte* address, nuint length)
    {
        var range = new MemoryRange { Address = address, Size = length };
        return ((delegate* unmanaged[Stdcall]<nint, nuint, MemoryRange*, uint, int>)prefetchVirtualMemory)(
            CurrentProcess, 1, &range, 0) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MemoryRange
    {
        public void* Address;
        public nuint Size;
    }
}

/// <summary>A host with neither reads on demand.</summary>
internal sealed unsafe class NoUnitMemoryPrefetcher : IUnitMemoryPrefetcher
{
    public bool Prefetch(byte* address, nuint length) => false;
}

/// <summary>A native function by name, in the first of its libraries that loads.</summary>
internal sealed record NativeExport(ImmutableArray<string> Libraries, string Name);

internal interface INativeExportResolver
{
    // The export's address, or 0 when none of its libraries has it.
    nint Resolve(NativeExport export);
}

internal sealed class NativeLibraryExportResolver : INativeExportResolver
{
    public nint Resolve(NativeExport export)
    {
        ArgumentNullException.ThrowIfNull(export);
        foreach (var library in export.Libraries)
        {
            if (NativeLibrary.TryLoad(library, out var handle) &&
                NativeLibrary.TryGetExport(handle, export.Name, out var function))
            {
                return function;
            }
        }
        return 0;
    }
}

internal interface IUnitMemoryPrefetcherFactory
{
    // The prefetcher for a platform: its OS call, when the OS has it.
    IUnitMemoryPrefetcher Create(OSPlatform platform);
}

internal sealed class UnitMemoryPrefetcherFactory(INativeExportResolver exports) : IUnitMemoryPrefetcherFactory
{
    private readonly INativeExportResolver _exports = exports ?? throw new ArgumentNullException(nameof(exports));

    // Each platform's call, and the prefetcher that makes it.
    internal static readonly ImmutableDictionary<OSPlatform, (NativeExport Export, Func<nint, IUnitMemoryPrefetcher> Create)> Platforms =
        ImmutableDictionary<OSPlatform, (NativeExport, Func<nint, IUnitMemoryPrefetcher>)>.Empty
            .Add(OSPlatform.Linux, (new(["libc.so.6", "libc"], "madvise"), function => new AdvisingUnitMemoryPrefetcher(function)))
            .Add(OSPlatform.OSX, (new(["/usr/lib/libSystem.B.dylib"], "madvise"), function => new AdvisingUnitMemoryPrefetcher(function)))
            .Add(OSPlatform.Windows, (new(["kernel32.dll"], "PrefetchVirtualMemory"),
                function => new VirtualMemoryUnitMemoryPrefetcher(function)));

    // The platform this process runs on, or another when it is none of them.
    public static OSPlatform Host() => Platforms.Keys.FirstOrDefault(RuntimeInformation.IsOSPlatform, OSPlatform.Create("OTHER"));

    public IUnitMemoryPrefetcher Create(OSPlatform platform) =>
        Platforms.TryGetValue(platform, out var call) && _exports.Resolve(call.Export) is var function and not 0
            ? call.Create(function)
            : new NoUnitMemoryPrefetcher();
}

/// <summary>
/// Stores kept in memory, by location: for hosts without files or mapping (the playground,
/// which persists the bytes to IndexedDB) and for tests. Segments are pinned arrays, so they
/// are read in place like mapped files.
/// </summary>
internal sealed class UnitStoreMemory
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, byte[]> _manifests = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Location, int Sequence), byte[]> _segments = [];
    private readonly Dictionary<string, string> _summaries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UnitKeptInputs> _inputs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _inputReports = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UnitKeptCompile> _kept = new(StringComparer.Ordinal);
    // Locations whose compile committed units since it last recorded its inputs. A compile the
    // early cutoff serves commits none; its account is the one its inputs keep.
    private readonly HashSet<string> _committed = new(StringComparer.Ordinal);
    private const uint ArchiveMagic = 0x41554E4E; // "NNUA"
    private const int ArchiveVersion = 6;

    internal byte[]? Manifest(string location)
    {
        lock (_gate)
            return _manifests.GetValueOrDefault(location);
    }

    internal byte[]? Segment(string location, int sequence)
    {
        lock (_gate)
            return _segments.GetValueOrDefault((location, sequence));
    }

    internal string? Summary(string location)
    {
        lock (_gate)
            return _summaries.GetValueOrDefault(location);
    }

    internal UnitKeptCompile? Kept(string location)
    {
        lock (_gate)
            return _kept.GetValueOrDefault(location);
    }

    internal void Keep(string location, UnitKeptCompile kept)
    {
        lock (_gate)
            _kept[location] = kept.Program.IsDefault && _kept.TryGetValue(location, out var last) ? kept with { Program = last.Program } : kept;
    }

    // The location's compile without its facts, which no reader takes.
    internal void Invalidate(string location)
    {
        lock (_gate)
        {
            if (_kept.TryGetValue(location, out var kept)) _kept[location] = kept with { Facts = [] };
        }
    }

    internal void Forget(string location)
    {
        lock (_gate)
            _kept.Remove(location);
    }

    internal UnitKeptInputs? Inputs(string location)
    {
        lock (_gate)
            return _inputs.GetValueOrDefault(location);
    }

    internal string? InputReport(string location)
    {
        lock (_gate)
            return _inputReports.GetValueOrDefault(location);
    }

    internal void SetInputs(string location, UnitKeptInputs inputs, string report)
    {
        lock (_gate)
        {
            _inputs[location] = inputs;
            _inputReports[location] = report;
            if (!_committed.Remove(location)) _summaries[location] = report;
        }
    }

    // A location's units and inputs as one array, for a host to keep (a browser's IndexedDB).
    internal byte[] Export(string location)
    {
        lock (_gate)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(ArchiveMagic);
                writer.Write(ArchiveVersion);
                Bytes(writer, _manifests.GetValueOrDefault(location));
                var inputs = _inputs.GetValueOrDefault(location);
                Bytes(writer, inputs?.Bytes);
                UnitCompileStamp.Write(stream, inputs?.Compile ?? default);
                var kept = _kept.GetValueOrDefault(location);
                UnitCompileStamp.Write(stream, kept?.Compile ?? default);
                UnitCompileStamp.Write(stream, kept?.Units ?? default);
                Bytes(writer, kept?.Module);
                Bytes(writer, kept?.FunctionIndices);
                writer.Write(kept?.Plans.Length ?? 0);
                foreach (var piece in kept?.Plans ?? []) Bytes(writer, piece.ToArray());
                Bytes(writer, kept?.Facts);
                Bytes(writer, kept?.TypeSymbols);
                Bytes(writer, kept?.MethodSymbols);
                var segments = new List<(int Sequence, byte[] Bytes)>();
                foreach (var ((owner, sequence), bytes) in _segments)
                {
                    if (owner == location) segments.Add((sequence, bytes));
                }
                writer.Write(segments.Count);
                foreach (var (sequence, bytes) in segments)
                {
                    writer.Write(sequence);
                    Bytes(writer, bytes);
                }
            }
            return stream.ToArray();
        }
    }

    // Replaces a location's units and inputs with an exported archive's; an archive of
    // another format leaves the location empty, as the units would not be read anyway.
    internal void Import(string location, ReadOnlySpan<byte> archive)
    {
        byte[]? manifest = null, inputs = null, module = null, functions = null, facts = null, types = null, methods = null;
        Guid inputsCompile = default, compile = default, units = default;
        var plans = ImmutableArray.CreateBuilder<ReadOnlyMemory<byte>>();
        var segments = new List<(int Sequence, byte[] Bytes)>();
        try
        {
            using var stream = new MemoryStream(archive.ToArray(), writable: false);
            using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8);
            if (reader.ReadUInt32() == ArchiveMagic && reader.ReadInt32() == ArchiveVersion)
            {
                manifest = Bytes(reader, pinned: false);
                inputs = Bytes(reader, pinned: false);
                inputsCompile = UnitCompileStamp.Read(reader);
                compile = UnitCompileStamp.Read(reader);
                units = UnitCompileStamp.Read(reader);
                module = Bytes(reader, pinned: false);
                functions = Bytes(reader, pinned: false);
                for (var left = reader.ReadInt32(); left > 0; left--) plans.Add(Bytes(reader, pinned: false));
                facts = Bytes(reader, pinned: false);
                types = Bytes(reader, pinned: false);
                methods = Bytes(reader, pinned: false);
                var count = reader.ReadInt32();
                for (var index = 0; index < count; index++)
                {
                    var sequence = reader.ReadInt32();
                    segments.Add((sequence, Bytes(reader, pinned: true) ??
                        throw new InvalidDataException("An archived segment is missing.")));
                }
            }
        }
        catch (Exception exception) when (exception is EndOfStreamException or InvalidDataException or IOException)
        {
            manifest = null;
            inputs = null;
            module = null;
            functions = null;
            facts = null;
            segments.Clear();
        }
        lock (_gate)
        {
            foreach (var key in new List<(string Location, int Sequence)>(_segments.Keys))
            {
                if (key.Location == location) _segments.Remove(key);
            }
            _manifests.Remove(location);
            _inputs.Remove(location);
            _inputReports.Remove(location);
            _kept.Remove(location);
            if (manifest is null) return;
            _manifests[location] = manifest;
            if (inputs is not null) _inputs[location] = new(inputs, inputsCompile);
            if (module is not null && functions is not null && facts is not null)
            {
                _kept[location] = new(module, functions, plans.ToImmutable(), facts)
                {
                    TypeSymbols = types,
                    MethodSymbols = methods,
                    Compile = compile,
                    Units = units,
                };
            }
            foreach (var (sequence, bytes) in segments) _segments[(location, sequence)] = bytes;
        }
    }

    private static void Bytes(BinaryWriter writer, byte[]? bytes)
    {
        writer.Write(bytes?.Length ?? -1);
        if (bytes is not null) writer.Write(bytes);
    }

    // Segments are read in place, so they live on the pinned heap.
    private static byte[]? Bytes(BinaryReader reader, bool pinned)
    {
        var length = reader.ReadInt32();
        if (length < 0) return null;
        if (length > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("An archive is truncated.");
        var bytes = pinned ? GC.AllocateUninitializedArray<byte>(length, pinned: true) : new byte[length];
        reader.BaseStream.ReadExactly(bytes);
        return bytes;
    }

    // A segment's bytes in one pinned array.
    internal static byte[] Bytes(UnitSegmentWriter writer)
    {
        var bytes = GC.AllocateUninitializedArray<byte>(checked((int)writer.Length), pinned: true);
        using var stream = new MemoryStream(bytes, writable: true);
        writer.WriteTo(stream);
        return bytes;
    }

    // Keeps a segment sealed while a compile runs; it is part of the store once a manifest lists it.
    internal void Seal(string location, int sequence, byte[] bytes)
    {
        lock (_gate) _segments[(location, sequence)] = bytes;
    }

    internal void Apply(string location, UnitStoreChange change)
    {
        // Each segment the compile adds stays well inside an array's length (CompiledUnitPublisher's
        // capacity), so the store keeps it as one pinned array.
        var segments = new List<(int Sequence, byte[] Bytes)>();
        if (change.Manifest is not null)
        {
            foreach (var added in change.Segments)
            {
                if (added.Writer is { } writer) segments.Add((added.Sequence, Bytes(writer)));
            }
        }
        lock (_gate)
        {
            _summaries[location] = change.Summary;
            _committed.Add(location);

            if (change.Manifest is null)
                return;
            foreach (var (sequence, bytes) in segments)
                _segments[(location, sequence)] = bytes;
            _manifests[location] = change.Manifest;
            foreach (var key in new List<(string Location, int Sequence)>(_segments.Keys))
            {
                if (key.Location == location && !change.LiveSequences.Contains(key.Sequence))
                    _segments.Remove(key);
            }
        }
    }
}

internal sealed class MemoryUnitStoreLoader(UnitStoreMemory memory) : IUnitStoreLoader
{
    public UnitStore Load(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        return memory.Manifest(location) is { } manifest
            ? UnitStoreReader.Read(manifest, sequence =>
                memory.Segment(location, sequence) is { } bytes ? new PinnedUnitSegmentMemory(bytes) : null)
            : UnitStore.Empty;
    }

}

internal sealed class MemoryUnitKeptCompileCommitter(UnitStoreMemory memory) : IUnitKeptCompileCommitter
{
    public void Commit(string location, UnitKeptCompile kept)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        ArgumentNullException.ThrowIfNull(kept);
        memory.Keep(location, kept);
    }
}

internal sealed class MemoryUnitKeptCompileInvalidator(UnitStoreMemory memory) : IUnitKeptCompileInvalidator
{
    public void Invalidate(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        memory.Invalidate(location);
    }
}

internal sealed class MemoryUnitKeptCompileRemover(UnitStoreMemory memory) : IUnitKeptCompileRemover
{
    public void Remove(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        memory.Forget(location);
    }
}

internal sealed class MemoryUnitKeptCompileLoader(UnitStoreMemory memory) : IUnitKeptCompileLoader
{
    public UnitKeptCompile? Load(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        return memory.Kept(location);
    }
}

internal sealed class MemoryUnitKeptProgramLoader(UnitStoreMemory memory) : IUnitKeptProgramLoader
{
    public ImmutableArray<ReadOnlyMemory<byte>> Load(string location, Guid analyzed)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        return memory.Kept(location) is { Program: { IsDefault: false } program } kept && kept.Analyzed == analyzed ? program : [];
    }
}

internal static class UnitMemoryServiceCollectionExtensions
{
    // Keeps a compile's units, inputs and kept compile in memory, as a browser session does.
    public static IServiceCollection UseUnitMemory(this IServiceCollection services, UnitStoreMemory memory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(memory);
        services.Replace(ServiceDescriptor.Singleton<IUnitStoreLoader>(new MemoryUnitStoreLoader(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitStoreCommitter>(new MemoryUnitStoreCommitter(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitSegmentSealer>(new MemoryUnitSegmentSealer(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitKeptCompileLoader>(new MemoryUnitKeptCompileLoader(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitKeptProgramLoader>(new MemoryUnitKeptProgramLoader(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitKeptCompileCommitter>(new MemoryUnitKeptCompileCommitter(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitKeptCompileInvalidator>(new MemoryUnitKeptCompileInvalidator(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitKeptCompileRemover>(new MemoryUnitKeptCompileRemover(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitInputsLoader>(new MemoryUnitInputsLoader(memory)));
        services.Replace(ServiceDescriptor.Singleton<IUnitInputsCommitter>(new MemoryUnitInputsCommitter(memory)));
        return services;
    }
}

internal sealed class MemoryUnitStoreCommitter(UnitStoreMemory memory) : IUnitStoreCommitter
{
    public void Commit(string location, UnitStoreChange change)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        memory.Apply(location, change);
    }
}

/// <summary>A segment held in an array on the pinned object heap.</summary>
internal sealed unsafe class PinnedUnitSegmentMemory(byte[] pinned) : UnitSegmentMemory
{
    // The array never moves: UnitStoreMemory allocates it pinned.
    public override byte* Pointer => (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(pinned));
    public override long Length => pinned.Length;

    public override void Dispose()
    {
    }
}

/// <summary>Reads the inputs the last compile kept beside its units.</summary>
internal interface IUnitInputsLoader
{
    // The kept inputs, or null when there are none.
    UnitKeptInputs? Load(string location);
}

/// <summary>Keeps a compile's inputs beside its units, with a plain report of their changes.</summary>
internal interface IUnitInputsCommitter
{
    void Commit(string location, UnitKeptInputs inputs, string report);
}

internal sealed class FileUnitInputsLoader(IUnitStampedFileReader files) : IUnitInputsLoader
{
    private readonly IUnitStampedFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public UnitKeptInputs? Load(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        var path = UnitStoreFiles.InputsPath(location);
        return File.Exists(path) && _files.Read(path) is { } inputs ? new(inputs.Bytes, inputs.Compile) : null;
    }
}

internal sealed class FileUnitInputsCommitter(IUnitFileWriter files, IUnitFolderCreator folders) : IUnitInputsCommitter
{
    private readonly IUnitFileWriter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IUnitFolderCreator _folders = folders ?? throw new ArgumentNullException(nameof(folders));

    public void Commit(string location, UnitKeptInputs inputs, string report)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        ArgumentNullException.ThrowIfNull(inputs);
        _folders.Create(location);
        File.WriteAllText(Path.Combine(UnitStoreFiles.Directory(location), "last-inputs.txt"), report);
        // Written aside and moved into place, so a reader never sees a partial file.
        _files.Write(UnitStoreFiles.InputsPath(location), stream =>
        {
            stream.Write(inputs.Bytes);
            UnitCompileStamp.Write(stream, inputs.Compile);
        });
    }
}

internal sealed class MemoryUnitInputsLoader(UnitStoreMemory memory) : IUnitInputsLoader
{
    public UnitKeptInputs? Load(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        return memory.Inputs(location);
    }
}

internal sealed class MemoryUnitInputsCommitter(UnitStoreMemory memory) : IUnitInputsCommitter
{
    public void Commit(string location, UnitKeptInputs inputs, string report)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        ArgumentNullException.ThrowIfNull(inputs);
        memory.SetInputs(location, inputs, report);
    }
}
