// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// What a program that loads a NetWasm module through open() sees, whichever host the build wrote. A case gets a new
// session, `app`, and `tools`; it throws when the host behaves differently. Anything the host may do differently from
// this list is written here, not left out.

const closedMessage = "NetWasm export session is closed";

// What a case says that needs files, of an app that uses none.
const withoutFiles = "the app uses no files";
const withoutOwnFiles = "the app serves no files of its own";
const withoutHttp = "the app sends no HTTP requests";
const withoutPieces = "the app is in one piece";
const withoutLoader = "the host loads its files itself";

// What the async file program reports on desktop .NET.
const asyncFiles = `text caf\u00e9 au lait
marked EFBBBF6E6577
lines one|two|three
line one
line two
line three
line one
line two
line three
line four
bytes True
few 0102
empty 0 0
missing: read FileNotFound
nowhere/file: read DirectoryNotFound
nowhere/file: write DirectoryNotFound
text/file: read DirectoryNotFound
text/file: write DirectoryNotFound
.: read UnauthorizedAccess
.: write UnauthorizedAccess
no path: Argument
cancelled: TaskCanceled
after caf\u00e9 au lait`;

export const cases = {
  // The engine's own errors end a session.
  "a trap ends the session": (app, tools) => crashes(app, tools, () => app.trap(0x7ffffff0), WebAssembly.RuntimeError),
  "an exhausted stack ends the session": (app, tools) => crashes(app, tools, () => app.overflow(0), tools.stackError),
  "an exhausted stack in a callback ends the session": async (app, tools) => {
    await crashes(app, tools, () => app.callbackOverflow());
    tools.check(isEngineError(tools.host.callbackError, tools), `The callback threw ${tools.host.callbackError}`);
  },
  "an exhausted stack after an await ends the session": async (app, tools) => {
    // The crash is in a continuation, so the call that waits for it is told why the session closed.
    const error = await tools.thrown(() => app.overflowLater(0));
    await closedByACrash(app, tools, error);
    tools.equal((await tools.thrown(() => app.twice(1))).name, "NetWasmHostError", "a call after the crash");
  },

  // The program's own exit ends a session too, and says so with the exit code.
  "Environment.Exit ends the session": (app, tools) => exits(app, tools, () => app.exit(3), 3),
  "Environment.Exit with 0 ends the session": (app, tools) => exits(app, tools, () => app.exit(0), 0),
  "Environment.FailFast ends the session": async (app, tools) => {
    await exits(app, tools, () => app.failFast(), 134);
    tools.check(tools.host.errors.some(line => line.includes("behavior fail fast")),
      `Standard error does not have the message: ${tools.host.errors.join(" | ")}`);
  },
  "exit handlers run once, before the session closes": async (app, tools) => {
    app.watchExit();
    await exits(app, tools, () => app.exit(3), 3);
    tools.equal(tools.host.errors.join(), "unloading,exiting 3", "what the handlers wrote");
  },
  "Environment.FailFast runs no exit handlers": async (app, tools) => {
    app.watchExit();
    await exits(app, tools, () => app.failFast(), 134);
    tools.check(!tools.host.errors.some(line => /^(unloading|exiting)/u.test(line)),
      `A handler ran: ${tools.host.errors.join(" | ")}`);
  },
  "Environment.Exit after an await ends the session": async (app, tools) => {
    const others = tools.thrown(() => app.waitForever(1));
    const error = await tools.thrown(() => app.exitLater(4));
    tools.equal(error.message, closedMessage, "the call that ended the program");
    tools.equal(error.cause?.exitCode, 4, "the exit code");
    tools.equal((await others).cause, error.cause, "why the waiting call failed");
    tools.equal(await app.failure, error.cause, "what failure says");
    tools.equal(await tools.thrown(() => app.twice(1)), error.cause, "a call after it");
  },
  "Environment.Exit in an async export's try ends the session": async (app, tools) => {
    await exits(app, tools, () => app.exitBeforeAwait(6), 6);
    tools.check(!tools.host.errors.includes("went on"), "The finally block ran.");
  },
  "Environment.Exit in a callback ends the session": async (app, tools) => {
    await tools.thrownOrReturned(() => app.callbackExit(5));
    tools.equal(tools.host.callbackError?.exitCode, 5, "what the callback threw");
    tools.equal(await app.failure, tools.host.callbackError, "what failure says");
    tools.equal(await tools.thrown(() => app.twice(1)), tools.host.callbackError, "a call after it");
  },

  // An exception that leaves a finalizer ends the program, as it ends the process on desktop .NET.
  "a finalizer's exception ends the session": (app, tools) => finalizerThrows(app, tools, () => app.finalizerThrow()),
  "a finalizer's exception as an export returns ends the session": (app, tools) =>
    finalizerThrows(app, tools, () => app.finalizerThrowAtReturn()),
  "a finalizer's exception before an await ends the session": (app, tools) =>
    finalizerThrows(app, tools, () => app.finalizerThrowBeforeAwait()),
  "a finalizer's exception after an await ends the session": async (app, tools) => {
    const error = await tools.thrown(() => app.finalizerThrowLater());
    tools.equal(error.message, closedMessage, "the call that ended the program");
    await endedByAnException(app, tools, error.cause, "from a finalizer");
  },
  "a finalizer's exception in a callback ends the session": async (app, tools) => {
    await tools.thrownOrReturned(() => app.callbackFinalizerThrow());
    await endedByAnException(app, tools, tools.host.callbackError, "from a finalizer");
  },

  // So does one that leaves a method native code calls.
  "an exception in a native callback ends the session": async (app, tools) => {
    const error = await tools.thrown(() => app.nativeCallbackThrow());
    await endedByAnException(app, tools, error, "from a native callback");
  },

  // Other C# exceptions leave the session usable.
  "a C# exception leaves the session usable": async (app, tools) => {
    const error = await tools.thrown(() => app.throwing(7));
    tools.equal(error.name, "NetWasmManagedError", "the error's name");
    tools.equal(app.twice(4), 8, "a call after it");
    tools.equal(await tools.settled(app.failure), false, "failure settled");
    tools.check(tools.host.errors.some(line => line.includes("thrown 7")),
      `Standard error does not report it: ${tools.host.errors.join(" | ")}`);
  },
  "a C# exception in a callback reaches the import's caller": async (app, tools) => {
    tools.equal(app.callbackThrow(), "JSException", "what C# caught");
    tools.equal(tools.host.callbackError?.name, "NetWasmManagedError", "what JavaScript caught");
    tools.equal(app.twice(4), 8, "a call after it");
  },

  // Delegates that JavaScript calls.
  "JavaScript calls a callback after its import returned": async (app, tools) => {
    app.listen();
    const { listener } = tools.host;
    tools.equal(listener("a", 3), "a/3", "what the callback returned");
    tools.equal(listener("b"), "b/", "a callback without its last argument");
    tools.equal((await tools.thrown(() => listener("c", 1, 2))) instanceof Error, true, "one argument too many");
    tools.equal(app.twice(4), 8, "a call after it");
  },
  "a C# exception in a callback from outside leaves the session usable": async (app, tools) => {
    app.listen();
    const error = await tools.thrown(() => tools.host.listener(null, 1));
    tools.equal(error.name, "NetWasmManagedError", "the error's name");
    tools.equal(await tools.settled(app.failure), false, "failure settled");
    tools.equal(tools.host.listener("a", 1), "a/1", "the callback after it");
    tools.equal(app.twice(4), 8, "a call after it");
  },
  "an exhausted stack in a callback from outside ends the session": async (app, tools) => {
    app.listen();
    await crashes(app, tools, () => tools.host.listener("overflow", 0));
  },
  "what a callback completes runs": async (app, tools) => {
    app.listen();
    const heard = app.heard();
    tools.host.listener("done", 5);
    tools.equal(await heard, "heard done 5", "the task that waited");
  },
  "ending a subscription ends its callback": async (app, tools) => {
    app.listen();
    app.stopListening();
    tools.equal(tools.host.disposed, 1, "how often it ended");
    app.stopListening();
    tools.equal(tools.host.disposed, 1, "how often it ended after a second time");
    await app.close();
    tools.equal((await tools.thrown(() => tools.host.listener("a", 1))).name, "NetWasmHostError", "a callback after closing");
  },
  "a callback runs inside its import, as often as JavaScript calls it": (app, tools) => {
    const values = Float64Array.from({ length: 200 }, (_, index) => index * 7 % 200);
    tools.equal(app.ordered(values).join(), Float64Array.from({ length: 200 }, (_, index) => 199 - index).join(), "the order");
  },
  "JavaScript keeps a callback, and a failed import's ends": async (app, tools) => {
    tools.equal(app.keep(false), "kept", "what the import returned");
    const given = { value: 6 };
    tools.host.kept(given);
    tools.host.kept(null);
    tools.equal(given.kept, 7, "what the callback wrote");
    tools.equal((await tools.thrown(() => tools.host.none())).name, "NetWasmManagedError", "a call of a null delegate");
    tools.equal(app.keep(true), "Error: not kept", "what C# caught");
    tools.equal((await tools.thrown(() => tools.host.kept(null))).name, "NetWasmHostError", "a failed import's callback");
  },
  "an asynchronous import keeps its callbacks": async (app, tools) => {
    tools.equal(await app.keepLater(), 2, "what the import returned");
    tools.equal(tools.host.kept(Uint8Array.of(1)).join(), "1,1", "the callback after it");
    tools.equal(tools.host.kept(null), null, "the callback with null");
  },
  "a promise calls one of two callbacks": async (app, tools) => {
    tools.equal(await app.lowered(4), "resolved 5", "a value");
    tools.equal(await app.lowered(-4), "rejected Error: refused -4", "a failure");
  },

  // Tasks and promises.
  "Task.Delay completes": async (app, tools) => {
    const started = performance.now();
    tools.equal(await app.delayed(3), 4, "the task");
    // It waits 20 ms, and a browser rounds its clock.
    tools.equal(performance.now() - started >= 19, true, "the wait");
  },
  "timers run in the order they are due, and a cancelled one ends": async (app, tools) => {
    tools.equal(await app.timerOrder(), "10 1000 cancelled", "the timers");
  },
  "a call runs while a timer waits": async (app, tools) => {
    const delayed = app.delayed(3);
    tools.equal(app.twice(4), 8, "a synchronous call");
    tools.equal(await app.roundTripTask(11), 22, "a task");
    tools.equal(await delayed, 4, "the timer's task");
  },
  "Thread.Sleep is refused, and timers go on": async (app, tools) => {
    tools.equal(app.sleep(), "refused", "Thread.Sleep");
    tools.equal(await app.delayed(3), 4, "a later timer");
  },

  // Files and standard input.
  "a file is written, changed and read back": (app, tools) => {
    if (app.writeAndRead === undefined) return withoutFiles;
    tools.equal(app.writeAndRead(200_000), "True False", "the bytes, and the file once deleted");
    tools.equal(app.readText("/tmp/missing.txt"), "FileNotFoundException", "a file that does not exist");
  },
  "directories, links and times": (app, tools) => {
    if (app.directories === undefined) return withoutFiles;
    tools.equal(app.directories(), "link,sub,sub/b.txt first second 12 True b.txt False", "the work directory");
  },
  "a file is written and read by async C#": async (app, tools) => {
    if (app.copyLater === undefined) return withoutFiles;
    tools.equal(await app.copyLater("caf\u00e9"), "caf\u00e9", "the text");
  },
  "C#'s async file methods do what .NET's do": async (app, tools) => {
    if (app.asyncFiles === undefined) return withoutFiles;
    tools.equal(await app.asyncFiles(""), asyncFiles, "the work of the methods");
    const path = tools.host.ownFiles ? "/tmp" : "/nowhere";
    tools.check((await app.readBytesLater(`${path}/missing`)).startsWith("call "), "a missing file is not the call's failure");
  },
  "C#'s async file methods wait for the app's files": async (app, tools) => {
    if (!tools.host.ownFiles) return withoutOwnFiles;
    const open = async () => { await app.delayed(1); return tools.host.openFiles; };
    // C# keeps the directories it is given, from its first use of a file and of a name on.
    await app.readBytesLater("/later/missing");
    const before = await open();
    tools.equal(await app.asyncFiles("/later/work"), asyncFiles, "the work of the methods");
    tools.equal(await app.readBytesLater("/later/work/missing"), "task FileNotFoundException", "a missing file");
    tools.equal(await app.cancelLines("/later/work/cut"), "cancelled, wrote True", "lines that are cancelled");
    tools.equal(await open(), before, "the files C# has open");
    await app.close();
    tools.equal(tools.host.openFiles, 0, "the files open once the session closed");
  },
  "C# works on while it waits for a file": async (app, tools) => {
    if (!tools.host.ownFiles) return withoutOwnFiles;
    await app.readBytesLater("/later/missing");
    const before = tools.host.openFiles;
    let release;
    tools.host.gate = new Promise(resolve => { release = resolve; });
    try {
      const reading = app.readBytesLater("/later/a.txt");
      const cancelled = app.cancelRead("/later/a.txt");
      tools.equal(await app.delayed(3), 4, "a timer meanwhile");
      tools.equal(app.appendText("/tmp/a.txt", "a"), "appended", "another file meanwhile");
      tools.equal(await cancelled, "cancelled True", "the read that was cancelled");
      release();
      tools.equal(await reading, "0 bytes", "the file");
      await app.delayed(1);
      tools.equal(tools.host.openFiles, before, "the files C# has open");
    } finally {
      release();
      tools.host.gate = undefined;
    }
  },
  "C# stops one reading of a file's lines": async (app, tools) => {
    if (!tools.host.ownFiles) return withoutOwnFiles;
    await app.cancelLines("/later/work/lines");
    let release;
    const close = () => { tools.host.gate = new Promise(resolve => { release = resolve; }); };
    const soon = reading => Promise.race([reading, app.delayed(50).then(() => "it still waits")]);
    try {
      close();
      app.openLines("/later/work/lines");
      tools.equal(await soon(app.countLines(true)), "stopped", "a reading that is stopped while the file opens");
      release();
      tools.equal(await app.countLines(false), "2 lines", "the next one, of the same open");
      close();
      tools.equal(await soon(app.countLines(true)), "stopped", "one that is stopped while the file opens again");
      release();
      tools.equal(await app.countLines(false), "2 lines", "the last one");
    } finally {
      release();
      tools.host.gate = undefined;
    }
  },
  "C# lets go of a file whose lines nobody read": async (app, tools) => {
    if (!tools.host.ownFiles) return withoutOwnFiles;
    await app.cancelLines("/later/work/unread");
    await app.readBytesLater("/later/missing");
    app.openLines("/later/work/unread");
    app.forgetLines();
    await app.delayed(1);
    app.forgetLines();
    const before = tools.host.openFiles;
    app.openLines("/later/work/unread");
    await app.delayed(1);
    tools.equal(tools.host.openFiles, before + 1, "the file while its lines can be read");
    app.forgetLines();
    await app.delayed(1);
    tools.equal(tools.host.openFiles, before, "the files C# has open");
  },
  "C# uses the app's own files, and lets go of them": async (app, tools) => {
    if (!tools.host.ownFiles) return withoutOwnFiles;
    const use = name => {
      tools.equal(app.appendText(name, "caf\u00e9"), "appended", "a file C# makes");
      tools.equal(app.readText(name), "caf\u00e9", "the file");
      tools.equal(app.readText("/tmp"), "UnauthorizedAccessException", "a directory read as a file");
    };
    // C# keeps the directories it is given, from its first use of a file and of a name on.
    use("/tmp/a.txt");
    const open = tools.host.openFiles;
    use("/tmp/b.txt");
    tools.equal(tools.host.openFiles, open, "the files C# has open");
    await app.close();
    tools.equal(tools.host.openFiles, 0, "the files open once the session closed");
  },
  "C# is refused a file of the app's that comes later": async (app, tools) => {
    if (!tools.host.ownFiles) return withoutOwnFiles;
    tools.equal(app.readText("/later/a.txt"), "PlatformNotSupportedException", "a file whose method gives a promise");
    tools.equal(app.appendText("/tmp/a.txt", "a"), "appended", "a file after it");
    await tools.host.lateFile;
    tools.equal(app.readText("/tmp/a.txt"), "a", "a file after the late one came");
    await app.close();
    tools.equal(tools.host.openFiles, 0, "the files open once the session closed");
  },
  "a crash lets go of the app's own files": async (app, tools) => {
    if (!tools.host.ownFiles) return withoutOwnFiles;
    tools.equal(app.appendText("/tmp/a.txt", "a"), "appended", "a file C# makes");
    tools.check(tools.host.openFiles > 0, "C# holds none of the app's files.");
    await crashes(app, tools, () => app.trap(0x7ffffff0), WebAssembly.RuntimeError);
    tools.equal(tools.host.openFiles, 0, "the files open after the crash");
  },
  "C# sees the files JavaScript mounts": async (app, tools) => {
    if (app.readText === undefined) return withoutFiles;
    if (tools.host.ownFiles) return "the app serves its own files";
    const { mount, sync, unmount } = tools.files;
    await mount("/input/notes.txt", new Blob(["hello"]));
    try {
      tools.equal(app.readText("/input/notes.txt"), "hello", "a mounted file");
      tools.check(app.appendText("/input/notes.txt", "!") !== "appended", "C# wrote to a read-only file");
      tools.equal(app.readText("/input/notes.txt"), "hello", "the file after it");
      tools.equal((await tools.thrown(() => sync("/input/notes.txt"))).name, "TypeError", "writing back a read-only file");
    } finally {
      unmount("/input/notes.txt");
    }
    tools.check(app.readText("/input/notes.txt") !== "hello", "the file is gone");
  },
  "standard input has ended": (app, tools) => {
    if (app.inputLine === undefined) return withoutFiles;
    tools.equal(app.inputLine(), "no input", "Console.ReadLine()");
  },
  "C# reads the app's own standard input": async (app, tools) => {
    if (app.inputLine === undefined || app.time === undefined) return withoutOwnFunctions;
    tools.host.input = [new TextEncoder().encode("one\ntw"), [...new TextEncoder().encode("o\n")]];
    tools.equal(app.inputLine(), "one", "the first line");
    tools.equal(app.inputLine(), "two", "a line in two chunks");
    tools.equal(app.inputLine(), "no input", "the end");
  },
  "input C# would wait for is refused": async (app, tools) => {
    if (app.inputLine === undefined || app.time === undefined) return withoutOwnFunctions;
    tools.host.input = new Blob(["later\n"]).stream();
    tools.equal(app.inputLine(), "refused", "Console.ReadLine()");
    tools.equal(app.twice(4), 8, "a call after it");
  },

  "only the call that needs a socket fails": async (app, tools) => {
    if (app.refusedSockets === undefined) return withoutSockets;
    tools.equal(await app.refusedSockets(), "OperationNotSupported OperationNotSupported NoRecovery WebSocketException " +
      "PlatformNotSupportedException",
      "TCP, UDP, a name lookup, a web socket and TLS");
    tools.equal(app.twice(4), 8, "a call after it");
  },
  "the standard streams are no terminals": (app, tools) => {
    if (app.redirected === undefined) return withoutSockets;
    tools.equal(app.redirected(), "True True True", "Console.IsInputRedirected and the others");
  },

  // HTTP, with the server of http-server.mjs.
  "HttpClient sends a request and reads its response": async (app, tools) => {
    if (app.sendRequest === undefined) return withoutHttp;
    const echo = `${tools.server}echo`;
    tools.equal(await app.sendRequest("GET", echo, ""), "200 GET why ", "a request without a body");
    tools.equal(await app.sendRequest("POST", echo, "caf\u00e9"), "200 POST why caf\u00e9", "a request with a body");
    const large = "0123456789".repeat(30_000);
    tools.check(await app.sendRequest("PUT", echo, large) === `200 PUT why ${large}`, "a large body came back changed");
  },
  "the app's own client sends C#'s requests": async (app, tools) => {
    if (tools.host.ownRequests === undefined) return "the app has no HTTP client of its own";
    const sent = tools.host.ownRequests;
    tools.equal(await app.sendRequest("GET", `${tools.server}echo`, ""), "200 GET why ", "the reply");
    tools.equal(tools.host.ownRequests - sent, 1, "the requests the app sent");
  },
  "a response's body arrives in parts": async (app, tools) => {
    if (app.readParts === undefined) return withoutHttp;
    const id = `id=${crypto.getRandomValues(new Uint32Array(2)).join("-")}`;
    tools.equal(await app.readParts(`${tools.server}parts?${id}`, `${tools.server}continue?${id}`), "4096 100 4196", "the bytes");
  },
  "C# cancels a request": async (app, tools) => {
    if (app.cancelRequest === undefined) return withoutHttp;
    const id = `id=${crypto.getRandomValues(new Uint32Array(2)).join("-")}`;
    const [hang, started, ended] = ["hang", "started", "ended"].map(name => `${tools.server}${name}?${id}`);
    tools.equal(await app.cancelRequest(hang, started, ended), "canceled ended", "the request");
  },
  "C# cancels a response's body": async (app, tools) => {
    if (app.cancelBody === undefined) return withoutHttp;
    const id = `id=${crypto.getRandomValues(new Uint32Array(2)).join("-")}`;
    tools.equal(await app.cancelBody(`${tools.server}stall?${id}`, `${tools.server}ended?${id}`), "4 True ended", "the body");
  },
  "a request ends at HttpClient's timeout": async (app, tools) => {
    if (app.timeOutRequest === undefined) return withoutHttp;
    const id = `id=${crypto.getRandomValues(new Uint32Array(2)).join("-")}`;
    tools.equal(await app.timeOutRequest(`${tools.server}hang?${id}`, `${tools.server}reached?${id}`, `${tools.server}ended?${id}`),
      "TimeoutException ended", "the request");
  },
  "a request that fails is an HttpRequestException": async (app, tools) => {
    if (app.failRequest === undefined) return withoutHttp;
    // WebKit on Windows can keep the page waiting for ever, and C# learns of it no other way.
    const reported = await within(fetch(`${tools.server}broken`), 5_000).then(() => true, error => !(error instanceof Unfinished));
    if (!reported) return "this browser does not report a connection that breaks off";
    tools.equal(await app.failRequest(`${tools.server}broken`), "HttpRequestException", "a connection that breaks off");
  },
  "closing a session ends its request": async (app, tools) => {
    if (app.failRequest === undefined) return withoutHttp;
    const id = `id=${crypto.getRandomValues(new Uint32Array(2)).join("-")}`;
    const pending = tools.thrown(() => app.failRequest(`${tools.server}hang?${id}`));
    await fetch(`${tools.server}started?${id}`);
    app.close();
    await pending;
    tools.equal(await (await fetch(`${tools.server}ended?${id}`)).text(), "ended", "the request");
  },

  // Code splitting.
  "a part of the app loads when C# first needs it": async (app, tools) => {
    if (app.countInPiece === undefined) return withoutPieces;
    const [first, second] = await Promise.all([app.countInPiece("b a b"), app.countInPiece("c")]);
    tools.equal(first, "[a, 1],[b, 2]", "the first call");
    tools.equal(second, "[c, 1]", "a call while the part loads");
    tools.equal(await app.countInPiece("d d"), "[d, 2]", "a call after it loaded");
    tools.equal(await app.failInPiece(), "InvalidOperationException: nothing to count", "what C# caught");
  },
  "a custom host's loadPiece that fails reaches C#": async (app, tools) => {
    if (app.countInPiece === undefined) return withoutPieces;
    if (tools.files.createHost === undefined) return withoutLoader;
    const foreign = new WebAssembly.Module(Uint8Array.of(0, 97, 115, 109, 1, 0, 0, 0));
    const answers = [() => { throw new Error("offline"); }, () => foreign];
    const other = await tools.open({ loadPiece: () => answers.shift()() });
    try {
      for (const reason of ["loadPiece() failed for HostBehavior.tally.lazy.wasm", "come from different builds"]) {
        const caught = await other.failInPiece();
        tools.check(caught.startsWith("JSException: ") && caught.includes(reason), `C# caught ${caught}`);
      }
      tools.equal(other.twice(2), 4, "a call after them");
    } finally {
      await other.close();
    }
  },

  "Task and ValueTask results": async (app, tools) => {
    tools.equal(await app.roundTripTask(11), 22, "Task");
    tools.equal(await app.roundTripValueTask(11), 33, "ValueTask");
    tools.equal(await app.immediate(11), 15, "a ValueTask that is already complete");
    tools.equal(await app.signalTask(17), undefined, "a Task without a result");
    tools.equal(await app.signalValueTask(18), undefined, "a ValueTask without a result");
    tools.equal(tools.host.signals.join(), "17,18", "the values the host saw");
  },
  "a rejected import is a JSException": async (app, tools) => {
    const message = await app.observeRejection(3);
    tools.check(message.includes("host rejection 3"), `C# saw: ${message}`);
  },
  "async strings and objects, and their nulls": async (app, tools) => {
    tools.equal(await app.textLater("tag"), "tag!", "a string");
    tools.equal(await app.textLater(null), null, "a null string");
    tools.equal((await app.objectLater(4)).value, 40, "an object");
    tools.equal(await app.objectLater(-1), null, "a null object");
  },
  "async arrays and their nulls": async (app, tools) => {
    const doubles = await app.scaledLater(Int32Array.of(2, 4));
    tools.check(doubles instanceof Float64Array, "a double[] is not a Float64Array");
    tools.equal(doubles.join(), "3,6", "an array");
    tools.equal(await app.scaledLater(new Int32Array(0)), null, "a null array");
  },
  "a faulted and a canceled export": async (app, tools) => {
    tools.equal((await tools.thrown(() => app.fault(5))).name, "NetWasmManagedError", "a fault");
    tools.equal((await tools.thrown(() => app.cancel())).name, "AbortError", "a cancellation");
    tools.equal(app.twice(4), 8, "a call after them");
  },

  // Several C# methods can import one JavaScript function, each with its own types.
  "methods that import one function": async (app, tools) => {
    tools.equal(app.overloads(), [
      "number 1", "number 2", "boolean true", "number 1.5", "string text", "number 3",
      "number 4", "number 4.5",
      "2", "2.25",
      "5", "applied 2.5",
      "1.5", "4",
      "1.25", "-2",
    ].join("; "), "the results");
    tools.equal(await app.overloadsLater(), 202.25, "the async results");
  },

  // Objects and nested calls.
  "an object keeps its identity": async (app, tools) => {
    const object = { value: 41 };
    tools.equal(app.echo(object), object, "the object");
    tools.equal(app.echo(null), null, "null");
    tools.equal(app.read(object), 41, "a property C# read through JavaScript");
  },
  "32 nested calls pass and the 33rd is refused": async (app, tools) => {
    tools.host.nest = app.nest;
    tools.equal(app.nest(31), 32, "32 calls");
    tools.equal(app.nest(32), -1, "33 calls");
    tools.equal(app.nest(3), 4, "calls after the refusal");
  },

  // What crosses, each way, at once and after an await.
  "values of every type": async (app, tools) => {
    for (const [name, given] of Object.entries(crossing)) {
      for (const value of given) {
        same(app[name](value), value, `${name} ${String(value)}`);
        same(await app[`${name}Later`](value), value, `${name} ${String(value)}, later`);
      }
    }
  },
  "undefined is null, or a date's default": async (app, tools) => {
    for (const name of Object.keys(crossing)) {
      if (name !== "date") tools.equal(app[name](undefined), null, name);
    }
    tools.equal(app.date(undefined).getTime(), startOfYearOne, "the first date");
  },
  "plain arrays of numbers become typed arrays": async (app, tools) => {
    same(app.ints([1, 2]), Int32Array.of(1, 2), "int[]");
    same(app.longs([1n, 2n]), BigInt64Array.of(1n, 2n), "long[]");
    same(app.bytes([]), new Uint8Array(0), "byte[]");
  },
  "a value of another type is refused": async (app, tools) => {
    for (const [name, value] of [["ints", new Float64Array(1)], ["int", "1"], ["strings", [1]], ["objects", [1]], ["bytes", "text"]]) {
      await tools.thrown(() => app[name](value));
    }
    tools.equal(app.twice(4), 8, "a call after them");
  },
  "spans and segments are views": async (app, tools) => {
    tools.equal(app.spans(), "-1,-2,-3;1.5,-2.5,3.5;9", "spans");
    tools.equal(await app.segment(), "1,-2,-3,4;True", "a segment");
  },
  "C# reads and writes properties": async (app, tools) => {
    const nested = {};
    const target = { flag: false, count: 4, ratio: 1.5, name: "n", bytes: Uint8Array.of(1, 2), nested };
    tools.equal(app.properties(target), "True,False,object,0,True", "what C# read");
    same(target.bytes, Uint8Array.of(1, 2), "bytes");
    tools.equal([target.flag, target.count, target.ratio, target.name].join(), "true,5,3,n!", "what C# wrote");
    tools.equal(target.same, nested, "an object");
  },
  "modules and the global object by name": async (app, tools) => {
    tools.equal(await app.modulesByName(), "function,object", "their properties");
  },
  "a .NET object comes back as itself": async (app, tools) => {
    const managed = app.managed(6);
    tools.equal(app.managedValue(app.any(managed)), 6, "its value");
  },

  // WASI functions of the app's own.
  "C# reads the app's own clock": async (app, tools) => {
    if (app.time === undefined) return withoutOwnFunctions;
    tools.check(Math.abs(app.time() - Date.now()) < 60_000, "The time is not the clock's.");
    tools.host.now = () => ({ seconds: 1_700_000_000n, nanoseconds: 250_000_000 });
    tools.equal(app.time(), 1_700_000_000_250, "the time");
  },
  "a clock that throws ends the session": async (app, tools) => {
    if (app.time === undefined) return withoutOwnFunctions;
    const cause = new Error("no time");
    tools.host.now = () => { throw cause; };
    await failsInTheClock(app, tools, cause);
  },
  "a clock that returns a promise ends the session": async (app, tools) => {
    if (app.time === undefined) return withoutOwnFunctions;
    tools.host.now = async () => ({ seconds: 0n, nanoseconds: 0 });
    const error = await failsInTheClock(app, tools);
    tools.check(error.message.includes("a promise"), `The error says: ${error.message}`);
  },
  "C# is not called while it waits for the clock": async (app, tools) => {
    if (app.time === undefined) return withoutOwnFunctions;
    let refused;
    tools.host.now = () => {
      try { app.twice(1); } catch (error) { refused = error; }
      return { seconds: 1n, nanoseconds: 0 };
    };
    tools.equal(app.time(), 1000, "the time");
    tools.equal(refused?.name, "NetWasmHostError", "the call from the clock");
    tools.equal(app.twice(4), 8, "a call after it");
  },
  "C# reads the random numbers open() was given": async (app, tools) => {
    if (app.unique === undefined) return withoutOwnFunctions;
    tools.check(app.unique() !== app.unique(), "Two GUIDs are the same.");
    tools.host.random = count => new Uint8Array(count).fill(7);
    tools.equal(app.unique(), app.unique(), "a GUID of the same bytes");
  },
  "a fixed clock and fixed random numbers repeat a run": async (app, tools) => {
    if (app.unrepeatable === undefined) return withoutOwnFunctions;
    tools.host.now = () => ({ seconds: 1_700_000_000n, nanoseconds: 0 });
    const run = async () => {
      let next = 0;
      tools.host.random = count => Uint8Array.from({ length: count }, () => next++);
      const session = await tools.open();
      try { return session.unrepeatable(); } finally { await session.close(); }
    };
    const first = await run();
    tools.check(first.startsWith("2023-11-14T22:13:20.0000000Z "), `The run gave ${first}`);
    tools.equal(await run(), first, "the second run");
  },
  "open() names a function its module lacks": async (app, tools) => {
    if (app.unique === undefined) return withoutOwnFunctions;
    const error = await tools.thrown(() => tools.open({ modules: { ...tools.modules, "wasi:random/random": {} } }));
    tools.check(error.message.includes("wasi:random/random") && error.message.includes("getRandom"), `The error says: ${error.message}`);
  },

  // What a custom host is given.
  "a custom host refuses the module of another build": async (app, tools) => {
    if (tools.files.createHost === undefined) return withoutLoader;
    // A module whose only section is the id of another build's imports and exports.
    const section = new TextEncoder().encode("\u0011netwasm.interfaceanother");
    const foreign = new WebAssembly.Module(Uint8Array.of(0, 97, 115, 109, 1, 0, 0, 0, 0, section.length, ...section));
    const loadPiece = app.countInPiece === undefined ? {} : { loadPiece() {} };
    const error = await tools.thrown(() => tools.files.createHost(foreign, { modules: tools.modules, readFile() {}, ...loadPiece }));
    tools.check(error.message.includes("come from different builds"), `The error says: ${error.message}`);
  },
  "a custom host runs without the names": async (app, tools) => {
    if (tools.files.createHost === undefined) return withoutLoader;
    // What standard error says of the type of an exception that JavaScript gets, once it has read the names.
    const report = async session => {
      tools.host.errors.length = 0;
      await tools.thrown(() => session.throwing(7));
      const type = () => tools.host.errors.find(line => line.includes(" type: "));
      for (let i = 0; i < 200 && type() === undefined; i++) await new Promise(resolve => setTimeout(resolve, 5));
      return String(type());
    };
    const named = await report(app);
    tools.check(named.endsWith("InvalidOperationException"), `There are no names to leave out: ${named}`);
    const nameless = await tools.open({ readFile() {}, stderr: line => tools.host.errors.push(line) });
    try {
      const text = await report(nameless);
      tools.check(/ type: type#\d+$/u.test(text), `The report is ${text}`);
      tools.equal(nameless.twice(2), 4, "a call after it");
    } finally {
      await nameless.close();
    }
  },

  // Closing.
  "closing rejects a call that waits for an import": async (app, tools) => {
    const waiting = tools.thrown(() => app.waitForever(1));
    await app.close();
    tools.equal((await waiting).message, closedMessage, "the waiting call");
    tools.equal((await tools.thrown(() => app.twice(1))).name, "NetWasmHostError", "a call after closing");
    tools.equal(await app.close(), undefined, "closing again");
  },
  "closing releases the objects C# held": async (app, tools) => {
    if (tools.collect === undefined) return "needs a garbage collection on request";
    const held = holdAnObject(app, tools);
    await tools.collect();
    tools.check(held.object.deref() !== undefined, "The object was collected while C# held it.");
    await app.close();
    await held.waiting;
    await tools.collect();
    tools.equal(held.object.deref(), undefined, "the object after closing");
  },
  // A page that opens and closes many sessions needs their memories back at once.
  "closing gives the session's memory back": async (app, tools) => {
    if (tools.collect === undefined) return "needs a garbage collection on request";
    const memory = await useASession(tools);
    await tools.collect();
    tools.equal(memory.deref(), undefined, "the memory after closing");
  },
};

const anObject = { value: 1 };
const crossing = {
  bool: [true, false, null],
  int: [-7, 0, null],
  long: [2n ** 62n, -1n, null],
  double: [1.25, NaN, null],
  date: [new Date(1_700_000_000_250), new Date(-1)],
  maybeDate: [new Date(0), null],
  bytes: [Uint8Array.of(0, 255), new Uint8Array(0), null],
  sBytes: [Int8Array.of(-128, 127), null],
  shorts: [Int16Array.of(-32768, 1, 2), null],
  uShorts: [Uint16Array.of(65535, 1, 2), null],
  ints: [Int32Array.of(-1, 2), new Int32Array(0), null],
  uInts: [Uint32Array.of(4294967295), null],
  longs: [BigInt64Array.of(-(2n ** 63n), 1n), null],
  uLongs: [BigUint64Array.of(2n ** 64n - 1n), null],
  floats: [Float32Array.of(1.5, -0), null],
  doubles: [Float64Array.of(1.1, Infinity), null],
  strings: [["a", null, ""], [], null],
  objects: [[anObject, null], null],
  anys: [[1.5, "text", true, null, anObject, [2]], null],
  any: [1.5, "text", false, anObject, Uint8Array.of(1), new Date(5), [1, [2]], null],
  error: [new TypeError("from JavaScript"), null],
};
const startOfYearOne = new Date("0001-01-01T00:00:00Z").getTime();

// The same object, or for a number, date or array one of the same type that has the same content.
function same(actual, expected, what) {
  const alike = expected instanceof Date ? actual instanceof Date && actual.getTime() === expected.getTime()
    : ArrayBuffer.isView(expected) || Array.isArray(expected) ? actual?.constructor === expected.constructor && actual.length === expected.length
    : Object.is(actual, expected);
  if (!alike) throw new Error(`${what}: ${String(actual)}, expected ${String(expected)}`);
  if (ArrayBuffer.isView(expected) || Array.isArray(expected)) expected.forEach((value, index) => same(actual[index], value, `${what}, element ${index}`));
}

const withoutOwnFunctions = "the app was built without WASI functions of its own";
const withoutSockets = "the app reaches no socket";

// C# stopped in the middle of its call: every later call gets the same error, which has the cause.
async function failsInTheClock(app, tools, cause) {
  const waiting = tools.thrown(() => app.waitForever(1));
  const error = await tools.thrown(() => app.time());
  tools.equal(error.name, "NetWasmHostError", "the error's name");
  if (cause !== undefined) tools.equal(error.cause, cause, "its cause");
  tools.equal(await app.failure, error, "what failure says");
  tools.equal(await tools.thrown(() => app.twice(1)), error, "a call after it");
  tools.equal((await waiting).cause, error, "why the waiting call failed");
  return error;
}

// A crash: the caller gets the engine's error, `failure` settles, the next call is refused, and closing with an import
// still pending neither hangs nor runs C# in the crashed module.
async function crashes(app, tools, crash, expected) {
  const waiting = tools.thrown(() => app.waitForever(1));
  const error = await tools.thrown(crash);
  tools.check(expected === undefined ? isEngineError(error, tools) : error instanceof expected,
    `The crash threw ${error?.name}: ${error?.message}`);
  tools.equal(await tools.settled(app.failure), true, "failure settled");
  tools.equal((await tools.thrown(() => app.twice(1))).name, "NetWasmHostError", "a call after the crash");
  await tools.thrownOrReturned(() => app.close());
  await closedByACrash(app, tools, await waiting);
}

// The program ended: every call gets the same error, which has the exit code. Nothing runs C# in it again.
async function exits(app, tools, end, code) {
  const waiting = tools.thrown(() => app.waitForever(1));
  const error = await tools.thrown(end);
  tools.equal(error.name, "NetWasmHostError", "the error's name");
  tools.equal(error.exitCode, code, "the exit code");
  tools.equal(await tools.settled(app.failure), true, "failure settled");
  tools.equal(await app.failure, error, "what failure says");
  tools.equal(await tools.thrown(() => app.twice(1)), error, "a call after it");
  tools.equal((await waiting).message, closedMessage, "the waiting call");
  tools.equal((await waiting).cause, error, "why it failed");
  await app.close();
  tools.equal(await tools.thrown(() => app.twice(1)), error, "a call after closing");
}

async function finalizerThrows(app, tools, end) {
  const waiting = tools.thrown(() => app.waitForever(1));
  const error = await tools.thrown(end);
  await endedByAnException(app, tools, error, "from a finalizer");
  await app.close();
  tools.equal((await waiting).cause, error, "why the waiting call failed");
}

// The error has the exception's message, it was reported once, and no C# ran after it.
async function endedByAnException(app, tools, error, message) {
  tools.equal(error?.name, "NetWasmManagedError", "the error's name");
  tools.equal(error.message, message, "its message");
  tools.equal(await tools.settled(app.failure), true, "failure settled");
  tools.equal((await app.failure).cause, error, "what failure says");
  tools.equal((await tools.thrown(() => app.twice(1))).cause, error, "a call after it");
  tools.equal(tools.host.errors.filter(line => line.includes(message)).length, 1, "the times it was reported");
  tools.check(!tools.host.errors.some(line => /^(caught|went on)/u.test(line)), `C# went on: ${tools.host.errors.join(" | ")}`);
}

// What a call that waited is told: the session closed, and the crash that closed it. That is the first one: a stack that
// ran out in a callback can end in a trap in the export that made the call.
async function closedByACrash(app, tools, error) {
  tools.equal(error.message, closedMessage, "the waiting call");
  tools.check(isEngineError(error.cause, tools), `Its cause is ${error.cause}`);
  tools.equal(await tools.settled(app.failure), true, "failure settled");
  const failure = await app.failure;
  tools.equal(failure.cause, error.cause, "what failure says");
  await tools.thrownOrReturned(() => app.close());
  tools.equal(await tools.thrown(() => app.twice(1)), failure, "a call after closing");
}

const isEngineError = (error, tools) => error instanceof WebAssembly.RuntimeError || error instanceof tools.stackError;

function holdAnObject(app, tools) {
  const object = { value: 1 };
  return { object: new WeakRef(object), waiting: tools.thrown(() => app.holdForever(object)) };
}

// Opens, uses and closes a session. Only its memory's weak reference is left.
async function useASession(tools) {
  const { instantiate } = WebAssembly;
  let memory;
  WebAssembly.instantiate = async (...parameters) => {
    const result = await instantiate(...parameters);
    memory ??= new WeakRef(Object.values((result.instance ?? result).exports).find(value => value instanceof WebAssembly.Memory));
    return result;
  };
  try {
    const session = await tools.open();
    tools.equal(session.twice(2), 4, "a call");
    await session.close();
  } finally {
    WebAssembly.instantiate = instantiate;
  }
  return memory;
}

// The cases that lean on the engine itself, for an engine too slow to start the app for each of them.
const engineCases = ["a trap ends the session", "an exhausted stack ends the session",
  "an exhausted stack in a callback from outside ends the session", "Environment.Exit in a callback ends the session",
  "a C# exception in a callback reaches the import's caller", "timers run in the order they are due, and a cancelled one ends",
  "HttpClient sends a request and reads its response", "a response's body arrives in parts", "C# cancels a request",
  "a part of the app loads when C# first needs it", "closing rejects a call that waits for an import"];

// Runs every case on its own session. Returns one line a case that failed or was left out, and the number that ran.
// `modules` is what every open() gets, `files` has the host's mount(), if its app uses files, and `server` is the address
// http-server.mjs answers below. `engineOnly` runs the engine cases alone. `starting` gets the name of each case before it
// runs.
export async function runCases({ collect, files, modules, open: start, server, engineOnly = false, starting = () => { } }) {
  const open = options => start({ modules, ...options });
  // host.mjs is bundled into the app and may load later than this file: whichever is first makes the shared object.
  const host = globalThis.behaviorState ??= {};
  const problems = [];
  const skipped = [];
  // What this engine throws for an exhausted stack: Firefox has its own error, the others a RangeError.
  const stackError = globalThis.InternalError ?? RangeError;
  const chosen = engineOnly ? engineCases.map(name => [name, cases[name]]) : Object.entries(cases);
  for (const [name, run] of chosen) {
    starting(name);
    Object.assign(host, { nest: undefined, signals: [], errors: [], callbackError: undefined, disposed: 0, openFiles: 0, gate: undefined, input: undefined, now: undefined, random: undefined });
    let app;
    try {
      app = await open({ stderr: line => host.errors.push(line) });
      // Long enough for a busy machine that opens the app several times, so a case that takes longer is stuck.
      const reason = await within(run(app, { ...assertions, host, collect, files, modules, open, server, stackError }), 60_000);
      if (reason !== undefined) skipped.push(`${name}: ${reason}`);
    } catch (error) {
      problems.push(`${name}: ${error?.stack?.includes(error.message) ? error.stack : `${error}\n${error?.stack}`}`);
    } finally {
      try { await app?.close(); } catch { /* A crashed session may refuse to close; the crash cases check it. */ }
    }
  }
  return { count: chosen.length, problems, skipped };
}

class Unfinished extends Error { }

function within(promise, milliseconds) {
  let timer;
  const limit = new Promise((_, reject) => {
    timer = setTimeout(() => reject(new Unfinished(`not finished after ${milliseconds} ms`)), milliseconds);
  });
  return Promise.race([promise, limit]).finally(() => clearTimeout(timer));
}

const assertions = {
  check(condition, message) { if (!condition) throw new Error(message); },
  equal(actual, expected, what) {
    if (!Object.is(actual, expected)) throw new Error(`${what}: ${String(actual)}, expected ${String(expected)}`);
  },
  async thrown(operation) {
    let value;
    try { value = await operation(); } catch (error) { return error; }
    throw new Error(`returned ${String(value)} instead of throwing`);
  },
  async thrownOrReturned(operation) { try { return await operation(); } catch (error) { return error; } },
  // Whether a promise settles without waiting for anything but queued reactions.
  settled: promise => Promise.race([promise.then(() => true, () => true),
    new Promise(resolve => setTimeout(() => resolve(false), 0))]),
};
