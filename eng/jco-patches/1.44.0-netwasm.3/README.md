# Jco 1.44.0 NetWasm patch

This patch changes the Component Model runtime that Jco puts into the bindings it
generates (`packages/jco-cm-runtime`), one part of its bindgen, and the network of its
WASI 0.3 provider for Node.js:

- It wakes the scheduler, rather than polling every 10 ms, when an event becomes
  pending, a subtask resolves or backpressure changes, so a guest waiting on the
  host resumes as soon as the host is done.
- A host read or write of a stream or future that the other end has yet to complete
  settles as soon as its event is pending. For a future Jco polls with `setInterval`,
  and for a stream it waits one macrotask more after the event: a guest resumed on the
  next macrotask runs before either, so a guest that wrote a line and then computed
  without waiting lost the line.
- It releases what finished streams and futures hold. A stream or future leaves its
  global map once both ends are dropped, a host-fed one with its host-held writer once
  its reader is dropped, and one the host reads leaves the component's tables once the
  host drops it or, for a future, once its read completes. Copy buffers live only as
  long as their copy.
- It copies the bytes of a host-fed `stream<u8>` to the guest in bulk as `Uint8Array`s
  rather than one at a time.
- The generated call leaves an async import's handles, strings and lists to the
  subtask's lowering, as it does for futures and streams: lowered twice, an owned
  resource was registered twice and a string or list was allocated twice.
- It has the fix for [GHSA-c4p3-6q4h-f4xq](https://github.com/bytecodealliance/jco/security/advisories/GHSA-c4p3-6q4h-f4xq),
  which is on Jco's main branch and not in 1.44.0: what the host answers to a call that
  the guest has canceled is dropped.
- A UDP receive that the guest cancels stops waiting (bytecodealliance/jco#2741). Before,
  it stayed in the provider's worker: it took the next datagram, a receive that followed
  failed, and the process did not end.
- A TCP connect or an HTTP request that the guest cancels ends at once and closes its
  connection, as does a socket that is closed while it connects and a response whose body
  is dropped, also while a read of it waits. Before, each kept the process alive until the
  other side answered. The trailers of a dropped body fail with `connection-terminated`.
  Both network changes are on Jco's main branch and not in preview3-shim 0.15.1
  (bytecodealliance/jco#2743 and bytecodealliance/jco#2747).

Jco 1.44.0 has what earlier patches added: stream reads that complete with the values
already supplied (bytecodealliance/jco#2435), `isComponentError`, yielded guests resumed
on the next macrotask, core modules returned as ranges of the component
(bytecodealliance/jco#2642) and bindings that do not read `JCO_DEBUG`. Its
`isComponentError` is on each instance's `_util`, not the module's.

The bindgen files replaced are one build of the bindgen component: the bindgen module, which embeds
the runtime, the small core modules beside it and the generated bindings that instantiate
them. They work only together, since the compiler decides the order of the modules'
imports. The patch is based on Jco tag `jco-v1.44.0` at commit `39bd7e2731e644a4906045a405f06f5320dcb84d`.

The authoritative build recipe lives in `NetWasm.NativeTools` at commit
`cc59c095a2dc0921b433eef0729e893f7144646b`. It pins the upstream source, patch, tool versions
and release identity, applies deterministic Rust path remapping, runs the runtime's and
the bindgen's tests, exercises the built files through jco-transpile's API, and rejects
build-machine paths before packaging.

To reproduce the checked-in replacements:

1. Check out the exact `NetWasm.NativeTools` builder commit recorded above.
2. Run its pinned builder:

   ```sh
   python3 eng/build-jco-bindgen.py \
     --output-dir /tmp/jco-bindgen-outputs \
     --receipt /tmp/jco-build-receipt.json \
     --cache /tmp/jco-build-cache
   ```

3. Run `eng/package-jco-bindgen-release.py` there to validate the receipt and
   deterministic archive.
4. Copy the validated files here and verify every SHA-256 digest in
   `patch-manifest.json`.

The files of the provider, `preview3-shim-*.js`, are built from Jco tag `preview3-shim-v0.15.1` at
commit `1979c5519745fd352f6f1d9f61204f7a777df367` with `preview3-shim-netwasm.patch`.
Without the patch the same build gives the files of the npm package, byte for byte. Of a worker,
the provider runs only the bundle, so the unbundled file stays as it is. To
reproduce them, with the Node.js and pnpm versions in `patch-manifest.json`:

```sh
git clone --branch preview3-shim-v0.15.1 https://github.com/bytecodealliance/jco && cd jco
git apply PATH/TO/preview3-shim-netwasm.patch
pnpm install --frozen-lockfile --ignore-scripts --filter @bytecodealliance/preview3-shim...
pnpm --filter @bytecodealliance/preview3-shim run build
```

Keep changes to the Jco build procedure in `NetWasm.NativeTools`; this directory
retains the consumed files, reviewable source patch, license and pinned
provenance only. The path remapping is part of the artifact contract because
unmapped Rust panic locations expose the producing machine's build paths.

The staging script verifies the original upstream artifacts, the source patches,
the upstream license and the rebuilt replacements before publishing a toolchain
asset generation.
