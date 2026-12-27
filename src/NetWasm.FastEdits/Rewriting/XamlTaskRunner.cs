// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.CodeAnalysis;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.HandOvers;
using NetWasm.Hosting.Build.MsBuild;
using Task = System.Threading.Tasks.Task;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>
/// Runs Avalonia's own task in this process. Nothing can stop it. Whoever no longer needs a run leaves it to end by itself.
/// </summary>
internal sealed class XamlTaskRunner(IAssemblyFolderWriter folders, Func<IEnumerable<string>, IAnalyzerAssemblyLoader> loaders) : IXamlTaskRunner
{
    private const string TaskType = "Avalonia.Build.Tasks.CompileAvaloniaXamlTask";
    private const string Program = "AssemblyFile";
    // Where the task writes. It is data of the program's assembly.
    private const string Output = "AvaloniaCompileOutput";

    private readonly IAssemblyFolderWriter _folders = folders ?? throw new ArgumentNullException(nameof(folders));
    private readonly Func<IEnumerable<string>, IAnalyzerAssemblyLoader> _loaders = loaders ?? throw new ArgumentNullException(nameof(loaders));
    private readonly Lock _running = new();
    private (string File, Type Type)? _loaded;

    public EmittedAssembly Run(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(source);
        return Task.Factory.StartNew(() => RunNext(build, task, source, cancellationToken), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
            .WaitAsync(cancellationToken).GetAwaiter().GetResult();
    }

    // The task is made for a process that runs one at a time.
    private EmittedAssembly RunNext(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken)
    {
        Thread.CurrentThread.Priority = ThreadPriority.Lowest;
        lock (_running)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Not the name of an edit: placing one clears those away, and this may still run then.
            var folder = Path.Combine(build.Folder, "xaml-" + RandomNumberGenerator.GetHexString(EditFolderName.Length, lowercase: true));
            try
            {
                _folders.Write(folder, build.AssemblyName, source);
                return Run(task, Path.Combine(folder, build.AssemblyName + ".dll"), Path.Combine(folder, "done", build.AssemblyName + ".dll"));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private EmittedAssembly Run(XamlTask task, string program, string output)
    {
        var type = Load(task.File);
        var run = (ITask)Activator.CreateInstance(type)!;
        var log = new XamlTaskLog();
        run.BuildEngine = log;
        foreach (var (name, value) in task.Values)
        {
            var property = type.GetProperty(name)!;
            property.SetValue(run, Convert.ChangeType(value, property.PropertyType, CultureInfo.InvariantCulture));
        }
        foreach (var (name, files) in task.Files) type.GetProperty(name)!.SetValue(run, files.Select(static ITaskItem (file) => new TaskItem(LiteralText.Of(file))).ToArray());
        type.GetProperty(Program)!.SetValue(run, new TaskItem(LiteralText.Of(program), new Dictionary<string, string> { [Output] = LiteralText.Of(output) }));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        if (!run.Execute()) throw new NoFastEditsException($"Avalonia's step fails: {string.Join(Environment.NewLine, log.Errors)}");
        return new([.. File.ReadAllBytes(output)], [.. File.ReadAllBytes(Path.ChangeExtension(output, ".pdb"))], []);
    }

    // Once for all runs, since its code is compiled at the first.
    private Type Load(string file)
    {
        if (_loaded is { } loaded && loaded.File == file) return loaded.Type;
        var type = _loaders([file]).LoadFromPath(file).GetType(TaskType, throwOnError: true)!;
        _loaded = (file, type);
        return type;
    }
}
