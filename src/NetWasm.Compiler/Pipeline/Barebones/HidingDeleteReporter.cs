// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Warns for each class or interface with a Delete of its own that a call without arguments fits. C# takes an instance method
// before an extension method, so value.Delete() would call it and free nothing.
internal sealed class HidingDeleteReporter(ILogger<HidingDeleteReporter> logger, IOptionalArgumentReader arguments) : IHidingDeleteReporter
{
    private static readonly Action<ILogger, string, Exception?> LogHiding = LoggerMessage.Define<string>(
        LogLevel.Warning,
        new EventId((int)DiagnosticCode.HidingDelete, "NW1033"),
        "{Method} is what C# calls for value.Delete() on this type, and it frees no memory by itself. " +
        "Memory.Delete(value) runs the destructor and frees the object.");

    private readonly ILogger<HidingDeleteReporter> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IOptionalArgumentReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public void Report(MetadataCompilationSnapshot metadata, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(symbols);
        if (!_logger.IsEnabled(LogLevel.Warning)) return;
        var valueTypes = metadata.Types.Where(static type => type.IsValueType).Select(static type => type.Key).ToHashSet();
        var hiding = metadata.Methods
            .Where(method => method is { Name: "Delete", IsStatic: false, GenericArity: 0 } &&
                !valueTypes.Contains(method.DeclaringType) && _arguments.Read(metadata, method))
            .Select(symbols.Format)
            .Order(StringComparer.Ordinal);
        foreach (var method in hiding) LogHiding(_logger, method, null);
    }
}
