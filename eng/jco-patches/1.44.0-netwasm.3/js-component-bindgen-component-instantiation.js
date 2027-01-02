"use components";
export function instantiate(getCoreModule, imports, instantiateCore, options) {
  const WebAssembly = options?.shim?.globals?.WebAssembly ?? globalThis.WebAssembly;
  if (typeof instantiateCore === 'undefined') {
    if (typeof WebAssembly === 'undefined') throw new Error('no WebAssembly implementation is available: pass instantiateCore or options.shim.globals.WebAssembly');
    instantiateCore = (module, importObject) => WebAssembly.instantiate(module, importObject);
  }
  
  let dv = new DataView(new ArrayBuffer());
  const dataView = mem => dv.buffer === mem.buffer ? dv : dv = new DataView(mem.buffer);
  
  function toUint64(val) {
    const converted = BigInt(val)
    
    return BigInt.asUintN(64, converted);
  }
  
  
  function toUint32(val) {
    
    return val >>> 0;
  }
  
  
  function _isValidNumericPrimitive(ty, v) {
    if (v === undefined || v === null) { return false; }
    switch (ty) {
      case 'bool':
      return v === 0 || v === 1;
      break;
      case 'u8':
      return typeof v === 'number' && Number.isInteger(v) && v >= 0 && v <= 255;
      break;
      case 's8':
      return typeof v === 'number' && Number.isInteger(v) && v >= -128 && v <= 127;
      break;
      case 'u16':
      return typeof v === 'number' && Number.isInteger(v) && v >= 0 && v <= 65535;
      break;
      case 's16':
      return typeof v === 'number' && Number.isInteger(v) && v >= -32768 && v <= 32767;
      case 'u32':
      return typeof v === 'number' && Number.isInteger(v) && v >= 0 && v <= 4_294_967_295;
      case 's32':
      return typeof v === 'number' && Number.isInteger(v) && v >= -2_147_483_648 && v <= 2_147_483_647;
      case 'u64':
      return typeof v === 'bigint' && v >= 0 && v <= 18_446_744_073_709_551_615n;
      case 's64':
      return typeof v === 'bigint' && v >= -9223372036854775808n && v <= 9223372036854775807n;
      break;
      case 'f32':
      case 'f64': return typeof v === 'number';
      default:
      return false;
    }
    return true;
  }
  
  function _requireValidNumericPrimitive(ty, v) {
    if (v === undefined  || v === null || !_isValidNumericPrimitive(ty, v)) {
      throw new TypeError(`invalid ${ty} value [${v}]`);
    }
    return true;
  }
  const utf16Decoder = new TextDecoder('utf-16', { fatal: true, ignoreBOM: true });
  
  const isLE = new Uint8Array(new Uint16Array([1]).buffer)[0] === 1;
  
  function _utf16AllocateAndEncode(str, realloc, memory) {
    if (typeof str !== 'string') {
      throw new TypeError('expected a string, received [' + typeof str + ']');
    }
    const len = str.length;
    const ptr = realloc(0, 0, 2, len * 2);
    const out = new Uint16Array(memory.buffer, ptr, len);
    const put = isLE
    ? (i, ch) => { out[i] = ch; }
    : (i, ch) => { out[i] = (ch & 0xff) << 8 | ch >>> 8; };
    for (let i = 0; i < len; i++) {
      let ch = str.charCodeAt(i);
      if ((ch & 0xf800) === 0xd800) {
        if (ch < 0xdc00 && i + 1 < len && (str.charCodeAt(i + 1) & 0xfc00) === 0xdc00) {
          put(i++, ch);
          ch = str.charCodeAt(i);
        } else {
          // Unpaired surrogates are replaced, as when converting to a `USVString`
          ch = 0xfffd;
        }
      }
      put(i, ch);
    }
    return { ptr, len };
  }
  
  
  function _compactUtf16Decode(memory, ptr, taggedLength) {
    ptr >>>= 0;
    taggedLength >>>= 0;
    if (ptr % 2 !== 0) { throw new RangeError('unaligned compact UTF-16 string'); }
    if (taggedLength & 0x80000000) {
      return utf16Decoder.decode(new Uint8Array(memory.buffer, ptr, (taggedLength & 0x7fffffff) * 2));
    }
    const bytes = new Uint8Array(memory.buffer, ptr, taggedLength);
    let value = '';
    // TextDecoder('latin1') uses Windows-1252, which changes
    // bytes 0x80..0x9f. The ABI maps every byte directly.
    for (let i = 0; i < bytes.length; i += 0x8000) {
      value += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
    }
    return value;
  }
  
  
  function _compactUtf16AllocateAndEncode(str, realloc, memory) {
    if (typeof str !== 'string') { throw new TypeError('expected a string'); }
    if (str.length >= 0x80000000) { throw new RangeError('compact UTF-16 string is too long'); }
    for (let i = 0; i < str.length; i++) {
      if (str.charCodeAt(i) > 0xff) {
        const encoded = _utf16AllocateAndEncode(str, realloc, memory);
        return { ...encoded, len: (encoded.len | 0x80000000) >>> 0 };
      }
    }
    const ptr = realloc(0, 0, 2, str.length) >>> 0;
    if (ptr % 2 !== 0) { throw new RangeError('unaligned compact UTF-16 allocation'); }
    const bytes = new Uint8Array(memory.buffer, ptr, str.length);
    for (let i = 0; i < str.length; i++) { bytes[i] = str.charCodeAt(i); }
    return { ptr, len: str.length };
  }
  
  const TEXT_DECODER_UTF8 = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true });
  const TEXT_ENCODER_UTF8 = new TextEncoder();
  
  function _utf8AllocateAndEncode(s, realloc, memory) {
    if (typeof s !== 'string') {
      throw new TypeError('expected a string, received [' + typeof s + ']');
    }
    if (s.length === 0) { return { ptr: 1, len: 0 }; }
    // Compute the exact allocation size up front. Some older preview1
    // adapters only support an initial allocation, not a subsequent shrink.
    let len = 0;
    for (let i = 0; i < s.length; i++) {
      const ch = s.charCodeAt(i);
      if (ch < 0x80) { len += 1; }
      else if (ch < 0x800) { len += 2; }
      else if (ch >= 0xd800 && ch <= 0xdbff &&
      i + 1 < s.length &&
      (s.charCodeAt(i + 1) & 0xfc00) === 0xdc00) {
        len += 4;
        i++;
      } else { len += 3; }
    }
    const ptr = realloc(0, 0, 1, len);
    const out = new Uint8Array(memory.buffer, ptr, len);
    let { read, written } = TEXT_ENCODER_UTF8.encodeInto(s, out);
    if (read !== s.length || written !== len) {
      // An encoder may stop before the end although the allocation has
      // room: Node.js 26.13 leaves out a final character in U+0400 to
      // U+07FF of a string longer than 32 code units. Encode the rest
      // here, measuring scalars the same way as the sizing loop above.
      const failure = 'failed to encode whole string';
      if (read >>> 0 !== read || read > s.length ||
      written >>> 0 !== written || written > len) {
        throw new Error(failure);
      }
      // Resuming inside a surrogate pair would encode its second half
      // as a lone surrogate.
      if (read > 0 && (s.charCodeAt(read - 1) & 0xfc00) === 0xd800 &&
      (s.charCodeAt(read) & 0xfc00) === 0xdc00) {
        throw new Error(failure);
      }
      for (let i = read; i < s.length; i++) {
        let scalar = s.charCodeAt(i);
        let size = 3;
        if (scalar < 0x80) { size = 1; }
        else if (scalar < 0x800) { size = 2; }
        else if ((scalar & 0xf800) === 0xd800) {
          const next = s.charCodeAt(i + 1);
          if (scalar < 0xdc00 && (next & 0xfc00) === 0xdc00) {
            scalar = 0x10000 + ((scalar - 0xd800) << 10) + (next - 0xdc00);
            size = 4;
            i++;
          } else {
            // A lone surrogate encodes as U+FFFD, as TextEncoder does.
            scalar = 0xfffd;
          }
        }
        if (written + size > len) { throw new Error(failure); }
        
        // Write the lead byte, then six bits of the scalar in each
        // continuation byte.
        if (size === 1) {
          out[written++] = scalar;
          continue;
        }
        if (size === 2) {
          out[written++] = 0xc0 | (scalar >> 6);
        } else if (size === 3) {
          out[written++] = 0xe0 | (scalar >> 12);
        } else {
          out[written++] = 0xf0 | (scalar >> 18);
          out[written++] = 0x80 | ((scalar >> 12) & 0x3f);
        }
        if (size > 2) { out[written++] = 0x80 | ((scalar >> 6) & 0x3f); }
        out[written++] = 0x80 | (scalar & 0x3f);
      }
      if (written !== len) { throw new Error(failure); }
    }
    return { ptr, len };
  }
  
  const T_FLAG = 1 << 30;
  const T_OWN = 2 ** 32;
  const HANDLE_INDEX_SPACES = new Map();
  const WebAssemblyRuntimeError = WebAssembly.RuntimeError;
  
  function getHandleIndexSpace(key) {
    let space = HANDLE_INDEX_SPACES.get(key);
    if (space === undefined) {
      // One index space per component instance (Canonical ABI
      // `inst.handles`): resource handles, waitables, waitable sets and
      // error contexts share it. Freed indices are reused LIFO, as
      // `Table.add` does. Index 0 is never a handle.
      space = {
        next: 1,
        free: [],
        alloc() {
          if (this.free.length > 0) { return this.free.pop(); }
          // (Canonical ABI `Table.add` traps past `Table.MAX_LENGTH`)
          if (this.next > 2 ** 28 - 1) { throw new WebAssemblyRuntimeError('handle table full'); }
          return this.next++;
        },
        release(idx) { this.free.push(idx); },
      };
      HANDLE_INDEX_SPACES.set(key, space);
    }
    return space;
  }
  
  
  function rscTableCreateOwn(table, rep) {
    // Reps are u32: one from a core function arrives as a signed i32
    rep >>>= 0;
    table._createdReps.add(rep);
    const handle = getHandleIndexSpace(table._componentIdx ?? table).alloc();
    table[handle * 2] = 0;
    table[handle * 2 + 1] = rep + T_OWN;
    return handle;
  }
  
  
  function rscTableGet(table, handle) {
    const scope = table[handle * 2];
    const val = table[handle * 2 + 1];
    const own = val >= T_OWN;
    const rep = own ? val - T_OWN: val;
    // (a freed or never allocated index has no entry in this table: its
    // index may belong to another handle kind of the instance; `handle << 1`
    // would wrap at 2 ** 31 and alias a live entry)
    // Zero reps are valid; freed entries are identified by the scope flag.
    if (val === undefined || (scope & T_FLAG) !== 0) {
      const owner = table._resourcePeers?.find(peer =>
      peer[handle * 2 + 1] !== undefined && (peer[handle * 2] & T_FLAG) === 0);
      if (owner) {
        throw new WebAssemblyRuntimeError(`handle index ${handle} used with the wrong type, expected ${table._resourceKind} but found a different ${owner._resourceKind}`);
      }
      throw new WebAssemblyRuntimeError(`unknown handle index ${handle >>> 0}`);
    }
    return { rep, scope, own };
  }
  
  const RESOURCE_SCOPE_TASKS = new Map();
  
  function rscTableRemove(table, handle, requireOwn = false) {
    const scope = table[handle * 2];
    const val = table[handle * 2 + 1];
    const own = val >= T_OWN;
    const rep = own ? val - T_OWN: val;
    // A borrowed entry can store zero without being freed.
    if (val === undefined || (scope & T_FLAG) !== 0) {
      const owner = table._resourcePeers?.find(peer =>
      peer[handle * 2 + 1] !== undefined && (peer[handle * 2] & T_FLAG) === 0);
      if (owner) {
        throw new WebAssemblyRuntimeError(`handle index ${handle} used with the wrong type, expected ${table._resourceKind} but found a different ${owner._resourceKind}`);
      }
      throw new WebAssemblyRuntimeError(`unknown handle index ${handle >>> 0}`);
    }
    if (requireOwn && !own) {
      throw new WebAssemblyRuntimeError('cannot lift a borrow handle as own');
    }
    if (own && scope !== 0) {
      throw new WebAssemblyRuntimeError('cannot remove owned resource while borrowed');
    }
    const borrowTask = own ? undefined : RESOURCE_SCOPE_TASKS.get(scope);
    // Mark the slot freed and give its index back to the instance's space.
    table[handle * 2] = T_FLAG;
    table[handle * 2 + 1] = 0;
    getHandleIndexSpace(table._componentIdx ?? table).release(handle);
    borrowTask?.removeBorrowedHandle();
    return { rep, scope, own };
  }
  
  let RESOURCE_SCOPE_ID = 0;
  
  let curResourceBorrows = [];
  const ASYNC_STATE = new Map();
  
  function promiseWithResolvers() {
    if (Promise.withResolvers) {
      return Promise.withResolvers();
    } else {
      let resolve;
      let reject;
      const promise = new Promise((res, rej) => {
        resolve = res;
        reject = rej;
      });
      return { promise, resolve, reject };
    }
  }
  const _debugLog = (options?.debug ?? !!globalThis?.process?.env?.JCO_DEBUG) ? (message, ...args) => console.debug(message, ...args) : () => {};
  class Waitable {
    #componentIdx;
    
    #pendingEventFn = null;
    
    #promise;
    #resolve;
    #reject;
    
    #waitableSet = null;
    
    #hasSyncWaiter = false;
    
    #idx = null; // to component-global waitables
    
    target;
    
    constructor(args) {
      const { componentIdx, target } = args;
      this.#componentIdx = componentIdx;
      this.target = args.target;
      this.#resetPromise();
    }
    
    componentIdx() { return this.#componentIdx; }
    isInSet() { return this.#waitableSet !== null; }
    
    // Whether a synchronous built-in is blocked waiting on this waitable.
    hasSyncWaiter() { return this.#hasSyncWaiter; }
    setSyncWaiter(value) { this.#hasSyncWaiter = value; }
    
    idx() { return this.#idx; }
    setIdx(idx) {
      if (idx === 0) { throw new Error("waitable idx cannot be zero"); }
      this.#idx = idx;
    }
    
    setTarget(tgt) { this.target = tgt; }
    
    #resetPromise() {
      const { promise, resolve, reject } = promiseWithResolvers()
      this.#promise = promise;
      this.#resolve = resolve;
      this.#reject = reject;
    }
    
    resolve() { this.#resolve(); }
    reject(err) { this.#reject(err); }
    promise() { return this.#promise; }
    
    hasPendingEvent() {
      // _debugLog('[Waitable#hasPendingEvent()]', {
        //     componentIdx: this.#componentIdx,
        //     waitable: this,
        //     waitableSet: this.#waitableSet,
        //     hasPendingEvent: this.#pendingEventFn !== null,
        // });
        return this.#pendingEventFn !== null;
      }
      
      setPendingEvent(fn) {
        _debugLog('[Waitable#setPendingEvent()] args', {
          waitable: this,
          inSet: this.#waitableSet,
        });
        this.#pendingEventFn = fn;
      }
      
      getPendingEvent() {
        _debugLog('[Waitable#getPendingEvent()] args', {
          waitable: this,
          inSet: this.#waitableSet,
          hasPendingEvent: this.#pendingEventFn !== null,
        });
        if (this.#pendingEventFn === null) { return null; }
        const eventFn = this.#pendingEventFn;
        this.#pendingEventFn = null;
        const e = eventFn();
        this.#resetPromise();
        return e;
      }
      
      join(waitableSet) {
        _debugLog('[Waitable#join()] args', {
          waitable: this,
          waitableSet: waitableSet,
          isRemoval: waitableSet === null,
        });
        
        if (waitableSet === undefined) {
          throw new TypeError('waitable set must be not be undefined');
        }
        
        if (this.#waitableSet) {
          this.#waitableSet.removeWaitable(this);
        }
        
        this.#waitableSet = waitableSet;
        
        if (waitableSet) {
          this.#waitableSet.addWaitable(this);
        }
      }
      
      drop() {
        _debugLog('[Waitable#drop()] args', {
          componentIdx: this.#componentIdx,
          waitable: this,
        });
        this.join(null);
      }
      
      async waitForPendingEvent(args) {
        const { cstate } = args;
        if (!cstate) { throw new TypeError('missing component state'); }
        
        if (this.#waitableSet !== null || this.#hasSyncWaiter) {
          throw new Error("waitable is already in a set/has a sync waiter");
        }
        this.#hasSyncWaiter = true;
        try {
          await cstate.waitUntil({
            cancellable: false,
            readyFn: () => this.hasPendingEvent(),
          });
        } finally {
          this.#hasSyncWaiter = false;
        }
      }
      
    }
    const INSTANCE_FLAGS = new Map();
    const STORE_TRAP = { error: null, stopped: false, resourceTables: [], stopWaiters: new Set(), disposed: new WeakSet(), onTrap: options?.onTrap ?? null, trapsReported: new WeakSet() };
    const ASYNC_TASKS_BY_COMPONENT_IDX = new Map();
    const STORE_ASYNC_STATE = { deadlockCheck: null, pendingHostOperations: 0, hostOperationsByComponent: null, idleWaiters: new Set(), syncCalls: [], heldResumptions: [] };
    
    function _isIdle() {
      if (STORE_TRAP.error !== null) { return true; }
      for (const [componentIdx, metas] of ASYNC_TASKS_BY_COMPONENT_IDX) {
        if (componentIdx !== -1 && metas.length > 0) { return false; }
      }
      return true;
    }
    function _checkIdle() {
      
      if (STORE_ASYNC_STATE.idleWaiters.size === 0 || !_isIdle()) { return; }
      const waiters = [...STORE_ASYNC_STATE.idleWaiters];
      STORE_ASYNC_STATE.idleWaiters.clear();
      for (const resolve of waiters) { resolve(); }
    }
    
    const CORE_TRAP_MESSAGES = new Map([
    ['unreachable', "wasm trap: wasm `unreachable` instruction executed"],
    ['memory access out of bounds', "wasm trap: out of bounds memory access"],
    ['divide by zero', "wasm trap: integer divide by zero"],
    ['remainder by zero', "wasm trap: integer divide by zero"],
    ['divide result unrepresentable', "wasm trap: integer overflow"],
    ['float unrepresentable in integer range', "wasm trap: invalid conversion to integer"],
    ['table index is out of bounds', "wasm trap: undefined element: out of bounds table access"],
    ['function signature mismatch', "wasm trap: indirect call type mismatch"],
    ['call stack exhausted', "wasm trap: call stack exhausted"],
    ]);
    function _normalizeCoreTrap(err) {
      if (!(err instanceof WebAssemblyRuntimeError)) { return err; }
      const message = CORE_TRAP_MESSAGES.get(err.message);
      if (message !== undefined) { err.message = message; }
      return err;
    }
    
    function _reportTrap(err) {
      // Stopping an instance goes through the same path as a trap
      if (STORE_TRAP.onTrap === null || STORE_TRAP.stopped) { return; }
      if (!(err instanceof WebAssemblyRuntimeError) || STORE_TRAP.trapsReported.has(err)) { return; }
      STORE_TRAP.trapsReported.add(err);
      err = _normalizeCoreTrap(err);
      // Not the runtime's to handle, whose own unwinding is under way
      try { STORE_TRAP.onTrap(err); } catch (e) { queueMicrotask(() => { throw e; }); }
    }
    
    // Trap a call of a non-async-typed function that can no longer go on.
    //
    // In the Canonical ABI (`canon_lift`, `not ft.async_`), whenever a thread of
    // such a call blocks or exits without switching to another thread, the call
    // resumes a ready thread of its instance, and traps if there is none. The
    // decision is taken where the thread blocks, so this runs as each thread
    // within the call blocks or exits, and when the deadlock check runs.
    //
    // The call goes on while a thread of its instance is ready; while a stack
    // within the call has not blocked (it is running, about to resume, or in a
    // host call, where the host is still running on it); or while host work its
    // instance started is pending, which may make one of its threads ready.
    // Threads of other instances are never candidates.
    function _checkSyncCallBlocked() {
      if (STORE_TRAP.error !== null || STORE_TRAP.stopped) { return false; }
      const call = STORE_ASYNC_STATE.syncCalls.at(-1);
      if (call === undefined || call.task.isResolvedState() || call.task.isRejected()) { return false; }
      const hostOperations = STORE_ASYNC_STATE.hostOperationsByComponent;
      // (host work of an unknown instance may be the call's)
      if (hostOperations?.has(call.componentIdx) || hostOperations?.has(-1)) {
        return false;
      }
      for (const state of ASYNC_STATE.values()) {
        if (state.componentIdx() === call.componentIdx && state.hasSyncCallCandidate()) { return false; }
        if (state.hasRunningStackWithin(call)) { return false; }
      }
      _trapBlockedStore(call);
      return true;
    }
    
    // Trap the store because it cannot make progress, failing every unresolved
    // task that waits. `syncCall` is the call of a non-async-typed function that
    // blocked, when that is why the store cannot make progress.
    function _trapBlockedStore(syncCall) {
      const suspendedTasks = new Set();
      for (const state of ASYNC_STATE.values()) {
        for (const meta of state.suspendedTaskMetas()) {
          suspendedTasks.add(meta.task);
        }
      }
      
      const unresolvedRoots = new Set();
      for (const task of suspendedTasks) {
        const root = task.getRootTask();
        if (!root.isResolvedState()) { unresolvedRoots.add(root); }
      }
      // A task whose threads have all exited unresolved is not pending work:
      // it can never run again. Whoever waits on it is blocked for good.
      const exitedTasks = new Set();
      for (const state of ASYNC_STATE.values()) {
        for (const task of state.unresolvedExitedTasks()) {
          exitedTasks.add(task);
          unresolvedRoots.add(task.getRootTask());
        }
      }
      
      // With a call of a non-async-typed function in progress, nothing but
      // its instance's threads may run until it returns, so running out of
      // ready threads is that call blocking with none to switch to (Canonical
      // ABI `canon_lift`), rather than a deadlock of the event loop.
      if (syncCall !== undefined) {
        unresolvedRoots.add(syncCall.task.getRootTask());
      }
      if (unresolvedRoots.size === 0) { return; }
      
      const err = new WebAssemblyRuntimeError(
      syncCall === undefined
      ? 'wasm trap: deadlock detected: event loop cannot make further progress'
      : 'cannot block a synchronous task before returning'
      );
      // Which tasks were waiting, and on whose behalf. The message stays
      // exactly what the Canonical ABI calls for, so this rides alongside
      // it: a deadlock reported from a real program is otherwise a bare
      // sentence, and the state that produced it is gone by the time
      // anyone reads the failure.
      const describeTask = (task) => ({
        taskID: task.id(),
        componentIdx: task.componentIdx(),
        state: task.taskState(),
        rootTaskID: task.getRootTask().id(),
      });
      err.deadlockDetail = {
        pendingHostOperations: STORE_ASYNC_STATE.pendingHostOperations,
        suspendedTasks: [...suspendedTasks].map(describeTask),
        // (a task whose threads all exited unresolved is often what the
        // others wait on)
        exitedTasks: [...exitedTasks].map(describeTask),
        unresolvedRootTaskIDs: [...unresolvedRoots].map((root) => root.id()),
      };
      STORE_TRAP.error = err;
      for (const root of unresolvedRoots) {
        root.setErrored(err);
        root.reject(err);
      }
      // Exited tasks are rejected too: a synchronous caller waits on the
      // callee task itself, not on its own root.
      for (const task of [...suspendedTasks, ...exitedTasks]) {
        if (!task.isResolvedState() && unresolvedRoots.has(task.getRootTask())) {
          task.setErrored(err);
          task.reject(err);
        }
      }
      // A deadlock is a trap of the whole store: no instance may be entered again.
      for (const state of ASYNC_STATE.values()) { state.markTrapped(err); }
      for (const state of ASYNC_STATE.values()) {
        state.abandonLockWaiters();
        state.abandonEntrySlotWaiters();
      }
      for (const state of ASYNC_STATE.values()) { state.runTickLoop(); }
    }
    
    function _checkForDeadlock() {
      if (STORE_ASYNC_STATE.deadlockCheck !== null || STORE_TRAP.error !== null) { return; }
      STORE_ASYNC_STATE.deadlockCheck = setTimeout(() => {
        STORE_ASYNC_STATE.deadlockCheck = null;
        if (STORE_TRAP.error !== null) { return; }
        // A call of a non-async-typed function decides for itself whether it
        // can go on: host work of the instances it holds back cannot help it.
        const syncCall = STORE_ASYNC_STATE.syncCalls.at(-1);
        if (syncCall !== undefined && !syncCall.task.isResolvedState() && !syncCall.task.isRejected()) {
          _checkSyncCallBlocked();
          return;
        }
        if (STORE_ASYNC_STATE.pendingHostOperations > 0) { return; }
        for (const state of ASYNC_STATE.values()) {
          if (state.hasPendingSchedulerWork()) {
            state.runTickLoop();
            return;
          }
        }
        _trapBlockedStore(undefined);
      }, 0);
    }
    
    class RepTable {
      // Sentinel marking a freed slot; the freelist link for a freed slot
      // lives in the odd cell. This keeps get()/contains()/remove() on freed
      // reps well-defined (previously they returned/corrupted freelist links).
      static FREE = Symbol('RepTable.free');
      
      #data = [0, null];
      #size = 0;
      #target;
      // An index space shared with the other handle kinds of a component
      // instance (see `getHandleIndexSpace`); without one, this table keeps
      // its own free list.
      #space = null;
      
      constructor(args) {
        this.target = args?.target;
        this.#space = args?.space ?? null;
      }
      
      data() { return this.#data; }
      
      // Slot of `rep` in `#data`, or -1 if `rep` is outside the table (Canonical
      // ABI `Table.get`, `Table.MAX_LENGTH`). `rep << 1` would wrap at 2 ** 31
      // and alias a live entry.
      #slot(rep) {
        if (!Number.isInteger(rep) || rep <= 0 || rep > 2 ** 28 - 1) { return -1; }
        const idx = rep * 2;
        return idx < this.#data.length ? idx : -1;
      }
      
      insert(val) {
        if (this.#space !== null) {
          const rep = this.#space.alloc();
          this.#data[rep * 2] = val;
          this.#data[rep * 2 + 1] = null;
          this.#size += 1;
          return rep;
        }
        _debugLog('[RepTable#insert()] args', { val, target: this.target });
        const freeIdx = this.#data[0];
        if (freeIdx === 0) {
          // (Canonical ABI `Table.add`)
          const rep = this.#data.length >> 1;
          if (rep > 2 ** 28 - 1) { throw new WebAssemblyRuntimeError('handle table full'); }
          this.#data.push(val);
          this.#data.push(null);
          _debugLog('[RepTable#insert()] inserted', { val, target: this.target, rep });
          this.#size += 1;
          return rep;
        }
        const placementIdx = freeIdx * 2;
        if (this.#data[placementIdx] !== RepTable.FREE) {
          throw new Error('corrupt rep table freelist: head does not point at a freed slot');
        }
        this.#data[0] = this.#data[placementIdx + 1];
        this.#data[placementIdx] = val;
        this.#data[placementIdx + 1] = null;
        _debugLog('[RepTable#insert()] inserted', { val, target: this.target, rep: freeIdx });
        this.#size += 1;
        return freeIdx;
      }
      
      get(rep) {
        _debugLog('[RepTable#get()] args', { rep, target: this.target });
        if (rep === 0) { throw new WebAssemblyRuntimeError('invalid resource rep during get, (cannot be 0)'); }
        
        const baseIdx = this.#slot(rep);
        if (baseIdx < 0) { return undefined; }
        const val = this.#data[baseIdx];
        if (val === RepTable.FREE) { return undefined; }
        return val;
      }
      
      contains(rep) {
        _debugLog('[RepTable#contains()] args', { rep, target: this.target });
        if (rep === 0) { throw new WebAssemblyRuntimeError('invalid resource rep during contains, (cannot be 0)'); }
        
        const baseIdx = this.#slot(rep);
        if (baseIdx < 0) { return false; }
        const val = this.#data[baseIdx];
        return val !== RepTable.FREE && !!val;
      }
      
      remove(rep) {
        _debugLog('[RepTable#remove()] args', { rep, target: this.target });
        if (rep === 0) { throw new WebAssemblyRuntimeError('invalid resource rep during remove, (cannot be 0)'); }
        const baseIdx = this.#slot(rep);
        if (baseIdx < 0) {
          throw new WebAssemblyRuntimeError(`unknown handle index ${rep >>> 0}`);
        }
        if (this.#space !== null) {
          const val = this.#data[baseIdx];
          if (val === undefined || val === RepTable.FREE) {
            throw new WebAssemblyRuntimeError(`unknown handle index ${rep >>> 0}`);
          }
          this.#data[baseIdx] = RepTable.FREE;
          this.#data[baseIdx + 1] = null;
          this.#size -= 1;
          this.#space.release(rep);
          return val;
        }
        const val = this.#data[baseIdx];
        if (val === RepTable.FREE) {
          throw new WebAssemblyRuntimeError(`double removal of rep [${rep >>> 0}] (already freed)`);
        }
        
        this.#data[baseIdx] = RepTable.FREE;
        this.#data[baseIdx + 1] = this.#data[0];
        this.#data[0] = rep;
        this.#size -= 1;
        
        return val;
      }
      
      size() { return this.#size; }
      
      clear() {
        _debugLog('[RepTable#clear()] args', { target: this.target });
        if (this.#space) {
          for (let rep = 1; rep < this.#data.length / 2; rep++) {
            if (this.#data[rep * 2 + 1] === null && this.#data[rep * 2] !== RepTable.FREE) {
              this.#space.release(rep);
            }
          }
        }
        this.#size = 0;
        this.#data = [0, null];
      }
    }
    
    class ComponentAsyncState {
      static EVENT_HANDLER_EVENTS = [ 'backpressure-change' ];
      
      static TickResult = {
        // no suspended tasks remain
        DONE: 'done',
        // a suspended task was resumed (more may be ready)
        RESUMED: 'resumed',
        // suspended tasks remain but none were ready
        IDLE: 'idle',
      };
      
      #componentIdx;
      #callingAsyncImport = false;
      #syncImportWait;
      #lockHolderTaskID = null;
      #lockWaiters = [];
      #numWaitingToEnter = 0;
      #enteringTaskID = null;
      #entrySlotWaiters = [];
      #entrySlotOfferedTo = null;
      #lockHandoffScheduled = false;
      #pendingTaskStarts = 0;
      #parkedTasks = new Map();
      // Suspended threads, oldest first (a Map iterates in insertion
      // order, so no separate queue is kept for them).
      #suspendedThreadsByRef = new Map();
      // Tasks whose threads all exited before they resolved.
      #unresolvedExits = new Set();
      #errored = null;
      #trapped = false;
      #trapError = null;
      #backpressure = 0;
      #backpressureWaiters = 0n;
      
      #handlerMap = new Map();
      #nextHandlerID = 0n;
      
      // Cancels the scheduled tick while the tick loop runs.
      #tickLoop = null;
      
      // Runs the callback on the next macrotask, after the current microtasks have
      // drained, as setTimeout(callback, 0) would, but without its minimum delay:
      // Node.js clamps it to 1 ms and browsers to 4 ms once timers nest, which a
      // guest that yields often pays on every yield. Returns a cancel function.
      static #onNextMacrotask(callback) {
        if (typeof setImmediate === 'function') {
          const handle = setImmediate(callback);
          return () => clearImmediate(handle);
        }
        if (typeof MessageChannel === 'function') {
          const channel = new MessageChannel();
          let cancelled = false;
          channel.port1.onmessage = () => {
            channel.port1.close();
            if (!cancelled) { callback(); }
          };
          channel.port2.postMessage(null);
          return () => { cancelled = true; channel.port1.close(); };
        }
        const handle = setTimeout(callback, 0);
        return () => clearTimeout(handle);
      }
      
      static #afterDelay(callback, ms) {
        const handle = setTimeout(callback, ms);
        return () => clearTimeout(handle);
      }
      
      #onExclusiveReleaseHandlers;
      
      #mayLeave = true;
      
      handles;
      subtasks;
      threads;
      
      constructor(args) {
        this.#componentIdx = args.componentIdx;
        this.handles = new RepTable({
          target: `component [${this.#componentIdx}] handles (waitable objects)`,
          space: getHandleIndexSpace(this.#componentIdx),
        });
        this.subtasks = new RepTable({ target: `component [${this.#componentIdx}] subtasks` });
        this.threads = new RepTable({ target: `component [${this.#componentIdx}] threads` });
      };
      
      componentIdx() { return this.#componentIdx; }
      
      get mayLeave() {
        const flags = INSTANCE_FLAGS.get(this.#componentIdx);
        return flags === undefined ? this.#mayLeave : flags.value === 1;
      }
      set mayLeave(value) {
        if (typeof value !== 'boolean') { throw new TypeError('mayLeave must be a boolean'); }
        this.#mayLeave = value;
        const flags = INSTANCE_FLAGS.get(this.#componentIdx);
        if (flags !== undefined) { flags.value = value ? 1 : 0; }
      }
      
      errored() { return this.#errored !== null; }
      setErrored(err) {
        _debugLog('[ComponentAsyncState#setErrored()] component errored', { err, componentIdx: this.#componentIdx });
        if (this.#errored) { return; }
        if (!err) {
          err = new Error('error elswehere (see other component instance error)')
          err.componentIdx = this.#componentIdx;
        }
        this.#errored = err;
      }
      
      markTrapped(err) {
        if (!(err instanceof WebAssemblyRuntimeError)) {
          return false;
        }
        err = _normalizeCoreTrap(err);
        this.#trapped = true;
        if (this.#trapError === null) { this.#trapError = err; }
        _debugLog('[ComponentAsyncState#markTrapped()] component trapped', { err, componentIdx: this.#componentIdx });
        if (STORE_TRAP.error === null) { STORE_TRAP.error = err; }
        _reportTrap(err);
        _checkIdle();
        return true;
      }
      
      isTrapped() { return this.#trapped; }
      // For work that was already under way or queued when the instance
      // trapped: it fails with that trap (nothing runs after a trap).
      throwIfInterrupted() {
        if (STORE_TRAP.stopped) { throw STORE_TRAP.error; }
        if (this.#trapped) {
          throw this.#trapError ?? new WebAssemblyRuntimeError("wasm trap: cannot enter component instance");
        }
      }
      throwIfTrapped() {
        if (STORE_TRAP.stopped) { throw STORE_TRAP.error; }
        if (this.#trapped) {
          throw new WebAssemblyRuntimeError("wasm trap: cannot enter component instance");
        }
      }
      
      callingSyncImport(val) {
        if (val === undefined) { return this.#callingAsyncImport; }
        if (typeof val !== 'boolean') { throw new TypeError('invalid setting for async import'); }
        const prev = this.#callingAsyncImport;
        this.#callingAsyncImport = val;
        if (prev === true && this.#callingAsyncImport === false) {
          this.#notifySyncImportEnd();
        }
      }
      
      #notifySyncImportEnd() {
        const existing = this.#syncImportWait;
        this.#syncImportWait = undefined;
        existing?.resolve();
      }
      
      async waitForSyncImportCallEnd() {
        await (this.#syncImportWait ??= promiseWithResolvers()).promise;
      }
      
      setBackpressure(v) {
        this.#backpressure = v;
        for (const handler of [...(this.#handlerMap.get('backpressure-change') ?? [])]) {
          handler.fn(v);
        }
        return this.#backpressure;
      }
      getBackpressure() { return this.#backpressure; }
      
      incrementBackpressure() {
        const current = this.#backpressure;
        if (current < 0 || current > 2**16) {
          throw new Error(`invalid current backpressure value [${current}]`);
        }
        const newValue = this.getBackpressure() + 1;
        if (newValue >= 2**16) {
          throw new WebAssemblyRuntimeError('backpressure counter overflow');
        }
        return this.setBackpressure(newValue);
      }
      
      decrementBackpressure() {
        const current = this.#backpressure;
        if (current < 0 || current > 2**16) {
          throw new Error(`invalid current backpressure value [${current}]`);
        }
        // Canonical ABI `backpressure.dec`: trap if the counter would go
        // below zero.
        const newValue = current - 1;
        if (newValue < 0) {
          throw new WebAssemblyRuntimeError('backpressure counter underflow');
        }
        return this.setBackpressure(newValue);
      }
      hasBackpressure() { return this.#backpressure > 0; }
      
      waitForBackpressure() {
        if (!this.hasBackpressure()) { return Promise.resolve(null); }
        this.addBackpressureWaiter();
        return new Promise((resolve) => {
          let pending = true;
          const handlerID = this.registerHandler({
            event: 'backpressure-change',
            fn: (bp) => {
              if (bp !== 0 || !pending) { return; }
              pending = false;
              this.removeHandler({ event: 'backpressure-change', handlerID });
              this.removeBackpressureWaiter();
              resolve(null);
            },
          });
        });
      }
      
      registerHandler(args) {
        const { event, fn } = args;
        if (!event) { throw new Error("missing handler event"); }
        if (!fn) { throw new Error("missing handler fn"); }
        
        if (!ComponentAsyncState.EVENT_HANDLER_EVENTS.includes(event)) {
          throw new Error(`unrecognized event handler [${event}]`);
        }
        
        const handlerID = this.#nextHandlerID++;
        let handlers = this.#handlerMap.get(event);
        if (!handlers) {
          handlers = [];
          this.#handlerMap.set(event, handlers)
        }
        
        handlers.push({ id: handlerID, fn, event });
        return handlerID;
      }
      
      removeHandler(args) {
        const { event, handlerID } = args;
        const registeredHandlers = this.#handlerMap.get(event);
        if (!registeredHandlers) { return; }
        const found = registeredHandlers.find(h => h.id === handlerID);
        if (!found) { return; }
        this.#handlerMap.set(event, this.#handlerMap.get(event).filter(h => h.id !== handlerID));
      }
      
      getBackpressureWaiters() { return this.#backpressureWaiters; }
      addBackpressureWaiter() { this.#backpressureWaiters++; }
      removeBackpressureWaiter() {
        this.#backpressureWaiters--;
        if (this.#backpressureWaiters < 0) {
          throw new Error("unexepctedly negative number of backpressure waiters");
        }
      }
      
      // The per-turn mutual-exclusion lock for guest execution in this
      // component instance. Guest turns (callback invocations and
      // sync-lifted bodies) must be atomic per component even across the
      // JSPI suspensions jco introduces for host imports: wit-bindgen's
      // executors publish per-task state in single linear-memory cells
      // (the wasip3-task pointer, context-local storage discipline) that
      // an interleaved turn of the same component corrupts
      //
      // The lock is *owned*: acquisition records the holder task and
      // release is a no-op for anyone else, so a task exiting can no
      // longer drop a hold it does not own (blind acquire/release-any
      // was the previous discipline). Contended acquisition queues
      // FIFO; release hands the lock to the next waiter directly.
      isExclusivelyLocked() { return this.#lockHolderTaskID !== null; }
      exclusivelyLockedBy(taskID) { return this.#lockHolderTaskID === taskID; }
      
      exclusiveLock(taskID) {
        _debugLog('[ComponentAsyncState#exclusiveLock()]', {
          holder: this.#lockHolderTaskID,
          requester: taskID,
          componentIdx: this.#componentIdx,
        });
        if (taskID === undefined || taskID === null) {
          throw new Error('exclusive lock requires the acquiring task id');
        }
        if (this.#lockHolderTaskID !== null) {
          throw new Error(`component [${this.#componentIdx}] exclusive lock held by task [${this.#lockHolderTaskID}], requested by [${taskID}]`);
        }
        this.#lockHolderTaskID = taskID;
      }
      
      // Awaitable acquisition: takes the lock immediately when free,
      // otherwise queues FIFO behind the current holder and earlier
      // waiters. The resolved promise implies ownership.
      acquireExclusiveLock(taskID) {
        if (taskID === undefined || taskID === null) {
          throw new Error('exclusive lock requires the acquiring task id');
        }
        if (this.#lockHolderTaskID === null) {
          this.#lockHolderTaskID = taskID;
          _debugLog('[ComponentAsyncState#acquireExclusiveLock()] acquired', {
            holder: taskID,
            componentIdx: this.#componentIdx,
          });
          return;
        }
        if (this.#lockHolderTaskID === taskID) {
          throw new Error(`task [${taskID}] already holds the lock for component [${this.#componentIdx}]`);
        }
        _debugLog('[ComponentAsyncState#acquireExclusiveLock()] waiting', {
          holder: this.#lockHolderTaskID,
          requester: taskID,
          componentIdx: this.#componentIdx,
          queued: this.#lockWaiters.length,
        });
        return new Promise((resolve) => {
          this.#lockWaiters.push({ taskID, resolve });
        });
      }
      
      // Canonical ABI `num_waiting_to_enter` (`Task.enter_implicit_thread`):
      // while any task waits to enter this instance, a new entry waits at
      // least once, then only for its own condition. A task that may enter
      // is never held behind one that may not.
      numWaitingToEnter() { return this.#numWaitingToEnter; }
      addWaitingToEnter() { this.#numWaitingToEnter++; }
      removeWaitingToEnter() {
        if (this.#numWaitingToEnter === 0) {
          throw new Error('unexpectedly negative number of tasks waiting to enter');
        }
        this.#numWaitingToEnter--;
      }
      
      // The Canonical ABI runs an entered task until it first returns or
      // blocks before anything else enters. A task entered through `enter()`
      // runs only once that resolves, so it holds this slot until its first
      // turn ends, and later entries observe that turn's effects (e.g.
      // backpressure it set).
      hasEnteringTask() { return this.#enteringTaskID !== null; }
      // Whether the slot keeps the given task from entering: another task
      // holds it, or other tasks wait for it ahead of this one.
      entrySlotBusy(taskID) {
        if (this.#enteringTaskID !== null) { return true; }
        if (this.#entrySlotOfferedTo !== null) { return this.#entrySlotOfferedTo !== taskID; }
        return this.#entrySlotWaiters.length > 0;
      }
      // In the Canonical ABI, a call whose entry finds the slot held would
      // run after that entry's initial invocation, before any other thread of the
      // instance. Tasks waiting only for the slot therefore get it in
      // arrival order as soon as it is free, without going through the
      // scheduler, which could resume other threads of the instance first.
      // The returned promise resolves once the slot is offered to the task, which
      // then enters (`beginEntry`) or passes the slot on (`passEntrySlot`).
      waitForEntrySlot(taskID) {
        return new Promise((resolve) => { this.#entrySlotWaiters.push({ taskID, resolve }); });
      }
      passEntrySlot(taskID) {
        if (this.#entrySlotOfferedTo !== taskID) { return false; }
        this.#entrySlotOfferedTo = null;
        this.#handOffEntrySlot();
        return true;
      }
      #handOffEntrySlot() {
        if (this.#enteringTaskID !== null || this.#entrySlotOfferedTo !== null) { return; }
        const next = this.#entrySlotWaiters.shift();
        if (!next) {
          // Tasks waiting to enter through the scheduler may enter now.
          if (this.#suspendedThreadsByRef.size > 0) { this.runTickLoop(); }
          return;
        }
        this.#entrySlotOfferedTo = next.taskID;
        next.resolve();
      }
      abandonEntrySlotWaiters() {
        this.#entrySlotOfferedTo = null;
        for (const waiter of this.#entrySlotWaiters.splice(0)) { waiter.resolve(); }
      }
      beginEntry(taskID) {
        if (this.#enteringTaskID !== null) {
          throw new Error(`task [${taskID}] cannot enter component [${this.#componentIdx}] while task [${this.#enteringTaskID}] is entering`);
        }
        if (this.#entrySlotOfferedTo === taskID) { this.#entrySlotOfferedTo = null; }
        this.#enteringTaskID = taskID;
      }
      endEntry(taskID) {
        if (this.#enteringTaskID !== taskID) { return false; }
        this.#enteringTaskID = null;
        this.#handOffEntrySlot();
        return true;
      }
      
      abandonLockWaiters() {
        const waiters = this.#lockWaiters.splice(0);
        for (const waiter of waiters) { waiter.resolve(); }
      }
      
      cancelExclusiveLockWaiter(taskID) {
        const idx = this.#lockWaiters.findIndex(waiter => waiter.taskID === taskID);
        if (idx === -1) { return false; }
        const [waiter] = this.#lockWaiters.splice(idx, 1);
        // Release the awaiting `enter()` continuation without granting
        // ownership. It observes the task's resolved cancellation state
        // before attempting to execute guest code.
        waiter.resolve();
        return true;
      }
      
      exclusiveRelease(taskID) {
        _debugLog('[ComponentAsyncState#exclusiveRelease()] args', {
          holder: this.#lockHolderTaskID,
          releaser: taskID,
          componentIdx: this.#componentIdx,
        });
        if (this.#lockHolderTaskID !== taskID) {
          // Ownerless releases were the historical behavior; a foreign
          // release now leaves the hold intact
          _debugLog('[ComponentAsyncState#exclusiveRelease()] ignoring foreign release', {
            holder: this.#lockHolderTaskID,
            releaser: taskID,
            componentIdx: this.#componentIdx,
          });
          return false;
        }
        
        // Make the release observable before handing the lock to the next
        // asynchronous guest turn.
        //
        // Release handlers may expose a lifted value whose consumer immediately
        // performs a synchronous call on the same component; that call must run
        // while the instance is genuinely unlocked, not via enterSync's
        // lock-free fallback code.
        this.#lockHolderTaskID = null;
        
        // Ordinary synchronous exits have no callbacks. When a handler releases the lock
        // reentrantly, both releases drain the same FIFO. Advance the shared cursor before
        // calling the handler so it runs once, even if it reenters or throws.
        const handlers = this.#onExclusiveReleaseHandlers;
        if (handlers?.callbacks.length) {
          while (handlers.next < handlers.callbacks.length) {
            const index = handlers.next++;
            const fn = handlers.callbacks[index];
            handlers.callbacks[index] = undefined;
            try {
              fn();
            } catch (err) {
              _debugLog("error while executing handler for next exclusive release", err);
              throw err;
            }
          }
          handlers.callbacks.length = 0;
          handlers.next = 0;
        }
        this.#scheduleLockHandoff();
        return true;
      }
      
      #scheduleLockHandoff() {
        if (this.#lockHandoffScheduled || this.#lockWaiters.length === 0) { return; }
        this.#lockHandoffScheduled = true;
        queueMicrotask(() => {
          this.#lockHandoffScheduled = false;
          // A synchronous call triggered by a release handler gets the
          // first opportunity to use the unlocked component. Its own
          // release schedules the next handoff; re-queueing one here
          // would spin the microtask queue for as long as the holder
          // stays blocked (e.g. in a synchronous wait), starving every
          // timer, the deadlock detector included.
          if (this.#lockHolderTaskID !== null) { return; }
          const next = this.#lockWaiters.shift();
          if (!next) { return; }
          this.#lockHolderTaskID = next.taskID;
          next.resolve();
        });
      }
      
      onNextExclusiveRelease(fn) {
        _debugLog('[ComponentAsyncState#()onNextExclusiveRelease] registering');
        const handlers = (this.#onExclusiveReleaseHandlers ??= { callbacks: [], next: 0 });
        handlers.callbacks.push(fn);
      }
      
      async waitForExclusiveRelease() {
        while (this.isExclusivelyLocked()) {
          await new Promise(resolve => this.onNextExclusiveRelease(resolve));
        }
      }
      
      // Callback drivers refer to the implicit thread by task ID.
      // Stackful built-ins pass their current thread directly.
      #getSuspendedTaskMeta(taskID) {
        const metas = [...this.#suspendedThreadsByRef.values()].filter(meta => meta.thread.taskID() === taskID);
        return metas.find(meta => meta.cancellable && this.suspendedThreadReady(meta.thread)) ?? metas[0];
      }
      
      suspendTask(args) {
        const { task, ...opts } = args;
        task.endInitialInvocationOnBlock();
        return this.suspendThread({ thread: task.defaultThread(), ...opts });
      }
      
      resumeTaskByID(taskID) {
        const meta = this.#getSuspendedTaskMeta(taskID);
        return meta ? this.resumeThread(meta.thread) : false;
      }
      
      suspendedTaskReady(taskID) {
        const meta = this.#getSuspendedTaskMeta(taskID);
        return meta ? this.suspendedThreadReady(meta.thread) : false;
      }
      
      suspendedTaskCancellable(taskID) {
        return !!this.#getSuspendedTaskMeta(taskID)?.cancellable;
      }
      
      isTaskSuspended(taskID) {
        return !!this.#getSuspendedTaskMeta(taskID);
      }
      
      *suspendedTaskMetas() {
        for (const meta of this.#suspendedThreadsByRef.values()) {
          yield { ...meta, task: meta.thread.task() };
        }
      }
      
      // Record a task whose last thread exited before it resolved. Nothing
      // can resolve it any more, so let the deadlock detector account for
      // whoever waits on it.
      noteUnresolvedExit(task) {
        this.#unresolvedExits.add(task);
        _checkForDeadlock();
      }
      
      // Tasks whose threads all exited unresolved while their root task is
      // still unresolved. Tasks under a resolved root are forgotten: no
      // caller can be blocked on them any more.
      *unresolvedExitedTasks() {
        for (const task of this.#unresolvedExits) {
          const root = task.getRootTask();
          if (root.isResolvedState() || root.isRejected()) {
            this.#unresolvedExits.delete(task);
          } else {
            yield task;
          }
        }
      }
      
      #removeSuspendedThreadMeta(thread) {
        const meta = this.#suspendedThreadsByRef.get(thread);
        this.#suspendedThreadsByRef.delete(thread);
        return meta;
      }
      
      suspendThread(args) {
        const { thread, readyFn, cancellable, onResume, suspended = false, switching = false } = args;
        _debugLog('[ComponentAsyncState#suspendThread()]', {
          threadID: thread.id(),
          taskID: thread.taskID(),
          componentIdx: this.#componentIdx,
        });
        
        if (thread.componentIdx() !== this.#componentIdx) {
          throw new Error('assert: thread component idx should match async state');
        }
        if (this.#suspendedThreadsByRef.has(thread)) {
          throw new Error(`thread [${thread.id()}] already suspended`);
        }
        
        let promise;
        let resume;
        if (onResume) {
          resume = () => onResume(!thread.isCancelled() && !thread.isRejected() && !this.isTrapped());
        } else {
          const resolvers = promiseWithResolvers();
          promise = resolvers.promise;
          resume = () => resolvers.resolve(!thread.isCancelled() && !thread.isRejected() && !this.isTrapped());
        }
        if (STORE_TRAP.stopped) {
          this.markTrapped(STORE_TRAP.error);
          resume();
          return promise;
        }
        this.#suspendedThreadsByRef.set(thread, { thread, cancellable, readyFn, resume, suspended });
        
        thread.notifyProgress();
        
        this.runTickLoop();
        _checkForDeadlock();
        // A thread blocking returns control to a sync call in progress,
        // which goes on only if it can (Canonical ABI `canon_lift`). A
        // thread switching straight to another one does not.
        if (!switching) { this.checkSyncCallBlocked(); }
        
        return promise;
      }
      
      resumeThread(thread) {
        const meta = this.#removeSuspendedThreadMeta(thread);
        if (!meta) { return false; }
        meta.resume();
        return true;
      }
      
      markThreadReady(thread) {
        const meta = this.#suspendedThreadsByRef.get(thread);
        if (!meta || !meta.suspended) { return false; }
        meta.suspended = false;
        meta.readyFn = () => true;
        this.runTickLoop();
        return true;
      }
      
      isThreadSuspended(thread) {
        return this.#suspendedThreadsByRef.get(thread)?.suspended ?? false;
      }
      
      // Readiness as `thread.{suspend,yield}-then-promote` sees it: the same
      // condition the scheduler uses, including the exclusive lock (Canonical
      // ABI `Thread.ready`, whose callback readiness waits for the lock).
      isThreadReady(thread) {
        const meta = this.#suspendedThreadsByRef.get(thread);
        return !!meta && !meta.suspended && this.suspendedThreadReady(thread);
      }
      
      suspendedThreadReady(thread) {
        const meta = this.#suspendedThreadsByRef.get(thread);
        if (!meta) { return false; }
        if (!meta.readyFn) {
          throw new Error(`suspended thread [${thread.id()}] is missing a readiness function`);
        }
        if (this.isTrapped() || meta.thread.isRejected()) { return true; }
        if (!meta.readyFn()) { return false; }
        // Only the implicit thread of a task that takes the exclusive lock
        // waits for it; threads made by `thread.new-indirect` never do.
        if (!meta.thread.isImplicit()) { return true; }
        const task = meta.thread.task();
        return !task.needsExclusiveLock()
        || !this.isExclusivelyLocked()
        || this.exclusivelyLockedBy(task.id());
      }
      
      addPendingTaskStart() { this.#pendingTaskStarts++; }
      removePendingTaskStart() { this.#pendingTaskStarts--; }
      
      hasPendingSchedulerWork() {
        if (this.#pendingTaskStarts > 0) { return true; }
        if (this.#lockHandoffScheduled) { return true; }
        if (this.#heldBySyncCall()) { return false; }
        for (const meta of this.#suspendedThreadsByRef.values()) {
          if (this.suspendedThreadReady(meta.thread)) { return true; }
        }
        return false;
      }
      
      // A thread of this instance that a sync call into it may resume: a
      // ready thread of an entered task (Canonical ABI `canon_lift` picks
      // among the ready threads of `inst.threads`, which a task joins as it
      // enters). The thread of a task still waiting to enter is no candidate.
      hasSyncCallCandidate() {
        for (const thread of this.#suspendedThreadsByRef.keys()) {
          if (!thread.hasIndex()) { continue; }
          if (this.suspendedThreadReady(thread)) { return true; }
        }
        return false;
      }
      
      // Whether a stack of this instance within the sync call has not
      // blocked: it runs, is about to resume, or is in a host call. Such a
      // stack is still running in the Canonical ABI, so the call has not yet
      // reached the point where it decides whether to trap.
      hasRunningStackWithin(call) {
        // A task start or lock handoff in flight runs guest code next.
        if (this.#pendingTaskStarts > 0 || this.#lockHandoffScheduled) { return true; }
        const data = this.threads.data();
        for (let i = 2; i < data.length; i += 2) {
          const thread = data[i];
          if (thread === null || typeof thread !== 'object') { continue; }
          if (this.#suspendedThreadsByRef.has(thread)) { continue; }
          if (!ComponentAsyncState.#isWithinSyncCall(thread.task(), call)) { continue; }
          const callee = thread.awaitedCallee();
          if (callee !== null && !this.#calleeLetsCallerRun(callee)) { continue; }
          return true;
        }
        return false;
      }
      
      // Whether a thread that waits on a callee through a synchronous
      // lowering is about to resume or runs the callee's code. Once the
      // callee has entered, its own threads tell whether it still runs. A
      // callee that waits to enter through the scheduler is blocked.
      #calleeLetsCallerRun(callee) {
        if (callee.isResolvedState() || callee.isRejected()) { return true; }
        if (callee.hasEntered()) { return false; }
        const state = ASYNC_STATE.get(callee.componentIdx());
        return state === undefined || !state.isTaskSuspended(callee.id());
      }
      
      checkSyncCallBlocked() {
        return _checkSyncCallBlocked();
      }
      
      // Calls of non-async-typed functions (Canonical ABI `canon_lift` with
      // `not ft.async_`) are tracked store-wide, innermost last. Until such a
      // call's task resolves, the spec resumes only ready threads of the
      // callee's instance, and traps if there are none; nothing else in the
      // store runs.
      beginSyncCall(task) {
        STORE_ASYNC_STATE.syncCalls.push({ componentIdx: this.#componentIdx, task });
      }
      
      endSyncCall(task) {
        const syncCalls = STORE_ASYNC_STATE.syncCalls;
        const idx = syncCalls.findIndex((call) => call.task === task);
        if (idx === -1) { return; }
        syncCalls.splice(idx, 1);
        // Stacks held back by the call resume in the order their promises
        // settled, unless another sync call still holds them back.
        const top = syncCalls.at(-1);
        const held = STORE_ASYNC_STATE.heldResumptions;
        for (let i = 0; i < held.length; ) {
          const { task: heldTask, resume } = held[i];
          if (top !== undefined && !ComponentAsyncState.#isWithinSyncCall(heldTask, top)) {
            i++;
            continue;
          }
          held.splice(i, 1);
          resume();
        }
        // Instances held back by the call may run again.
        for (const state of ASYNC_STATE.values()) {
          if (state.hasPendingSchedulerWork()) { state.runTickLoop(); }
        }
      }
      
      // Whether a task runs on behalf of a sync call: it belongs to the call's
      // instance, or the call waits on it through synchronous lowerings (its
      // stack is part of the call's stack).
      static #isWithinSyncCall(task, call) {
        let current = task;
        for (;;) {
          if (current === call.task || current.componentIdx() === call.componentIdx) { return true; }
          const subtask = current.getParentSubtask();
          if (!subtask || subtask.isAsync) { return false; }
          current = subtask.getParentTask();
        }
      }
      
      // Resume a stack of this instance that waited on a promise of the
      // host. While a sync call into another instance is in progress, only
      // that instance runs (Canonical ABI `canon_lift`, `not ft.async_`):
      // the stack resumes once the call has returned.
      resumeWhenNotHeld(task, resume) {
        const call = STORE_ASYNC_STATE.syncCalls.at(-1);
        if (call === undefined || task === null || task === undefined
        || ComponentAsyncState.#isWithinSyncCall(task, call)) {
          resume();
          return;
        }
        STORE_ASYNC_STATE.heldResumptions.push({ task, resume });
      }
      
      // Whether a call of a non-async-typed function into another instance
      // is in progress, so that this instance's threads may not be resumed.
      #heldBySyncCall() {
        const top = STORE_ASYNC_STATE.syncCalls.at(-1);
        return top !== undefined && top.componentIdx !== this.#componentIdx;
      }
      
      stop() {
        this.#tickLoop?.();
        this.#tickLoop = null;
        this.abandonLockWaiters();
        this.abandonEntrySlotWaiters();
        // Stacks held back by a sync call resume too, to observe the stop.
        const held = STORE_ASYNC_STATE.heldResumptions;
        for (let i = 0; i < held.length; ) {
          if (held[i].task.componentIdx() !== this.#componentIdx) {
            i++;
            continue;
          }
          const [{ resume }] = held.splice(i, 1);
          resume();
        }
        for (const thread of [...this.#suspendedThreadsByRef.keys()]) {
          this.resumeThread(thread);
        }
      }
      
      runTickLoop() {
        if (STORE_TRAP.stopped || this.#tickLoop !== null) { return; }
        const run = () => {
          if (STORE_TRAP.stopped) { this.#tickLoop = null; return; }
          const result = this.tick();
          if (STORE_TRAP.stopped || result === ComponentAsyncState.TickResult.DONE) {
            this.#tickLoop = null;
            return;
          }
          if (result === ComponentAsyncState.TickResult.IDLE) {
            // This also runs while a synchronous call into another
            // instance holds this one back: the loop keeps polling, so
            // that it notices readiness and takes part in the store-wide
            // idle check both during the call and after it ends.
            _checkForDeadlock();
          }
          // Let resumed microtasks drain before the next turn;
          // otherwise poll at the idle cadence.
          this.#tickLoop = result === ComponentAsyncState.TickResult.RESUMED
          ? ComponentAsyncState.#onNextMacrotask(run)
          : ComponentAsyncState.#afterDelay(run, 10);
        };
        this.#tickLoop = ComponentAsyncState.#onNextMacrotask(run);
      }
      
      tick() {
        // (resuming returns immediately below, so the map is never
        // mutated while this loop is still iterating it)
        const held = this.#heldBySyncCall();
        for (const [thread, meta] of this.#suspendedThreadsByRef) {
          if (!meta || !meta.readyFn) {
            throw new Error(`missing/invalid thread meta despite thread [${thread.id()}] being present`);
          }
          
          if (this.isTrapped() || meta.thread.isRejected()) {
            _debugLog('[ComponentAsyncState#tick()] detected thread rejection, leaving early', { meta });
            this.resumeThread(thread);
            return ComponentAsyncState.TickResult.RESUMED;
          }
          
          if (held || !this.suspendedThreadReady(thread)) { continue; }
          
          _debugLog('[ComponentAsyncState#tick()] resuming thread via tick', {
            threadID: thread.id(),
            componentIdx: this.#componentIdx,
          });
          this.resumeThread(thread);
          
          // Resume only one thread per tick so its current-thread
          // register window closes before another continuation runs.
          return ComponentAsyncState.TickResult.RESUMED;
        }
        
        const idle = this.#suspendedThreadsByRef.size > 0;
        return idle
        ? ComponentAsyncState.TickResult.IDLE
        : ComponentAsyncState.TickResult.DONE;
      }
      
      createWaitable(args) {
        return new Waitable({ target: args?.target, });
      }
    }
    
    function getOrCreateAsyncState(componentIdx, init) {
      if (!ASYNC_STATE.has(componentIdx)) {
        const newState = new ComponentAsyncState({ componentIdx });
        ASYNC_STATE.set(componentIdx, newState);
      }
      return ASYNC_STATE.get(componentIdx);
    }
    const CURRENT_TASK_META = {};
    
    function guardCannotLeave(componentIdx, fn, freshContextSlots = false) {
      return (...args) => {
        const state = getOrCreateAsyncState(componentIdx);
        const previousMayLeave = state.mayLeave;
        
        // A function which may not leave its component instance cannot
        // suspend, so it has finished by the time the call returns, even
        // where the call yields a promise.
        state.mayLeave = false;
        if (freshContextSlots) { CURRENT_TASK_META.freshContextSlots = [0, 0]; }
        try {
          return fn(...args);
        } finally {
          if (freshContextSlots) { CURRENT_TASK_META.freshContextSlots = undefined; }
          state.mayLeave = previousMayLeave;
        }
      };
    }
    
    const ASYNC_CURRENT_COMPONENT_IDXS = [];
    
    function getCurrentTask(componentIdx, taskID) {
      let usedGlobal = false;
      if (componentIdx === undefined || componentIdx === null) {
        throw new Error('missing component idx'); // TODO(fix)
        // componentIdx = ASYNC_CURRENT_COMPONENT_IDXS.at(-1);
        // usedGlobal = true;
      }
      
      const taskMetas = ASYNC_TASKS_BY_COMPONENT_IDX.get(componentIdx);
      if (taskMetas === undefined || taskMetas.length === 0) { return undefined; }
      
      if (taskID) {
        return taskMetas.find(meta => meta.task.id() === taskID);
      }
      
      // The task whose guest code is running is the one the metadata
      // wrappers record for the component (and restore when a suspended
      // stack resumes). The component's most recently created task may
      // be another one, e.g. a prepared callee that has not entered yet
      // while an earlier task of the component is suspended.
      const current = CURRENT_TASK_META[componentIdx];
      if (current && current.taskID !== undefined) {
        const currentMeta = taskMetas.find(meta => meta.task.id() === current.taskID);
        if (currentMeta) { return currentMeta; }
      }
      
      const taskMeta = taskMetas[taskMetas.length - 1];
      if (!taskMeta || !taskMeta.task) { return undefined; }
      
      return taskMeta;
    }
    
    function getCurrentThread(componentIdx, threadID, taskID) {
      // Host (-1) tasks have no component instance, and so no thread table.
      if (componentIdx === -1) { return undefined; }
      if (threadID === undefined || threadID === null || threadID === 0) { return undefined; }
      
      const cstate = getOrCreateAsyncState(componentIdx);
      const thread = cstate.threads.get(threadID);
      if (!thread) { return undefined; }
      
      // Thread indices are recycled once a thread exits (the thread table
      // reuses freed slots) but task ids never are. A register that still
      // names an exited thread, e.g. during a post-return that runs after
      // its task exited, must not resolve to whichever newer thread took
      // the slot; callers then fall back as for a missing thread.
      if (taskID !== undefined && thread.taskID() !== taskID) { return undefined; }
      
      return { id: threadID, componentIdx, taskID: thread.taskID(), task: thread.task(), thread };
    }
    const ASYNC_CURRENT_TASK_IDS = [];
    
    function clearCurrentThread(componentIdx, taskID, opts = {}) {
      _debugLog('[clearCurrentThread()] args', { componentIdx, taskID });
      
      if (componentIdx === undefined || componentIdx === null) {
        throw new Error('missing/invalid component instance index while ending current task');
      }
      
      const tasks = ASYNC_TASKS_BY_COMPONENT_IDX.get(componentIdx);
      if (!tasks || !Array.isArray(tasks)) {
        throw new Error('missing/invalid tasks for component instance while ending task');
      }
      if (tasks.length == 0) {
        throw new Error(`no current tasks for component instance [${componentIdx}] while ending task`);
      }
      
      const taskIdx = taskID === undefined
      ? tasks.length - 1
      : tasks.findIndex(meta => meta.id === taskID);
      if (taskIdx === -1) { return; }
      
      const taskMeta = tasks[taskIdx];
      if (!opts.preserveTask) {
        tasks.splice(taskIdx, 1);
        _checkIdle();
      }
      const globalTaskIdx = ASYNC_CURRENT_TASK_IDS.lastIndexOf(taskMeta.id);
      if (globalTaskIdx !== -1) {
        ASYNC_CURRENT_TASK_IDS.splice(globalTaskIdx, 1);
        ASYNC_CURRENT_COMPONENT_IDXS.splice(globalTaskIdx, 1);
      }
      return taskMeta.task;
    }
    const symbolDispose = Symbol.dispose || Symbol.for('dispose');
    
    // Dispose of a host-provided value that a guest discarded, using `disposeFn`
    // if provided, otherwise the value's `Symbol.asyncDispose` or `Symbol.dispose`.
    //
    // Disposal runs in a microtask, so host code never runs inside a canonical
    // built-in (where it could re-enter the component), and errors are reported
    // rather than surfaced to the guest.
    function _disposeHostValue(value, disposeFn) {
      if (!disposeFn) {
        if (value === null || (typeof value !== 'object' && typeof value !== 'function')) { return; }
        if (typeof Symbol.asyncDispose === 'symbol' && typeof value[Symbol.asyncDispose] === 'function') {
          disposeFn = value[Symbol.asyncDispose];
        } else if (typeof value[symbolDispose] === 'function') {
          disposeFn = value[symbolDispose];
        } else {
          return;
        }
      }
      const reportErr = (err) => console.error('[jco] error while disposing discarded host value', err);
      queueMicrotask(() => {
        try {
          const res = disposeFn.call(value);
          if (res && typeof res.then === 'function') { res.then(undefined, reportErr); }
        } catch (err) {
          reportErr(err);
        }
      });
    }
    
    const GLOBAL_COMPONENT_MEMORY_MAP = new Map();
    
    function lookupMemoriesForComponent(args) {
      const { componentIdx } = args ?? {};
      if (args.componentIdx === undefined) { throw new TypeError("missing component idx"); }
      
      const metas = GLOBAL_COMPONENT_MEMORY_MAP.get(componentIdx);
      if (!metas) { return []; }
      
      if (args.memoryIdx === undefined) {
        return Object.values(metas);
      }
      
      const meta = metas[args.memoryIdx];
      return meta?.memory;
    }
    
    class AsyncSubtask {
      static _ID = 0n;
      
      static State = {
        STARTING: 0,
        STARTED: 1,
        RETURNED: 2,
        CANCELLED_BEFORE_STARTED: 3,
        CANCELLED_BEFORE_RETURNED: 4,
      };
      
      #id;
      #state = AsyncSubtask.State.STARTING;
      #componentIdx;
      
      #parentTask;
      #childTask = null;
      
      #dropped = false;
      #cancelRequested = false;
      
      #memoryIdx = null;
      #lenders = null;
      
      #waitable = null;
      
      #callbackFn = null;
      #callbackFnName = null;
      
      #postReturnFn = null;
      #onProgressFn = null;
      #pendingEventFn = null;
      
      #callMetadata = {};
      
      #resolved = false;
      
      #onResolveHandlers = [];
      #onStartHandlers = [];
      
      #result = null;
      #resultSet = false;
      
      // Pending value returned by a host implementation of this (async import)
      // subtask, held so it can be disposed if the guest discards the call
      #hostPendingResult = null;
      
      fnName;
      target;
      isAsync;
      isManualAsync;
      // One execution turn awaited by the conditional cancel trampoline.
      cancelProgress = null;
      
      constructor(args) {
        if (typeof args.componentIdx !== 'number') {
          throw new Error('invalid componentIdx for subtask creation');
        }
        this.#componentIdx = args.componentIdx;
        
        this.#id = ++AsyncSubtask._ID;
        this.fnName = args.fnName;
        
        if (!args.parentTask) { throw new Error('missing parent task during subtask creation'); }
        this.#parentTask = args.parentTask;
        
        if (args.childTask) { this.#childTask = args.childTask; }
        
        if (args.memoryIdx) { this.#memoryIdx = args.memoryIdx; }
        
        if (!args.waitable) { throw new Error("missing/invalid waitable"); }
        this.#waitable = args.waitable;
        
        if (args.callMetadata) { this.#callMetadata = args.callMetadata; }
        
        this.#lenders = [];
        this.target = args.target;
        this.isAsync = args.isAsync;
        this.isManualAsync = args.isManualAsync;
      }
      
      id() { return this.#id; }
      parentTaskID() { return this.#parentTask?.id(); }
      childTaskID() { return this.#childTask?.id(); }
      state() { return this.#state; }
      
      getWaitable() { return this.#waitable; }
      waitableRep() { return this.#waitable.idx(); }
      // The handle index is allocated only when the guest gets to see the
      // subtask (an async lower that did not complete at once), and after the
      // lifted arguments have freed theirs (Canonical ABI `canon_lower`).
      ensureHandle() {
        const existing = this.#waitable.idx();
        if (existing !== null && existing !== undefined) { return existing; }
        const idx = this.#getComponentState().handles.insert(this);
        this.#waitable.setIdx(idx);
        this.#waitable.setTarget(`waitable for subtask (waitable id [${idx}], subtask internal ID [${this.id()}])`);
        return idx;
      }
      
      join() { return this.#waitable.join(...arguments); }
      getPendingEvent() { return this.#waitable.getPendingEvent(...arguments); }
      hasPendingEvent() { return this.#waitable.hasPendingEvent(...arguments); }
      setPendingEvent() { return this.#waitable.setPendingEvent(...arguments); }
      
      setTarget(tgt) { this.target = tgt; }
      
      getResult() {
        if (!this.#resultSet) { throw new Error("subtask result has not been set") }
        return this.#result;
      }
      setResult(v) {
        if (this.#resultSet) { throw new Error("subtask result has already been set"); }
        this.#result = v;
        this.#resultSet = true;
      }
      
      componentIdx() { return this.#componentIdx; }
      
      setChildTask(t) {
        if (!t) { throw new Error('cannot set missing/invalid child task on subtask'); }
        if (this.#childTask) { throw new Error('child task is already set on subtask'); }
        if (this.#parentTask === t) { throw new Error("parent cannot be child"); }
        this.#childTask = t;
      }
      getChildTask(t) { return this.#childTask; }
      
      getParentTask() { return this.#parentTask; }
      
      setCallbackFn(f, name) {
        if (!f) { return; }
        if (this.#callbackFn) { throw new Error('callback fn can only be set once'); }
        this.#callbackFn = f;
        this.#callbackFnName = name;
      }
      
      getCallbackFnName() {
        if (!this.#callbackFn) { return undefined; }
        return this.#callbackFn.name;
      }
      
      setPostReturnFn(f) {
        if (!f) { return; }
        if (this.#postReturnFn) { throw new Error('postReturn fn can only be set once'); }
        this.#postReturnFn = f;
      }
      
      setOnProgressFn(f) {
        if (this.#onProgressFn) { throw new Error('on progress fn can only be set once'); }
        this.#onProgressFn = f;
      }
      
      isNotStarted() {
        return this.#state == AsyncSubtask.State.STARTING;
      }
      
      cancellationRequested() { return this.#cancelRequested; }
      
      // Request cooperative cancellation of this subtask, on behalf of the
      // supertask (i.e. `canon subtask.cancel`).
      //
      // If the callee is another guest task, the request is delivered to it and
      // the callee confirms via `task.cancel` (or still resolves via `task.return`).
      //
      // If the callee is a host function, the pending call is treated as
      // immediately cancelled -- consistent with hosts being expected to resolve
      // cancellation promptly -- and any later host resolution is discarded
      // (see `AsyncTask#onResolve`). The host is notified of the discard by
      // disposing the pending value it returned (see `setHostPendingResult`).
      requestCancellation() {
        _debugLog('[AsyncSubtask#requestCancellation()] args', {
          componentIdx: this.#componentIdx,
          subtaskID: this.#id,
          state: this.#state,
          childTaskID: this.childTaskID(),
          fnName: this.fnName,
        });
        if (this.#cancelRequested) {
          throw new Error('cancellation has already been requested for this subtask');
        }
        this.#cancelRequested = true;
        
        if (this.#resolved) { return; }
        
        if (this.#childTask) {
          this.#childTask.requestCancellation();
          return;
        }
        
        this.onResolve(null);
        this.#disposeHostPendingResult();
      }
      
      // Record the value returned by the host implementation of this subtask.
      //
      // Host imports may return a thenable that implements `Symbol.asyncDispose`
      // or `Symbol.dispose`. If the guest cancels the call before its result is
      // delivered, the result is discarded and the thenable is disposed so the
      // host can stop pending work and release anything it produced.
      setHostPendingResult(v) {
        if (v === null || (typeof v !== 'object' && typeof v !== 'function') || typeof v.then !== 'function') {
          return;
        }
        this.#hostPendingResult = v;
        if (this.#resolved && this.#state !== AsyncSubtask.State.RETURNED) {
          this.#disposeHostPendingResult();
        }
      }
      
      #disposeHostPendingResult() {
        const pending = this.#hostPendingResult;
        if (!pending) { return; }
        this.#hostPendingResult = null;
        _disposeHostValue(pending);
      }
      
      registerOnStartHandler(f) {
        this.#onStartHandlers.push(f);
      }
      
      onStart(args) {
        _debugLog('[AsyncSubtask#onStart()] args', {
          componentIdx: this.#componentIdx,
          subtaskID: this.#id,
          parentTaskID: this.parentTaskID(),
          fnName: this.fnName,
          args,
        });
        
        if (this.#onProgressFn) { this.#onProgressFn(); }
        
        // Starting a nested operation is a task execution boundary.
        // In particular, a cancellation handler may synchronously
        // enter an import which then suspends in the host.  Wake a
        // supertask that is driving one cancellation turn so an
        // async `subtask.cancel` can report BLOCKED without waiting
        // for that nested operation to finish.
        this.#parentTask.notifyProgress();
        
        this.#state = AsyncSubtask.State.STARTED;
        
        let result;
        
        // If we have been provided a helper start function as a result of
        // component fusion performed by wasmtime tooling, then we can call that helper and lifts/lowers will
        // be performed for us.
        //
        // See also documentation on `HostIntrinsic::PrepareCall`
        //
        if (this.#callMetadata.startFn) {
          result = this.#callMetadata.startFn.apply(null, args?.startFnParams ?? []);
        }
        
        return result;
      }
      
      
      registerOnResolveHandler(f) {
        this.#onResolveHandlers.push(f);
      }
      
      reject(subtaskErr) {
        if (this.#resolved) { return; }
        
        if (this.#onProgressFn) { this.#onProgressFn(); }
        
        if (this.#state === AsyncSubtask.State.STARTING) {
          this.#state = AsyncSubtask.State.CANCELLED_BEFORE_STARTED;
        } else if (this.#state === AsyncSubtask.State.STARTED) {
          this.#state = AsyncSubtask.State.CANCELLED_BEFORE_RETURNED;
        } else {
          throw new Error('cannot reject a completed subtask');
        }
        
        this.#resolved = true;
        this.#hostPendingResult = null;
        this.#parentTask.removeSubtask(this);
        this.#parentTask.reject(subtaskErr);
      }
      
      onResolve(subtaskValue) {
        _debugLog('[AsyncSubtask#onResolve()] args', {
          componentIdx: this.#componentIdx,
          subtaskID: this.#id,
          isAsync: this.isAsync,
          childTaskID: this.childTaskID(),
          parentTaskID: this.parentTaskID(),
          parentTaskFnName: this.#parentTask?.entryFnName(),
          fnName: this.fnName,
        });
        
        if (this.#resolved) {
          throw new Error('subtask has already been resolved');
        }
        
        if (this.#onProgressFn) { this.#onProgressFn(); }
        
        if (subtaskValue === null && this.#cancelRequested) {
          if (this.#state === AsyncSubtask.State.STARTING) {
            this.#state = AsyncSubtask.State.CANCELLED_BEFORE_STARTED;
          } else {
            if (this.#state !== AsyncSubtask.State.STARTED) {
              throw new Error('resolved subtask must have been started before cancellation');
            }
            this.#state = AsyncSubtask.State.CANCELLED_BEFORE_RETURNED;
          }
        } else {
          if (this.#state !== AsyncSubtask.State.STARTED) {
            throw new Error('resolved subtask must have been started before completion');
          }
          this.#state = AsyncSubtask.State.RETURNED;
          // The host result is delivered to the guest, so it is no longer ours to dispose
          this.#hostPendingResult = null;
        }
        
        this.setResult(subtaskValue);
        
        for (const f of this.#onResolveHandlers) {
          try {
            f(subtaskValue);
          } catch (err) {
            console.error("error during subtask resolve handler", err);
            throw err;
          }
        }
        
        const callMetadata = this.getCallMetadata();
        
        // TODO(fix): we should be able to easily have the caller's meomry
        // to lower into here, but it's not present in PrepareCall
        const memory = callMetadata.memory ?? this.#parentTask?.getReturnMemory() ?? lookupMemoriesForComponent({ componentIdx: this.#parentTask?.componentIdx() })[0]?.memory;
        // NOTE: cancelled resolutions carry no value, so nothing is lowered
        const returned = this.#state === AsyncSubtask.State.RETURNED;
        if (returned && callMetadata && !callMetadata.returnFn && (this.isAsync || callMetadata.funcTypeIsAsync) && callMetadata.resultPtr && memory) {
          const { resultPtr, realloc } = callMetadata;
          const lowers = callMetadata.lowers; // may have been updated in task.return of the child
          if (lowers && lowers.length > 0) {
            lowers[0]({
              componentIdx: this.#componentIdx,
              memory,
              realloc,
              vals: [subtaskValue],
              storagePtr: resultPtr,
              stringEncoding: callMetadata.stringEncoding,
            });
          }
        }
        
        this.#resolved = true;
        this.#parentTask.removeSubtask(this);
        
        if (!this.isAsync) {
          this.deliverResolve();
          const rep = this.waitableRep();
          if (rep) {
            try {
              const removed = this.#getComponentState().handles.remove(rep);
              if (removed !== this) {
                throw new Error("unexpectedly received non-self Subtask from handle removal");
              }
              this.drop();
            } catch (err) {
              _debugLog('[AsyncSubtask#onResolve()] failed to remove subtask after sync subtask completion', err);
            }
          }
        }
      }
      
      getStateNumber() { return this.#state; }
      isReturned() { return this.#state === AsyncSubtask.State.RETURNED; }
      
      getCallMetadata() { return this.#callMetadata; }
      
      isResolved() {
        if (this.#state === AsyncSubtask.State.STARTING
        || this.#state === AsyncSubtask.State.STARTED) {
          return false;
        }
        if (this.#state === AsyncSubtask.State.RETURNED
        || this.#state === AsyncSubtask.State.CANCELLED_BEFORE_STARTED
        || this.#state === AsyncSubtask.State.CANCELLED_BEFORE_RETURNED) {
          return true;
        }
        throw new Error('unrecognized internal Subtask state [' + this.#state + ']');
      }
      
      addLender(handle) {
        _debugLog('[AsyncSubtask#addLender()] args', { handle });
        if (!handle || typeof handle.lends !== 'number') { throw new Error('missing/invalid lender handle [' + handle + ']'); }
        
        if (this.#lenders === null || this.isResolved()) {
          throw new Error('subtask has no lendors or has already been resolved');
        }
        
        handle.lends++;
        this.#lenders.push(handle);
      }
      
      deliverResolve() {
        _debugLog('[AsyncSubtask#deliverResolve()] args', {
          lenders: this.#lenders,
          parentTaskID: this.parentTaskID(),
          subtaskID: this.#id,
          childTaskID: this.childTaskID(),
          resolved: this.isResolved(),
          resolveDelivered: this.resolveDelivered(),
        });
        
        const cannotDeliverResolve = this.resolveDelivered() || !this.isResolved();
        if (cannotDeliverResolve) {
          throw new Error('subtask cannot deliver resolution twice, and the subtask must be resolved');
        }
        
        for (const lender of this.#lenders) {
          lender.lends--;
        }
        
        this.#lenders = null;
      }
      
      resolveDelivered() {
        _debugLog('[AsyncSubtask#resolveDelivered()] args', { });
        if (this.#lenders === null && !this.isResolved()) {
          throw new Error('invalid subtask state, lenders missing and subtask has not been resolved');
        }
        return this.#lenders === null;
      }
      
      drop() {
        _debugLog('[AsyncSubtask#drop()] args', {
          componentIdx: this.#componentIdx,
          parentTaskID: this.#parentTask?.id(),
          parentTaskFnName: this.#parentTask?.entryFnName(),
          childTaskID: this.#childTask?.id(),
          childTaskFnName: this.#childTask?.entryFnName(),
          subtaskFnName: this.fnName,
        });
        if (!this.#waitable) { throw new Error('missing/invalid inner waitable'); }
        if (!this.resolveDelivered()) {
          throw new WebAssemblyRuntimeError('cannot drop a subtask which has not yet resolved');
        }
        if (this.#waitable) { this.#waitable.drop() }
        this.#dropped = true;
      }
      
      #getComponentState() {
        const state = getOrCreateAsyncState(this.#componentIdx);
        if (!state) {
          throw new Error('invalid/missing async state for component [' + this.#componentIdx + ']');
        }
        return state;
      }
      
      getWaitableHandleIdx() {
        _debugLog('[AsyncSubtask#getWaitableHandleIdx()] args', { });
        if (!this.#waitable) { throw new Error('missing/invalid waitable'); }
        return this.waitableRep();
      }
    }
    
    class FutureValue {
      #start;
      #dropFn;
      #dropped = false;
      #delivered = false;
      #settled;
      #hideThen = 0;
      #thenFn;
      
      constructor(start, dropFn) {
        if (typeof start !== 'function') {
          throw new TypeError('future start operation must be a function');
        }
        this.#start = start;
        this.#dropFn = dropFn;
        this.#thenFn = this.#then.bind(this);
      }
      
      get then() {
        return this.#hideThen === 0 ? this.#thenFn : undefined;
      }
      
      #read() {
        if (!this.#settled) {
          // The start operation resolves to a non-thenable box so a
          // future-valued payload cannot be assimilated by this Promise.
          this.#settled = Promise.resolve().then(this.#start);
        }
        return this.#settled;
      }
      
      resolveAsValue(resolve) {
        this.#hideThen++;
        try {
          resolve(this);
        } finally {
          this.#hideThen--;
        }
      }
      
      #deliver(resolve, value) {
        if (value instanceof FutureValue) {
          // Promise resolution reads `then` synchronously. Hide it only
          // for that lookup so resolving this layer yields the inner
          // FutureValue instead of recursively awaiting it.
          value.resolveAsValue(resolve);
          return;
        }
        resolve(value);
      }
      
      #then(resolve, reject) {
        const droppedErr = () => new Error('future was dropped');
        const read = this.#dropped
        ? Promise.reject(droppedErr())
        : this.#read();
        return read.then(
        box => {
          // Check at delivery, so a drop after the copy but before
          // this callback rejects the read and discards its value.
          if (this.#dropped) {
            if (typeof reject === 'function') { return reject(droppedErr()); }
            throw droppedErr();
          }
          // The recipient owns the value even if its callback drops
          // this future reentrantly or throws after receiving it.
          this.#delivered = true;
          return this.#deliver(resolve, box.value);
        },
        reject,
        );
      }
      
      // Drops the readable end. Only a copied value that has not reached
      // a recipient is discarded; delivered values belong to the host.
      [symbolDispose]() {
        if (this.#dropped) { return; }
        this.#dropped = true;
        this.#dropFn?.();
        this.#settled?.then(box => {
          if (!this.#delivered) { _disposeHostValue(box.value); }
        }, () => {});
      }
    }
    
    function _postReturnTrap(componentIdx, err) {
      // Core exceptions and stack exhaustion are fatal during cleanup.
      if (!(err instanceof WebAssemblyRuntimeError)) {
        const message = /call stack|stack overflow|too much recursion/i.test(err?.message ?? '')
        ? "wasm trap: call stack exhausted" : "wasm trap: uncaught exception propagated out of component";
        err = new WebAssemblyRuntimeError(message, { cause: err });
      }
      getOrCreateAsyncState(componentIdx).markTrapped(err);
      return err;
    }
    const ASYNC_DETERMINISM = 'random';
    const _coinFlip = () => { return Math.random() > 0.5; };
    
    const ASYNC_EVENT_CODE = {
      NONE: 0,
      SUBTASK: 1,
      STREAM_READ: 2,
      STREAM_WRITE: 3,
      FUTURE_READ: 4,
      FUTURE_WRITE: 5,
      TASK_CANCELLED: 6,
    };
    
    function _getGlobalCurrentThreadMeta(componentIdx) {
      const v = componentIdx === undefined || componentIdx === null
      ? CURRENT_TASK_META.current
      : CURRENT_TASK_META[componentIdx];
      if (v === undefined || v === null) {
        return undefined;
      }
      return { ...v };
    }
    
    
    function _withGlobalCurrentThreadMeta(args) {
      _debugLog('[_withGlobalCurrentThreadMeta()] args', args);
      if (!args) { throw new TypeError('args missing'); }
      if (args.taskID === undefined) { throw new TypeError('missing task ID'); }
      if (args.threadID === undefined) { throw new TypeError('missing thread ID'); }
      if (args.componentIdx === undefined) { throw new TypeError('missing component idx'); }
      if (!args.fn) { throw new TypeError('missing fn'); }
      const { taskID, threadID, componentIdx, fn } = args;
      const previous = CURRENT_TASK_META[componentIdx] ?? null;
      const previousCurrent = CURRENT_TASK_META.current ?? null;
      
      try {
        CURRENT_TASK_META.current =
        CURRENT_TASK_META[componentIdx] = { threadID, taskID, componentIdx };
        return fn();
      } catch (err) {
        _debugLog("error while executing sync callee/callback", {
          ...args,
          err,
        });
        throw err;
      } finally {
        // Synchronous wrappers can nest without any intervening JS
        // scheduling. Restore the caller rather than clearing it so
        // helper core exports (for example fused return adapters) can
        // temporarily run under a different thread of the same component.
        CURRENT_TASK_META[componentIdx] = previous;
        CURRENT_TASK_META.current = previousCurrent;
      }
    }
    
    function _withGlobalCurrentThreadMetaAsync(args) {
      _debugLog('[_withGlobalCurrentThreadMetaAsync()] args', args);
      if (!args) { throw new TypeError('args missing'); }
      if (args.taskID === undefined) { throw new TypeError('missing task ID'); }
      if (args.threadID === undefined) { throw new TypeError('missing thread ID'); }
      if (args.componentIdx === undefined) { throw new TypeError('missing component idx'); }
      if (!args.fn) { throw new TypeError('missing fn'); }
      
      const { taskID, threadID, componentIdx, fn } = args;
      const previous = CURRENT_TASK_META[componentIdx] ?? null;
      const previousCurrent = CURRENT_TASK_META.current ?? null;
      
      let result;
      try {
        CURRENT_TASK_META.current =
        CURRENT_TASK_META[componentIdx] = { taskID, threadID, componentIdx };
        result = fn();
      } catch (err) {
        _debugLog("error while executing sync callee/callback", {
          ...args,
          err,
        });
        CURRENT_TASK_META[componentIdx] = previous;
        CURRENT_TASK_META.current = previousCurrent;
        throw err;
      }
      
      if (result === null ||
      (typeof result !== 'object' && typeof result !== 'function') ||
      typeof result.then !== 'function') {
        CURRENT_TASK_META[componentIdx] = previous;
        CURRENT_TASK_META.current = previousCurrent;
        return result;
      }
      
      return (async () => {
        try {
          return await result;
        } catch (err) {
          _debugLog("error while executing async callee/callback", {
            ...args,
            err,
          });
          throw err;
        } finally {
          if (CURRENT_TASK_META[componentIdx]?.threadID === threadID &&
          CURRENT_TASK_META[componentIdx]?.taskID === taskID) {
            CURRENT_TASK_META[componentIdx] = null;
          }
          if (CURRENT_TASK_META.current?.threadID === threadID &&
          CURRENT_TASK_META.current?.taskID === taskID) {
            CURRENT_TASK_META.current = null;
          }
        }
      })();
    }
    
    class AsyncTask {
      static _ID = 0n;
      // Ids for the implicit threads of host (-1) tasks, which have no
      // component instance thread table (see `addThread`).
      static _HOST_THREAD_ID = 0;
      
      static State = {
        INITIAL: 'initial',
        CANCELLED: 'cancelled',
        CANCEL_PENDING: 'cancel-pending',
        CANCEL_DELIVERED: 'cancel-delivered',
        RESOLVED: 'resolved',
      }
      
      static BlockResult = {
        CANCELLED: 'block.cancelled',
        NOT_CANCELLED: 'block.not-cancelled',
      }
      
      #id;
      #componentIdx;
      #state;
      #isAsync;
      #isManualAsync;
      #callingWasmExport = true;
      #lockFreeEntry = false;
      #preserveFutureResult;
      #entryFnName = null;
      
      #onResolveHandlers = [];
      #progressWaiters = [];
      #completionPromise = null;
      #completionValue;
      #completionReady = false;
      #settleCompletionPromise;
      #rejected = false;
      
      #exitPromise = null;
      #onExitHandlers = [];
      
      #memoryIdx = null;
      #memory = null;
      // The memory named by the task's lift, which a memory named by
      // `task.return` must be: null if the lift names none, undefined if unknown.
      #liftMemory = undefined;
      
      #callbackFn = null;
      #callbackFnName = null;
      
      #postReturnFn = null;
      
      #getCalleeParamsFn = null;
      #calleeIsAsync = null;
      #holdsEntrySlot = false;
      #funcTypeIsAsync = false;
      #syncCall = false;
      #returnResultTypeIdx = null;
      
      #stringEncoding = null;
      
      #parentSubtask = null;
      
      #errHandling;
      
      #backpressurePromise;
      #backpressureWaiters = 0n;
      
      #returnLowerFns = null;
      
      #resourceScopeId;
      #resourceBorrowCount = 0;
      #resourceLenders = [];
      #resourceScopeExited = false;
      
      #subtasks = [];
      
      // Threads owned by this task, indexed by their task-scoped
      // thread id (see AsyncThread -- index 0 is always the task's
      // implicit thread, created alongside it).
      #threads = [];
      
      #entered = false;
      #exited = false;
      #errored = null;
      
      cancelled = false;
      cancelRequested = false;
      alwaysTaskReturn = false;
      
      returnCalls =  0;
      tmpRetI64HighBits = 0|0;
      
      constructor(opts) {
        this.#id = ++AsyncTask._ID;
        this.#resourceScopeId = ++RESOURCE_SCOPE_ID;
        RESOURCE_SCOPE_TASKS.set(this.#resourceScopeId, this);
        
        if (opts?.componentIdx === undefined) {
          throw new TypeError('missing component id during task creation');
        }
        this.#componentIdx = opts.componentIdx;
        
        this.#state = AsyncTask.State.INITIAL;
        this.#isAsync = opts?.isAsync ?? false;
        this.#isManualAsync = opts?.isManualAsync ?? false;
        this.#preserveFutureResult = opts?.preserveFutureResult ?? false;
        this.#entryFnName = opts.entryFnName;
        // Tasks that execute guest turns (export calls, fused
        // callees) default to true; import-handler tasks pass false
        // explicitly (they run host code nested inside the caller's
        // already-locked turn).
        this.#callingWasmExport = opts?.callingWasmExport !== false;
        
        const {
          promise: completionPromise,
          resolve: resolveCompletionPromise,
          reject: rejectCompletionPromise,
        } = promiseWithResolvers();
        this.#completionPromise = completionPromise;
        // A nested rejection can reach the root task while its Wasm
        // entrypoint is still suspended, before the export wrapper awaits
        // this promise. Mark it handled immediately while preserving the
        // original rejected promise for the eventual caller. (`catch` would pass
        // the result on, and passing on a returned future reads it.)
        completionPromise.then(() => {}, () => {});
        
        let completionSettled = false;
        const settleCompletionPromise = () => {
          if (completionSettled || !this.#completionReady) { return; }
          completionSettled = true;
          if (this.#errored !== null) {
            rejectCompletionPromise(this.#errored);
          } else if (this.#rejected) {
            rejectCompletionPromise(this.#completionValue);
          } else if (
          this.#preserveFutureResult
          && this.#completionValue instanceof FutureValue
          ) {
            this.#completionValue.resolveAsValue(resolveCompletionPromise);
          } else {
            resolveCompletionPromise(this.#completionValue);
          }
        };
        
        this.#settleCompletionPromise = settleCompletionPromise;
        this.#onResolveHandlers.push((results) => {
          if (this.#parentSubtask !== null) { return; }
          if (!this.#isAsync && !this.#isManualAsync) { return; }
          this.#completionValue = results;
          this.#completionReady = true;
          // Publish after the current guest turn returns, so a trap
          // in that turn can still reject the call. Do not wait for
          // task exit: detached work may require further host calls
          // or consumption of a returned resource's stream.
        });
        
        const {
          promise: exitPromise,
          resolve: resolveExitPromise,
          reject: rejectExitPromise,
        } = promiseWithResolvers();
        this.#exitPromise = exitPromise;
        
        this.#onExitHandlers.push(() => {
          if (this.#parentSubtask === null && (this.#isAsync || this.#isManualAsync)) {
            settleCompletionPromise();
          }
          resolveExitPromise();
        });
        
        if (opts.callbackFn) { this.#callbackFn = opts.callbackFn; }
        if (opts.callbackFnName) { this.#callbackFnName = opts.callbackFnName; }
        
        if (opts.getCalleeParamsFn) { this.#getCalleeParamsFn = opts.getCalleeParamsFn; }
        if (opts.stringEncoding) { this.#stringEncoding = opts.stringEncoding; }
        
        if (opts.parentSubtask) { this.#parentSubtask = opts.parentSubtask; }
        
        
        if (opts.errHandling) { this.#errHandling = opts.errHandling; }
      }
      
      taskState() { return this.#state; }
      id() { return this.#id; }
      componentIdx() { return this.#componentIdx; }
      entryFnName() { return this.#entryFnName; }
      
      resourceScopeId() { return this.#resourceScopeId; }
      
      addBorrowedHandle() {
        if (this.#resourceScopeExited) {
          throw new Error('cannot add a borrow to an exited resource scope');
        }
        this.#resourceBorrowCount++;
      }
      
      removeBorrowedHandle() {
        if (this.#resourceBorrowCount === 0) {
          throw new Error('resource borrow count underflow');
        }
        this.#resourceBorrowCount--;
      }
      
      addResourceLender(table, handle) {
        if (this.#resourceScopeExited) {
          throw new Error('cannot add a lender to an exited resource scope');
        }
        this.#resourceLenders.push({ table, handle });
      }
      
      validateResourceBorrowScope() {
        if (this.#resourceScopeExited) { return; }
        // Stopping abandons guest stacks, including borrows they
        // have not had a chance to drop. This is not a normal return.
        if (STORE_TRAP.stopped) {
          this.#resourceLenders = [];
          this.#resourceScopeExited = true;
          RESOURCE_SCOPE_TASKS.delete(this.#resourceScopeId);
          return;
        }
        if (this.#resourceBorrowCount !== 0) {
          throw new WebAssemblyRuntimeError('borrow handles still remain at the end of the call');
        }
        for (const { table, handle } of this.#resourceLenders) {
          const idx = handle * 2;
          const lendCount = table[idx];
          if (!Number.isInteger(lendCount) || lendCount <= 0 || lendCount >= 2**30) {
            throw new Error('invalid resource lender state at scope exit');
          }
          table[idx] = lendCount - 1;
        }
        this.#resourceLenders = [];
        this.#resourceScopeExited = true;
        RESOURCE_SCOPE_TASKS.delete(this.#resourceScopeId);
      }
      
      completionPromise() { return this.#completionPromise; }
      settleCompletion() { this.#settleCompletionPromise(); }
      exitPromise() { return this.#exitPromise; }
      
      waitForProgress() {
        const { promise, resolve } = promiseWithResolvers();
        this.#progressWaiters.push(resolve);
        return promise;
      }
      
      notifyProgress() {
        const waiters = this.#progressWaiters;
        this.#progressWaiters = [];
        for (const resolve of waiters) { resolve(); }
      }
      
      isAsync() { return this.#isAsync; }
      isManualAsync() { return this.#isManualAsync; }
      isSync() { return !this.isAsync(); }
      
      getErrHandling() { return this.#errHandling; }
      
      hasCallback() { return this.#callbackFn !== null; }
      
      getReturnMemoryIdx() { return this.#memoryIdx; }
      setReturnMemoryIdx(idx) {
        if (idx === null) { return; }
        this.#memoryIdx = idx;
      }
      
      getReturnMemory() { return this.#memory; }
      // The string encoding of the lift, which `task.return` must match (null if unknown).
      getReturnStringEncoding() { return this.#stringEncoding ?? null; }
      setReturnMemory(m) {
        if (m === null) { return; }
        this.#memory = m;
      }
      
      getLiftMemory() { return this.#liftMemory; }
      setLiftMemory(m) { this.#liftMemory = m; }
      
      setReturnLowerFns(fns) { this.#returnLowerFns = fns; }
      getReturnLowerFns() { return this.#returnLowerFns; }
      
      calleeIsAsync() { return this.#calleeIsAsync === true; }
      
      setCalleeIsAsync(value) {
        if (typeof value !== 'boolean') { throw new TypeError('callee async state must be a boolean'); }
        this.#calleeIsAsync = value;
      }
      
      setParentSubtask(subtask) {
        if (!subtask || !(subtask instanceof AsyncSubtask)) { return }
        if (this.#parentSubtask) { throw new Error('parent subtask can only be set once'); }
        this.#parentSubtask = subtask;
      }
      
      getParentSubtask() { return this.#parentSubtask; }
      
      // Registers a newly-created thread as belonging to this task
      // and assigns it its real, *component-instance-scoped* id
      // -- threads are addressed instance-wide (not per-task) so that a
      // thread of one task can target a thread of another, e.g.
      // via `thread.resume-later`.
      addThread(thread, opts) {
        // Host (-1) tasks model host-side import handling: there is no
        // component instance behind them, so no instance thread table to
        // register with (and none may be materialised on their behalf).
        if (this.#componentIdx === -1) {
          thread.setId(++AsyncTask._HOST_THREAD_ID);
          this.#threads.push(thread);
          return thread;
        }
        this.#threads.push(thread);
        if (!opts?.indexOnEntry) {
          const cstate = getOrCreateAsyncState(this.#componentIdx);
          thread.setId(cstate.threads.insert(thread));
        }
        return thread;
      }
      
      // Canonical ABI `Task.enter_implicit_thread`: the implicit thread gets
      // its index in the instance's thread table once the task enters,
      // after any wait for backpressure or the exclusive lock, so a task
      // that is still waiting holds no index.
      #indexImplicitThread() {
        const thread = this.defaultThread();
        if (this.#componentIdx === -1 || !thread || thread.hasIndex()) { return; }
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        thread.setId(cstate.threads.insert(thread));
      }
      
      // Unregisters a thread that has finished running, freeing its
      // instance-scoped id.
      removeThread(thread) {
        this.settleCompletion();
        const cstate = this.#componentIdx === -1
        ? null
        : getOrCreateAsyncState(this.#componentIdx);
        // A task that never entered holds no index to release.
        if (cstate && thread.hasIndex()) { cstate.threads.remove(thread.id()); }
        this.#threads = this.#threads.filter(t => t !== thread);
        
        // The last thread of a task may exit before the task resolves. That
        // is not a trap (Canonical ABI `Task.exit_implicit_thread`,
        // component-model#767): the task stays unresolved for good, and only
        // a caller that waits on it is affected.
        if (cstate && this.#threads.length === 0 && !this.isResolvedState() && !this.isRejected()) {
          cstate.noteUnresolvedExit(this);
        }
        // A thread exiting returns control to a sync call in progress,
        // which goes on only if it can (Canonical ABI `canon_lift`).
        cstate?.checkSyncCallBlocked();
        
        if (this.#exited && this.#threads.length === 0) {
          clearCurrentThread(this.#componentIdx, this.#id);
        }
      }
      
      // The thread created alongside this task (always the first
      // one registered). Used by task-level callback dispatch and
      // exit cleanup, which operate on the task rather than an
      // explicitly identified thread.
      defaultThread() { return this.#threads[0]; }
      
      // TODO(threads): this is very inefficient, we can pass along a root task,
      // and ideally do not need this once thread support is in place
      getRootTask() {
        let currentSubtask = this.getParentSubtask();
        let task = this;
        while (currentSubtask) {
          task = currentSubtask.getParentTask();
          currentSubtask = task.getParentSubtask();
        }
        return task;
      }
      
      setPostReturnFn(f) {
        if (!f) { return; }
        if (this.#postReturnFn) { throw new Error('postReturn fn can only be set once'); }
        this.#postReturnFn = f;
      }
      
      setCallbackFn(f, name) {
        if (!f) { return; }
        if (this.#callbackFn) { throw new Error('callback fn can only be set once'); }
        this.#callbackFn = f;
        this.#callbackFnName = name;
      }
      
      getCallbackFnName() {
        if (!this.#callbackFnName) { return undefined; }
        return this.#callbackFnName;
      }
      
      runCallbackFn(...args) {
        if (!this.#callbackFn) { throw new Error('no callback function has been set for task'); }
        if (this.#callbackFn._jcoMaySuspend === false) {
          return _withGlobalCurrentThreadMeta({
            taskID: this.#id,
            threadID: this.defaultThread().id(),
            componentIdx: this.#componentIdx,
            fn: () => this.#callbackFn.apply(null, args),
          });
        }
        return _withGlobalCurrentThreadMetaAsync({
          taskID: this.#id,
          threadID: this.defaultThread().id(),
          componentIdx: this.#componentIdx,
          fn: () => { return this.#callbackFn.apply(null, args); }
        });
      }
      
      getCalleeParams() {
        if (!this.#getCalleeParamsFn) { throw new Error('missing/invalid getCalleeParamsFn'); }
        return this.#getCalleeParamsFn();
      }
      
      // Whether this task's stack can suspend at all. Legacy manually-async
      // exports are sync-typed in the component but use JSPI precisely so
      // their guest stack may suspend. A sync-typed task whose stack can
      // suspend decides whether it may block when it blocks: it traps only
      // if none of its instance's threads is ready (see `beginSyncCall`).
      mayBlock() { return this.isAsync() || this.isManualAsync() || this.isResolvedState() || this.#funcTypeIsAsync }
      // (an async-typed function may block however it was lifted)
      setFuncTypeIsAsync(v) { this.#funcTypeIsAsync = v; }
      
      // Record that this task is a call of a non-async-typed guest function,
      // in progress until the task resolves. Until then, only threads of its
      // instance are scheduled, and a block with none of them ready traps
      // (Canonical ABI `canon_lift`).
      beginSyncCall() {
        if (this.#syncCall || this.#funcTypeIsAsync || this.#componentIdx === -1 || this.isResolvedState()) {
          return;
        }
        this.#syncCall = true;
        getOrCreateAsyncState(this.#componentIdx).beginSyncCall(this);
      }
      // Tasks entered for host-side import handling are not guest calls.
      #beginGuestSyncCall() {
        if (this.#callingWasmExport) { this.beginSyncCall(); }
      }
      #endSyncCall() {
        if (!this.#syncCall) { return; }
        this.#syncCall = false;
        getOrCreateAsyncState(this.#componentIdx).endSyncCall(this);
      }
      // The interned result type of the task's function (checked by `task.return`)
      setReturnResultTypeIdx(v) { this.#returnResultTypeIdx = v; }
      returnResultTypeIdx() { return this.#returnResultTypeIdx; }
      
      mayEnter(task) {
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        if (cstate.hasBackpressure()) {
          _debugLog('[AsyncTask#mayEnter()] disallowed due to backpressure', { taskID: this.#id });
          return false;
        }
        if (!cstate.callingSyncImport()) {
          _debugLog('[AsyncTask#mayEnter()] disallowed due to sync import call', { taskID: this.#id });
          return false;
        }
        const callingSyncExportWithSyncPending = cstate.callingSyncExport && !task.isAsync;
        if (!callingSyncExportWithSyncPending) {
          _debugLog('[AsyncTask#mayEnter()] disallowed due to sync export w/ sync pending', { taskID: this.#id });
          return false;
        }
        return true;
      }
      
      enterSync() {
        if (this.needsExclusiveLock()) {
          const cstate = getOrCreateAsyncState(this.#componentIdx);
          if (!cstate.isExclusivelyLocked()) {
            cstate.exclusiveLock(this.#id);
          } else {
            // A host-called sync export arriving while another
            // task's turn holds the lock: synchronous entry
            // cannot wait, and historically this entry silently
            // stole the hold. Run without the lock instead --
            // the holder's bookkeeping stays intact and its
            // release still pairs
            this.#lockFreeEntry = true;
            _debugLog('[AsyncTask#enterSync()] entering without exclusive lock', {
              taskID: this.#id,
              componentIdx: this.#componentIdx,
            });
          }
        }
        this.#indexImplicitThread();
        this.#beginGuestSyncCall();
        return true;
      }
      
      tryEnter() {
        if (this.#entered) {
          throw new Error(`task with ID [${this.#id}] should not be entered twice`);
        }
        
        if (this.deliverPendingCancel({ cancellable: true })) {
          this.cancel();
          return false;
        }
        
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        if (!this.#isAsyncEntry()) {
          this.#entered = true;
          this.#indexImplicitThread();
          this.#beginGuestSyncCall();
          return true;
        }
        // Canonical ABI `Task.enter_implicit_thread`: while other tasks
        // wait to enter, a new entry waits at least once as well.
        if (cstate.numWaitingToEnter() > 0 || !this.#mayEnter(cstate)) { return null; }
        if (this.needsExclusiveLock()) { cstate.exclusiveLock(this.#id); }
        
        if (this.deliverPendingCancel({ cancellable: true })) {
          cstate.exclusiveRelease(this.#id);
          this.cancel();
          return false;
        }
        
        this.#entered = true;
        this.#indexImplicitThread();
        this.#beginGuestSyncCall();
        return true;
      }
      
      enterHost() {
        if (this.#entered) {
          throw new Error(`task with ID [${this.#id}] should not be entered twice`);
        }
        
        // If cancellation was requested before the task was entered, resolve
        // as cancelled without ever running host code
        if (this.deliverPendingCancel({ cancellable: true })) {
          this.cancel();
          return false;
        }
        
        getOrCreateAsyncState(this.#componentIdx);
        
        this.#entered = true;
        // A guest task may be synchronously blocked in this
        // host entry. Propagate that boundary so an async
        // cancellation driver can yield BLOCKED while the host
        // operation is outstanding.
        const parentTask = this.#parentSubtask?.getParentTask();
        if (
        parentTask?.taskState() === AsyncTask.State.CANCEL_DELIVERED
        || (parentTask && !parentTask.hasCallback())
        ) {
          parentTask.notifyProgress();
        }
        return this.#entered;
      }
      
      async enter(opts) {
        _debugLog('[AsyncTask#enter()] args', {
          taskID: this.#id,
          componentIdx: this.#componentIdx,
          subtaskID: this.getParentSubtask()?.id(),
          args: opts,
          entryFnName: this.#entryFnName,
        });
        
        if (opts?.isHost) { return this.enterHost(); }
        
        if (this.#entered) {
          throw new Error(`task with ID [${this.#id}] should not be entered twice`);
        }
        
        // If cancellation was requested before the task was entered, resolve
        // as cancelled without ever running guest code
        if (this.deliverPendingCancel({ cancellable: true })) {
          this.cancel();
          return false;
        }
        
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        
        // NOTE: concurrent task lifetimes within one component instance are
        // permitted by the Component Model: entry is governed by the
        // backpressure and exclusive-lock checks below (the lock is held per
        // execution turn, not for the task's lifetime).
        //
        // Serializing entire task lifetimes here (the former "execution slot" queue)
        // deadlocks pipelines where a parked long-lived task's progress depends on a
        // later entry into the same component.
        
        // Calls to sync-typed functions are not subject to backpressure or
        // the exclusive lock, and enter immediately.
        if (!this.#isAsyncEntry()) {
          this.#entered = true;
          this.#indexImplicitThread();
          this.#beginGuestSyncCall();
          return this.#entered;
        }
        
        let entered = false;
        try {
          entered = await this.#enterImplicitThread(cstate);
          return entered;
        } finally {
          if (!entered) { this.endInitialInvocation(); }
        }
      }
      
      // The initial invocation of this task ended (it returned, blocked or trapped):
      // the next entry into the instance may be admitted (Canonical ABI
      // `Store.invoke` runs a call until it first blocks or returns).
      endInitialInvocation() {
        if (!this.#holdsEntrySlot) { return; }
        this.#holdsEntrySlot = false;
        getOrCreateAsyncState(this.#componentIdx).endEntry(this.#id);
      }
      
      // The task's thread blocked: its initial invocation is over, and so is the
      // initial invocation of each caller that waits on it through a synchronous
      // lowering, since that caller's thread blocks with it (Canonical ABI
      // `canon_lower`, whose synchronous caller waits once the callee's
      // thread has blocked).
      endInitialInvocationOnBlock() {
        let task = this;
        for (;;) {
          task.endInitialInvocation();
          const subtask = task.getParentSubtask();
          if (subtask === null || subtask === undefined || subtask.isAsync) { return; }
          task = subtask.getParentTask();
        }
      }
      
      // Whether entry into this task's instance is subject to backpressure
      // and, when the task needs it, the exclusive lock. In the Canonical ABI
      // (`Task.enter_implicit_thread`) that is decided by the callee's
      // function type alone, not by how the caller lowered the call.
      #isAsyncEntry() {
        return this.#componentIdx !== -1 && this.#callingWasmExport && this.#funcTypeIsAsync;
      }
      
      // The condition an entering task waits for (Canonical ABI
      // `has_backpressure`), plus jco's entry slot (see `beginEntry`). A
      // stackful task does not need the exclusive lock, so it does not wait
      // for it.
      #mayEnter(cstate) {
        if (cstate.entrySlotBusy(this.#id) || cstate.hasBackpressure()) { return false; }
        return !this.needsExclusiveLock() || !cstate.isExclusivelyLocked();
      }
      
      // Canonical ABI `Task.enter_implicit_thread`. A task waits when it may
      // not enter yet or other tasks are already waiting to; it then waits
      // only for its own condition, so it is never held behind a waiting task
      // that needs the exclusive lock when it does not need the lock itself.
      async #enterImplicitThread(cstate) {
        // A task held back only by jco's entry slot is not waiting to
        // enter in the Canonical ABI's sense: the slot stands for the
        // initial invocation of an entry the Canonical ABI would have run to
        // completion already. It waits until the slot is offered to it, then
        // checks its own condition like any other entry.
        if (cstate.numWaitingToEnter() === 0 && cstate.entrySlotBusy(this.#id)) {
          await cstate.waitForEntrySlot(this.#id);
        }
        try {
          return await this.#enterImplicitThreadAfterSlotWait(cstate);
        } finally {
          // Entering takes up the offer; otherwise the slot passes on.
          cstate.passEntrySlot(this.#id);
        }
      }
      async #enterImplicitThreadAfterSlotWait(cstate) {
        // Cancelled before it started while it waited to be offered the
        // entry slot: the task was retired already and must not run.
        if (this.isResolvedState() || this.isCancelled()) { return false; }
        let keepGoing = true;
        if (cstate.numWaitingToEnter() > 0 || !this.#mayEnter(cstate)) {
          // This task waits through the scheduler, so other entries
          // may take the slot meanwhile.
          cstate.passEntrySlot(this.#id);
          cstate.addWaitingToEnter();
          try {
            // Another entry may run between this task becoming ready and
            // resuming, so the condition is checked again once resumed.
            do {
              keepGoing = await this.waitUntil({
                readyFn: () => this.#mayEnter(cstate),
                cancellable: true,
              });
            } while (keepGoing && !this.isResolvedState() && !this.isCancelled() && !this.#mayEnter(cstate));
          } finally {
            cstate.removeWaitingToEnter();
          }
          // Cancelled before it started while it waited: the task was
          // retired already.
          if (this.isResolvedState() || this.isCancelled()) { return false; }
          if (!keepGoing && this.#state === AsyncTask.State.CANCEL_DELIVERED) {
            this.cancel();
            return false;
          }
        }
        
        // The store may have trapped (e.g. a deadlock was detected) while
        // this task waited to enter: it must not run, and its call fails
        // with that trap.
        try {
          cstate.throwIfInterrupted();
        } catch (err) {
          this.setErrored(err);
          return false;
        }
        if (!keepGoing) { return false; }
        
        // Cancellation can be requested while entry is waiting. Do not
        // execute the guest for a task that should no longer start.
        if (this.deliverPendingCancel({ cancellable: true })) {
          this.cancel();
          return false;
        }
        
        // The initial invocation runs under this hold, and the driver loop
        // releases and re-acquires it per turn thereafter.
        if (this.needsExclusiveLock()) { cstate.exclusiveLock(this.#id); }
        cstate.beginEntry(this.#id);
        this.#holdsEntrySlot = true;
        this.#entered = true;
        this.#indexImplicitThread();
        this.#beginGuestSyncCall();
        return this.#entered;
      }
      
      isRunningState() { return this.#state !== AsyncTask.State.RESOLVED; }
      isResolvedState() { return this.#state === AsyncTask.State.RESOLVED; }
      isResolved() { return this.#state === AsyncTask.State.RESOLVED; }
      isExited() { return this.#exited; }
      hasEntered() { return this.#entered; }
      
      async waitUntil(opts) {
        const { readyFn, cancellable } = opts;
        _debugLog('[AsyncTask#waitUntil()] args', { taskID: this.#id, args: { cancellable } });
        
        // TODO(fix): check for cancel
        // TODO(fix): determinism
        
        const keepGoing = await this.suspendUntil({
          readyFn,
          cancellable,
        });
        
        return keepGoing;
      }
      
      async yieldUntil(opts) {
        const { readyFn, cancellable } = opts;
        _debugLog('[AsyncTask#yieldUntil()]', {
          taskID: this.#id,
          args: {
            cancellable,
          },
          componentIdx: this.#componentIdx,
        });
        
        // A callback YIELD is an explicit request to let other work run.
        // Unlike waits whose condition is already ready, it must always
        // suspend for at least one scheduler turn.
        const keepGoing = await this.immediateSuspend({ readyFn, cancellable });
        if (keepGoing) {
          return {
            code: ASYNC_EVENT_CODE.NONE,
            payload0: 0,
            payload1: 0,
          };
        }
        
        return {
          code: ASYNC_EVENT_CODE.TASK_CANCELLED,
          payload0: 0,
          payload1: 0,
        };
      }
      
      async suspendUntil(opts) {
        const { cancellable, readyFn } = opts;
        _debugLog('[AsyncTask#suspendUntil()] args', {
          taskID: this.#id,
          args: {
            cancellable,
          },
          componentIdx: this.#componentIdx,
        });
        
        const pendingCancelled = this.deliverPendingCancel({ cancellable });
        if (pendingCancelled) { return false; }
        
        const completed = await this.immediateSuspendUntil({ readyFn, cancellable });
        return completed;
      }
      
      suspendUntilCallback(opts, onResume) {
        const { cancellable, readyFn } = opts;
        if (this.deliverPendingCancel({ cancellable })) {
          onResume(false);
          return;
        }
        
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        cstate.suspendTask({
          task: this,
          cancellable,
          readyFn: () => {
            if (cancellable && this.#state === AsyncTask.State.CANCEL_PENDING) {
              return true;
            }
            return readyFn();
          },
          onResume: (keepGoing) => {
            if (keepGoing && this.deliverPendingCancel({ cancellable })) {
              keepGoing = false;
            }
            onResume(keepGoing);
          },
        });
      }
      
      // TODO(threads): equivalent to thread.suspend_until()
      async immediateSuspendUntil(opts) {
        const { cancellable, readyFn } = opts;
        _debugLog('[AsyncTask#immediateSuspendUntil()] args', {
          args: {
            cancellable,
            readyFn,
          },
          taskID: this.#id,
          componentIdx: this.#componentIdx,
        });
        
        const ready = readyFn();
        if (ready && ASYNC_DETERMINISM === 'random') {
          const coinFlip = _coinFlip();
          if (coinFlip) { return true }
        }
        
        const keepGoing = await this.immediateSuspend({ cancellable, readyFn });
        return keepGoing;
      }
      
      async immediateSuspend(opts) {
        // Entry can wait on backpressure before a guest register window exists.
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        const thread = this.#entered
        ? cstate.threads.get(_getGlobalCurrentThreadMeta(this.#componentIdx).threadID)
        : this.defaultThread();
        if (!thread || thread.task() !== this) { throw new Error('invalid current thread for wait'); }
        // Suspending a core Wasm stack retains the task's exclusive
        // lock. Only a callback return releases it between turns.
        return thread.suspend({ ...opts, releaseLock: false });
      }
      
      deliverPendingCancel(opts) {
        const { cancellable } = opts;
        _debugLog('[AsyncTask#deliverPendingCancel()]', {
          args: { cancellable },
          taskID: this.#id,
          componentIdx: this.#componentIdx,
        });
        
        if (cancellable && this.#state === AsyncTask.State.CANCEL_PENDING) {
          this.#state = AsyncTask.State.CANCEL_DELIVERED;
          return true;
        }
        
        return false;
      }
      
      isCancelled() { return this.cancelled }
      cancellationRequested() { return this.cancelRequested; }
      cancellationPending() { return this.#state === AsyncTask.State.CANCEL_PENDING; }
      
      // Request cooperative cancellation of this task, called on behalf of a
      // supertask performing `subtask.cancel` on the subtask this task backs.
      //
      // The request is delivered at this task's next cancellable wait
      // (see suspendUntil/immediateSuspend), at which point the task is
      // expected to acknowledge via `task.cancel` or still resolve via
      // `task.return`.
      requestCancellation() {
        _debugLog('[AsyncTask#requestCancellation()] args', {
          taskID: this.#id,
          componentIdx: this.#componentIdx,
          state: this.#state,
        });
        if (this.isResolvedState() || this.cancelRequested) { return; }
        this.cancelRequested = true;
        if (this.#state === AsyncTask.State.INITIAL) {
          this.#state = AsyncTask.State.CANCEL_PENDING;
          // A task still waiting for backpressure or its
          // initial instance lock has no guest thread to
          // resume. Cancellation is therefore delivered
          // and acknowledged eagerly as
          // CANCELLED_BEFORE_STARTED.
          if (!this.#entered) {
            this.deliverPendingCancel({ cancellable: true });
            this.cancel();
            
            const cstate = getOrCreateAsyncState(this.#componentIdx);
            // `enter()` may already be parked either in the scheduler's
            // explicit-backpressure wait or in the exclusive-lock FIFO.
            // Wake/remove that entry work now so it cannot retain a timer,
            // waiter count, or lock-queue slot after cancellation.
            cstate.resumeTaskByID(this.#id);
            cstate.cancelExclusiveLockWaiter(this.#id);
            
            // No guest thread was registered, so no driver loop will call
            // `exit()`. Retire the task's JS bookkeeping explicitly.
            this.exit({ skipExclusiveLockCheck: true });
            return;
          }
        }
        // Nudge the component's tick loop so that any suspended cancellable
        // wait observes the pending cancellation promptly
        getOrCreateAsyncState(this.#componentIdx).runTickLoop();
      }
      
      cancel(args) {
        _debugLog('[AsyncTask#cancel()] args', { });
        if (this.taskState() !== AsyncTask.State.CANCEL_DELIVERED) {
          throw new WebAssemblyRuntimeError('`task.cancel` called by task which has not been cancelled');
        }
        this.validateResourceBorrowScope();
        this.cancelled = true;
        // Cancelled tasks resolve with no value (spec: `Task.cancel` calls
        // `on_resolve(None)`); an explicit error is only present on the
        // host-driven rejection path (see `reject()`).
        this.onResolve(args?.error ?? null);
        this.#state = AsyncTask.State.RESOLVED;
        this.#endSyncCall();
        // A task cancelled before entry has no driver loop that can
        // report its exit. Entered tasks notify after releasing their
        // component turn in `exit()`.
        if (!this.#entered) { this.notifyProgress(); }
      }
      
      onResolve(taskValue) {
        const handlers = this.#onResolveHandlers;
        this.#onResolveHandlers = [];
        for (const f of handlers) {
          try {
            f(taskValue);
          } catch (err) {
            _debugLog("[AsyncTask#onResolve] error during task resolve handler", err);
            throw err;
          }
        }
        
        // Rejections are control-flow failures, not canonical ABI results.
        // Propagate them through the subtask chain without running return
        // lowering or post-return hooks for a successful result.
        if (this.#rejected) {
          this.#parentSubtask?.reject(taskValue);
          return;
        }
        
        // NOTE: if the parent subtask has already been resolved (e.g. it was
        // cancelled via `subtask.cancel` while this task was still pending),
        // this task's resolution must be discarded rather than delivered.
        const parentSubtaskPending = this.#parentSubtask && !this.#parentSubtask.isResolved();
        const taskReturned = !this.isCancelled();
        
        if (parentSubtaskPending && taskReturned) {
          const meta = this.#parentSubtask.getCallMetadata();
          // Run the rturn fn if it has not already been called -- this *should* have happened in
          // `task.return`, but some paths do not go through task.return (e.g. async lower of sync fn
          // which goes through prepare + async-start-call)
          if (meta.returnFn && !meta.returnFnCalled) {
            _debugLog('[AsyncTask#onResolve()] running returnFn', {
              componentIdx: this.#componentIdx,
              taskID: this.#id,
              subtaskID: this.#parentSubtask.id(),
            });
            const callerTask = this.#parentSubtask.getParentTask();
            meta.returnFnResult = _withGlobalCurrentThreadMeta({
              taskID: callerTask.id(),
              threadID: meta.callerThreadID,
              componentIdx: callerTask.componentIdx(),
              fn: () => meta.returnFn.apply(null, [taskValue, meta.resultPtr]),
            });
            meta.returnFnCalled = true;
          }
        }
        
        if (this.#postReturnFn && taskReturned) {
          _debugLog('[AsyncTask#onResolve()] running post return ', {
            componentIdx: this.#componentIdx,
            taskID: this.#id,
          });
          try {
            _withGlobalCurrentThreadMeta({
              taskID: this.#id,
              threadID: this.defaultThread().id(),
              componentIdx: this.#componentIdx,
              fn: () => this.#postReturnFn(taskValue),
            });
          } catch (err) {
            err = _postReturnTrap(this.#componentIdx, err);
            this.reject(err);
            throw err;
          }
        }
        
        if (parentSubtaskPending) {
          this.#parentSubtask.onResolve(taskValue);
        }
      }
      
      registerOnResolveHandler(f) {
        this.#onResolveHandlers.push(f);
      }
      
      isRejected() { return this.#rejected; }
      
      isErrored() { return this.#errored; }
      setErrored(err) {
        // Preserve the originating trap when unwinding through
        // additional guest frames produces secondary traps (often
        // an `unreachable` after a call which was expected to trap).
        if (this.#errored === null) { this.#errored = err; }
      }
      
      stop(err) {
        this.reject(err);
        // A JSPI stack may still be awaiting a host import. Publish
        // rejection now, including for nested host tasks whose normal
        // completion is delivered through their parent subtask.
        this.#completionReady = true;
        this.#settleCompletionPromise();
      }
      
      reject(taskErr) {
        _debugLog('[AsyncTask#reject()] args', {
          componentIdx: this.#componentIdx,
          taskID: this.#id,
          parentSubtask: this.#parentSubtask,
          parentSubtaskID: this.#parentSubtask?.id(),
          entryFnName: this.entryFnName(),
          callbackFnName: this.#callbackFnName,
          errMsg: taskErr.message,
        });
        
        this.setErrored(taskErr);
        if (this.#rejected) { return; }
        
        // A task may call `task.return` before its callback exits.
        // A trap in cleanup or spawned work must still reject the
        // host call and poison the enclosing task chain.
        if (this.isResolvedState()) {
          this.#rejected = true;
          this.#errored = taskErr;
          const parentTask = this.#parentSubtask?.getParentTask();
          if (parentTask) { parentTask.reject(taskErr); }
          return;
        }
        
        this.#rejected = true;
        this.cancelRequested = true;
        this.#state = AsyncTask.State.CANCEL_PENDING;
        const cancelled = this.deliverPendingCancel({ cancellable: true });
        
        // TODO: do cleanup here to reset the machinery so we can run again?
        
        this.cancel({ error: taskErr });
        
        // A task whose threads all exited unresolved has no thread left to
        // settle its completion on exit, so settle it here.
        if (this.#exited && this.#threads.length === 0) {
          this.#settleCompletionPromise();
        }
      }
      
      resolve(results) {
        _debugLog('[AsyncTask#resolve()] args', {
          componentIdx: this.#componentIdx,
          taskID: this.#id,
          entryFnName: this.entryFnName(),
          callbackFnName: this.#callbackFnName,
        });
        
        if (this.#state === AsyncTask.State.RESOLVED) {
          if (this.#errored !== null) { throw this.#errored; }
          throw new WebAssemblyRuntimeError("task has already resolved");
        }
        
        this.validateResourceBorrowScope();
        
        this.#state = AsyncTask.State.RESOLVED;
        this.#endSyncCall();
        
        switch (results.length) {
          case 0:
          this.onResolve(undefined);
          break;
          case 1:
          this.onResolve(results[0]);
          break;
          default:
          _debugLog('[AsyncTask#resolve()] unexpected number of results', {
            componentIdx: this.#componentIdx,
            results,
            taskID: this.#id,
            subtaskID: this.#parentSubtask?.id(),
            entryFnName: this.#entryFnName,
            callbackFnName: this.#callbackFnName,
          });
          throw new Error('unexpected number of results');
        }
      }
      
      exit(args) {
        _debugLog('[AsyncTask#exit()]', {
          componentIdx: this.#componentIdx,
          taskID: this.#id,
        });
        
        this.endInitialInvocation();
        this.#endSyncCall();
        if (this.#exited)  { throw new Error("task has already exited"); }
        
        // Validate before publishing exit or running its handlers.
        // Otherwise a failed exit leaves #exited true, so the driver
        // cannot finish rejection cleanup and settle the host call.
        this.validateResourceBorrowScope();
        
        // Host (-1) tasks have no component instance (and so no async
        // state or exclusive lock); do not materialise one for them.
        const state = this.#componentIdx === -1
        ? null
        : getOrCreateAsyncState(this.#componentIdx);
        if (!state && this.#componentIdx !== -1) {
          throw new Error('missing async state for component [' + this.#componentIdx + ']');
        }
        
        if (state && !args?.skipExclusiveLockCheck && !this.#lockFreeEntry) {
          if (this.needsExclusiveLock() && !state.exclusivelyLockedBy(this.#id)) {
            throw new Error(`task [${this.#id}] exit: component [${this.#componentIdx}] should have been exclusively locked by it`);
          }
        }
        
        // Ownership-checked: releases only this task's own hold (a
        // task exiting while another task's turn holds the lock no
        // longer clears the foreign hold).
        if (state) { state.exclusiveRelease(this.#id); }
        this.notifyProgress();
        
        for (const f of this.#onExitHandlers) {
          try {
            f();
          } catch (err) {
            console.error("error during task exit handler", err);
            throw err;
          }
        }
        
        this.#exited = true;
        this.removeThread(this.defaultThread());
        if (this.#threads.length > 0) {
          clearCurrentThread(this.#componentIdx, this.#id, { preserveTask: true });
        }
      }
      
      needsExclusiveLock() {
        // Host (-1) tasks model host-side import handling: there is no
        // guest linear memory or executor state to protect, and host
        // calls from unrelated guest components would contend spuriously.
        if (this.#componentIdx === -1) { return false; }
        // Import-handler tasks (CallInterface) run host code nested
        // inside the calling guest turn, which already holds the
        // lock; only tasks that execute guest turns need it.
        if (!this.#callingWasmExport) { return false; }
        // Automatic backpressure only applies to async function
        // types. A sync-typed call may run ready callback threads
        // before returning, so holding this lock would deadlock it.
        if (!this.#funcTypeIsAsync) { return false; }
        // Canonical ABI `Task.needs_exclusive`: a sync-lifted or
        // callback-lifted callee needs the lock, a stackful one does not.
        // This depends on the callee's lift options, not on how the caller
        // lowered the call.
        return !this.#liftIsAsync() || this.hasCallback();
      }
      
      // Whether the callee was lifted async. Tasks that are not told the
      // lift options separately were created with them.
      #liftIsAsync() { return this.#calleeIsAsync ?? this.#isAsync; }
      
      createSubtask(args) {
        _debugLog('[AsyncTask#createSubtask()] args', args);
        const { componentIdx, childTask, callMetadata, fnName, isAsync, isManualAsync } = args;
        
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        if (!cstate) {
          throw new Error(`invalid/missing async state for component idx [${componentIdx}]`);
        }
        
        const waitable = new Waitable({
          componentIdx: this.#componentIdx,
          target: `subtask (internal ID [${this.#id}])`,
        });
        
        const newSubtask = new AsyncSubtask({
          componentIdx,
          childTask,
          parentTask: this,
          callMetadata,
          isAsync,
          isManualAsync,
          fnName,
          waitable,
        });
        this.#subtasks.push(newSubtask);
        newSubtask.setTarget(`subtask (internal ID [${newSubtask.id()}], waitable [${waitable.idx()}], component [${componentIdx}])`);
        // The subtask gets a handle index in this task's table only once the
        // guest is given it (see `AsyncSubtask#ensureHandle`).
        return newSubtask;
      }
      
      getLatestSubtask() {
        return this.#subtasks.at(-1);
      }
      
      getSubtaskByWaitableRep(rep) {
        if (rep === undefined) { throw new TypeError('missing rep'); }
        return this.#subtasks.find(s => s.waitableRep() === rep);
      }
      
      currentSubtask() {
        _debugLog('[AsyncTask#currentSubtask()]');
        if (this.#subtasks.length === 0) { return undefined; }
        return this.#subtasks.at(-1);
      }
      
      removeSubtask(subtask) {
        if (this.#subtasks.length === 0) {
          throw new Error('cannot end current subtask: no current subtask');
        }
        this.#subtasks = this.#subtasks.filter(t => t !== subtask);
        return subtask;
      }
    }
    
    function _recordTrap(componentIdx, err, convertsRangeErrors = false) {
      // A built-in reading or writing guest memory past its end fails with a
      // DataView RangeError: that is the Canonical ABI's out-of-bounds trap.
      if (convertsRangeErrors && err instanceof RangeError) {
        err = new WebAssemblyRuntimeError('out of bounds memory access');
      }
      if (err instanceof WebAssemblyRuntimeError) {
        // (a trampoline without a static instance records against the
        // component whose guest code is running)
        const idx = componentIdx ?? CURRENT_TASK_META.current?.componentIdx;
        if (idx !== undefined && idx !== null) {
          getOrCreateAsyncState(idx).markTrapped(err);
        }
      }
      return err;
    }
    
    class AsyncThread {
      static State = {
        // Explicitly spawned (`thread.new-indirect`) threads start
        // here; the implicit thread of a task skips straight to
        // RUNNING since it is the task's own entry.
        NOT_STARTED: 'not-started',
        RUNNING: 'running',
        COMPLETED: 'completed',
      }
      
      // Component-instance-scoped id (the canonical ABI's
      // `Thread.index`) -- globally unique within the instance,
      // *not* per task, since a thread of one task may be
      // targeted (e.g. by `thread.resume-later`) by code
      // running in a different task of the same instance.
      // Assigned post-construction by `Task#addThread()`, or for an
      // implicit thread that waits to enter, once its task enters; the
      // task is the only code allowed to insert into the instance's
      // thread table.
      #id = null;
      #componentIdx;
      #task;
      #state;
      #startFn = null;
      #implicit;
      #awaitedCallee = null;
      storage = [0, 0];
      
      constructor (opts) {
        if (opts?.componentIdx === undefined) {
          throw new TypeError('missing component id during thread creation');
        }
        this.#componentIdx = opts.componentIdx;
        
        if (!opts?.task) {
          throw new TypeError('missing task during thread creation');
        }
        this.#task = opts.task;
        
        // Explicitly spawned threads provide a `startFn` and begin
        // NOT_STARTED; the task's own implicit thread has none and
        // is already running by the time it's constructed.
        if (opts.startFn) {
          this.#startFn = opts.startFn;
          this.#state = AsyncThread.State.NOT_STARTED;
        } else {
          this.#state = AsyncThread.State.RUNNING;
        }
        this.#implicit = !opts.startFn;
      }
      
      // Whether this is its task's implicit thread (not made by `thread.new-indirect`).
      isImplicit() { return this.#implicit; }
      
      // The callee task this thread waits on through a synchronous lowering.
      // Until the callee settles, the thread is blocked on it (Canonical ABI
      // `canon_lower`), even though its stack waits on the callee rather than
      // in the scheduler.
      awaitedCallee() { return this.#awaitedCallee; }
      setAwaitedCallee(task) { this.#awaitedCallee = task; }
      
      id() { return this.#id; }
      // Whether the thread has been given its index in the instance's thread table.
      hasIndex() { return this.#id !== null; }
      setId(id) {
        if (this.#id !== null) { throw new Error('thread id can only be assigned once'); }
        this.#id = id;
      }
      componentIdx() { return this.#componentIdx; }
      task() { return this.#task; }
      taskID() { return this.#task.id(); }
      state() { return this.#state; }
      
      // Delegate task-scoped bookkeeping that doesn't yet have a
      // thread-specific notion (cancellation, progress waiters,
      // the subtask this task is answering) to the owning task.
      isCancelled() { return this.#task.isCancelled(); }
      isRejected() { return this.#task.isRejected(); }
      notifyProgress() { return this.#task.notifyProgress(); }
      entryFnName() { return this.#task.entryFnName(); }
      getParentSubtask() { return this.#task.getParentSubtask(); }
      
      async suspend(opts) {
        const cstate = getOrCreateAsyncState(this.#componentIdx);
        const task = this.#task;
        task.endInitialInvocationOnBlock();
        task.settleCompletion();
        const { cancellable, readyFn, releaseLock = false } = opts;
        if (task.deliverPendingCancel({ cancellable })) { return false; }
        const reacquireLock = releaseLock && task.needsExclusiveLock() && cstate.exclusivelyLockedBy(task.id());
        if (reacquireLock) { cstate.exclusiveRelease(task.id()); }
        try {
          const keepGoing = await cstate.suspendThread({
            ...opts,
            thread: this,
            readyFn: () => (cancellable && task.cancellationPending()) || readyFn(),
          });
          cstate.throwIfInterrupted();
          if (keepGoing && task.deliverPendingCancel({ cancellable })) { return false; }
          return !!keepGoing;
        } finally {
          if (reacquireLock && !cstate.exclusivelyLockedBy(task.id())) {
            await cstate.acquireExclusiveLock(task.id());
          }
        }
      }
      
      // Begins running a NOT_STARTED (explicitly spawned) thread's
      // start function. Runs detached -- the caller (`thread.resume-later`)
      // does not wait for the thread to finish or even reach its first
      // suspension point.
      start() {
        if (this.#state !== AsyncThread.State.NOT_STARTED) {
          throw new Error(`cannot start thread [${this.#id}] in state [${this.#state}]`);
        }
        this.#state = AsyncThread.State.RUNNING;
        const startFn = this.#startFn;
        this.#startFn = null;
        
        _withGlobalCurrentThreadMetaAsync({
          threadID: this.#id,
          taskID: this.#task.id(),
          componentIdx: this.#componentIdx,
          fn: async () => {
            getOrCreateAsyncState(this.#componentIdx).throwIfInterrupted();
            return startFn();
          },
        }).then(() => {
          this.#state = AsyncThread.State.COMPLETED;
          this.#task.removeThread(this);
        }).catch((err) => {
          err = _recordTrap(this.#componentIdx, err);
          this.#state = AsyncThread.State.COMPLETED;
          _debugLog('[AsyncThread#start()] spawned thread errored', {
            threadID: this.#id,
            taskID: this.#task.id(),
            componentIdx: this.#componentIdx,
            err,
          });
          this.#task.setErrored(err);
          this.#task.reject(err);
          this.#task.removeThread(this);
        });
      }
    }
    
    function createNewCurrentImplicitThread(args) {
      _debugLog('[createNewCurrentImplicitThread()] args', args);
      const {
        componentIdx,
        isAsync,
        isManualAsync,
        preserveFutureResult,
        entryFnName,
        parentSubtaskID,
        callbackFnName,
        getCallbackFn,
        getParamsFn,
        stringEncoding,
        errHandling,
        getCalleeParamsFn,
        resultPtr,
        callingWasmExport,
        indexOnEntry,
      } = args;
      if (componentIdx === undefined || componentIdx === null) {
        throw new Error('missing/invalid component instance index while starting task');
      }
      let taskMetas = ASYNC_TASKS_BY_COMPONENT_IDX.get(componentIdx);
      const callbackFn = getCallbackFn ? getCallbackFn() : null;
      
      const newTask = new AsyncTask({
        componentIdx,
        isAsync,
        isManualAsync,
        preserveFutureResult,
        entryFnName,
        callbackFn,
        callbackFnName,
        stringEncoding,
        getCalleeParamsFn,
        resultPtr,
        errHandling,
        callingWasmExport,
      });
      
      const newTaskID = newTask.id();
      const newTaskMeta = { id: newTaskID, componentIdx, task: newTask };
      
      // Every task starts with a single implicit thread, registered
      // the same way as explicitly spawned ones (`thread.new-indirect`):
      // `addThread` assigns its real, instance-scoped id, unless the
      // thread is to be indexed once the task enters.
      const newThread = newTask.addThread(new AsyncThread({
        componentIdx,
        task: newTask,
      }), { indexOnEntry });
      const newThreadID = newThread.id();
      
      // NOTE: do not track host tasks
      ASYNC_CURRENT_TASK_IDS.push(newTaskID);
      ASYNC_CURRENT_COMPONENT_IDXS.push(componentIdx);
      
      if (!taskMetas) {
        taskMetas = [newTaskMeta];
        ASYNC_TASKS_BY_COMPONENT_IDX.set(componentIdx, [newTaskMeta]);
      } else {
        taskMetas.push(newTaskMeta);
      }
      
      return { task: newTask, thread: newThread, taskID: newTaskID, threadID: newThreadID };
    }
    
    function _checkMayLeave(componentIdx) {
      if (INSTANCE_FLAGS.get(componentIdx)?.value !== 1) {
        throw new WebAssemblyRuntimeError('cannot leave component instance');
      }
    }
    
    function _setGlobalCurrentThreadMeta(args) {
      if (!args) { throw new TypeError('args missing'); }
      if (args.taskID === undefined) { throw new TypeError('missing task ID'); }
      if (args.threadID === undefined) { throw new TypeError('missing thread ID'); }
      if (args.componentIdx === undefined) { throw new TypeError('missing component idx'); }
      const { taskID, threadID, componentIdx } = args;
      return CURRENT_TASK_META.current =
      CURRENT_TASK_META[componentIdx] = { threadID, taskID, componentIdx };
    }
    
    
    async function _clearCurrentTask(args) {
      _debugLog('[_clearCurrentTask()] args', args);
      if (!args) { throw new TypeError('args missing'); }
      if (args.taskID === undefined) { throw new TypeError('missing task ID'); }
      if (args.threadID === undefined) { throw new TypeError('missing thread ID'); }
      if (args.componentIdx === undefined) { throw new TypeError('missing component idx'); }
      const { taskID, threadID, componentIdx } = args;
      
      const meta = CURRENT_TASK_META[componentIdx];
      if (!meta) { throw new Error(`missing current thread meta for component idx [${componentIdx}]`); }
      
      if (meta.threadID !== threadID) {
        throw new Error(`thread ID [${meta.threadID}] != requested ID [${threadID}]`);
      }
      if (meta.taskID !== taskID) {
        throw new Error(`task ID [${meta.taskID}] != requested ID [${taskID}]`);
      }
      if (meta.componentIdx !== componentIdx) {
        throw new Error(`component idx [${meta.componentIdx}] != requested idx [${componentIdx}]`);
      }
      
      CURRENT_TASK_META[componentIdx] = null;
      if (CURRENT_TASK_META.current?.threadID === threadID &&
      CURRENT_TASK_META.current?.taskID === taskID) {
        CURRENT_TASK_META.current = null;
      }
    }
    
    function _lowerImportBackwardsCompat(args) {
      const params = [...arguments].slice(1);
      _debugLog('[_lowerImportBackwardsCompat()] args', { args, params });
      const {
        functionIdx,
        componentIdx,
        isAsync,
        isManualAsync,
        paramLiftFns,
        resultLowerFns,
        hasResultPointer,
        funcTypeIsAsync,
        metadata,
        memoryIdx,
        getMemoryFn,
        getReallocFn,
        importFn,
        stringEncoding,
      } = args;
      
      _checkMayLeave(componentIdx);
      
      const meta = _getGlobalCurrentThreadMeta(componentIdx);
      let taskMeta = meta && getCurrentTask(componentIdx, meta.taskID);
      let createdTask;
      
      // Some components depend on initialization logic (i.e. `_initialize` or some such
      // core wasm export) that is embedded in the component, but is not executed or wizer'd
      // away before the transpiled component is attempted to be used.
      //
      // These components execut their initialization logic *when they are imported* in the
      // transpiled context -- so we may get a call to an export that is lowered without going
      // through `CallWasm` or `CallInterface`.
      //
      // A nested synchronous call can leave global metadata for a task
      // that has already exited. Treat it like a call with no current task.
      if (!taskMeta) {
        if (funcTypeIsAsync || (isAsync && !isManualAsync)) {
          throw new Error('p3 async wasm exports cannot use backwards compat auto-task init');
        }
        
        const { task: newTask, taskID: newTaskID, threadID: newThreadID } = createNewCurrentImplicitThread({
          componentIdx,
          isAsync,
          isManualAsync,
          callingWasmExport: false,
        });
        createdTask = newTask;
        
        // Since we're managing the task creation ourselves we must clear ourselves
        createdTask.registerOnResolveHandler(() => {
          _clearCurrentTask({
            taskID: task.id(),
            threadID: newThreadID,
            componentIdx: task.componentIdx(),
          });
        });
        
        _setGlobalCurrentThreadMeta({
          componentIdx,
          taskID: newTaskID,
          threadID: newThreadID,
        });
        
        taskMeta = getCurrentTask(componentIdx, newTaskID);
      }
      if (!taskMeta) {
        throw new Error('invalid/missing async task meta');
      }
      
      const task = taskMeta.task;
      if (!task) { throw new Error('invalid/missing async task'); }
      
      const cstate = getOrCreateAsyncState(componentIdx);
      
      if (!task.mayBlock() && funcTypeIsAsync && !isAsync) {
        throw new Error("non async exports cannot synchronously call async functions");
      }
      
      // If there is an existing task, this should be part of a subtask
      const memory = getMemoryFn();
      // Canonical ABI lower appends result storage as a trailing
      // param when async lower has any flat result, or sync lower
      // has more than one flat result.
      const resultPtr = hasResultPointer ? params[params.length - 1] >>> 0 : undefined;
      const subtask = task.createSubtask({
        componentIdx,
        parentTask: task,
        fnName: importFn.fnName,
        isAsync,
        isManualAsync,
        callMetadata: {
          memoryIdx,
          memory,
          realloc: getReallocFn?.(),
          getReallocFn,
          resultPtr,
          lowers: resultLowerFns,
          funcTypeIsAsync,
          stringEncoding,
        }
      });
      task.setReturnMemoryIdx(memoryIdx);
      task.setReturnMemory(getMemoryFn());
      
      subtask.onStart();
      
      // If dealing with a sync lowered sync function, we can directly return results
      //
      // TODO(breaking): remove once we get rid of manual async import specification,
      // as func types cannot be detected in that case only (and we don't need that w/ p3)
      if (!isManualAsync && !isAsync && !funcTypeIsAsync) {
        if (createdTask) { createdTask.enterSync(); }
        
        const res = importFn(...params);
        
        // TODO(breaking): remove once we get rid of manual async import specification,
        // as func types cannot be detected in that case only (and we don't need that w/ p3)
        if (!funcTypeIsAsync && !subtask.isReturned()) {
          throw new Error('post-execution subtasks must either be async or returned');
        }
        
        const syncRes = subtask.getResult();
        if (createdTask) {
          createdTask.resolve([syncRes]);
          createdTask.exit();
        }
        
        return syncRes;
      }
      
      // Sync-lowered async functions requires async behavior because the callee *can* block,
      // but this call must *act* synchronously and return immediately with the result
      // (i.e. not returning until the work is done)
      //
      // TODO(breaking): remove checking for manual async specification here, once we can go p3-only
      //
      if (!isManualAsync && !isAsync && funcTypeIsAsync) {
        const { promise, resolve, reject } = promiseWithResolvers();
        queueMicrotask(async () => {
          try {
            await importFn(...params);
            if (!subtask.isResolved()) {
              await task.suspendUntil({ readyFn: () => subtask.isResolved() });
            }
            resolve(subtask.getResult());
          } catch (err) {
            reject(err);
          }
        });
        return promise;
      }
      
      // NOTE: at this point we know that we are working with an async lowered import
      
      const subtaskState = subtask.getStateNumber();
      if (subtaskState < 0 || subtaskState >= 2**4) {
        throw new Error('invalid subtask state, out of valid range');
      }
      
      subtask.setOnProgressFn(() => {
        subtask.setPendingEvent(() => {
          if (subtask.isResolved()) { subtask.deliverResolve(); }
          const event = {
            code: ASYNC_EVENT_CODE.SUBTASK,
            payload0: subtask.waitableRep(),
            payload1: subtask.getStateNumber(),
          }
          return event;
        });
      });
      
      // This is a hack to maintain backwards compatibility with
      // manually-specified async imports, used in wasm exports that are
      // not actually async (but are specified as so).
      //
      // This is not normal p3 sync behavior but instead anticipating that
      // the caller that is doing manual async will be given the *actual* result,
      // or a promise that resolves to it.
      //
      // TODO(breaking): remove once manually specified async is removed
      //
      // There are a few cases:
      // 1. sync function with async types (e.g. `f: func() -> stream<u32>`)
      // 2. async function with async types (e.g. `f: async func() -> stream<u32>`)
      // 3. async function with sync types (e.g. `f: async func() -> list<u32>`)
      // 4. sync function with non-async types (e.g. `f: func() -> list<u32>`)
      //
      // This hack *only* applies to 4 -- the case where an async JS host function
      // is supplied to a Wasm export which does *not* need to do any async abi
      // lifting/lowering (async ABI did not exist when JSPI integratiton was
      // initially merged to enable asynchronously returning values from the host)
      //
      // The host is called now rather than in a microtask, so that a host which
      // answers synchronously is answered synchronously: a task that cannot block
      // (e.g. a resource destructor) traps on a promise.
      if (!isAsync && !funcTypeIsAsync && isManualAsync) {
        _debugLog('[_lowerImportBackwardsCompat()] calling lowered import', { importFn, params });
        if (createdTask) { createdTask.enterSync(); }
        try {
          const res = importFn(...params);
          const isPromise = res !== null &&
          (typeof res === 'object' || typeof res === 'function') &&
          typeof res.then === 'function';
          // Without a current task the call cannot block, and its caller
          // traps on a promise, so a task created for it ends now.
          if (createdTask) { createdTask.resolve([isPromise ? undefined : res]); }
          if (!isPromise) { return subtask.getResult(); }
          return Promise.resolve(res).then(() => subtask.getResult());
        } catch (err) {
          if (createdTask) { createdTask.reject(err); }
          throw err;
        } finally {
          // Resolution delivers the result; exit retires the implicit
          // thread and removes the task from the component's registry.
          if (createdTask) { createdTask.exit(); }
        }
      }
      
      queueMicrotask(async () => {
        try {
          _debugLog('[_lowerImportBackwardsCompat()] calling lowered import', { importFn, params });
          if (createdTask) { await createdTask.enter(); }
          
          const asyncRes = await importFn(...params);
          if (createdTask) { createdTask.resolve([asyncRes]); }
        } catch (err) {
          _debugLog("[_lowerImportBackwardsCompat()] import fn error:", err);
          task.setErrored(err);
          task.reject(err);
        }
      });
      
      _debugLog('[_lowerImportBackwardsCompat()] async-lowered import return', {
        fnName: importFn.fnName,
        componentIdx,
        subtaskID: subtask.id(),
        waitableRep: subtask.waitableRep(),
        subtaskState,
        packedResult: Number(subtask.waitableRep()) << 4 | subtaskState,
      });
      
      return Number(subtask.ensureHandle()) << 4 | subtaskState;
    }
    
    const CURRENT_TASK_MAY_BLOCK= typeof WebAssembly !== 'undefined' ? new WebAssembly.Global({ value: 'i32', mutable: true }, 0) : false;
    
    
    function _decodeUtf8(decoder, input) {
      try { return decoder.decode(input); } catch (error) {
        if (!(error instanceof TypeError)) { throw error; }
        let bytes;
        try {
          bytes = ArrayBuffer.isView(input)
          ? new Uint8Array(input.buffer, input.byteOffset, input.byteLength)
          : new Uint8Array(input);
        } catch { throw error; }
        // Preserve provider errors for valid input. Fatal codecs
        // do not distinguish malformed data from a truncated prefix.
        for (let i = 0; i < bytes.length; i++) {
          const lead = bytes[i];
          if (lead < 0x80) { continue; }
          const count = lead >= 0xc2 && lead <= 0xdf ? 1
          : lead >= 0xe0 && lead <= 0xef ? 2
          : lead >= 0xf0 && lead <= 0xf4 ? 3 : -1;
          if (count < 0) { throw new WebAssemblyRuntimeError('invalid utf-8'); }
          for (let j = 1; j <= count; j++) {
            if (i + j >= bytes.length) { throw new WebAssemblyRuntimeError('incomplete utf-8 byte sequence'); }
            const byte = bytes[i + j];
            if (byte < 0x80 || byte > 0xbf || (j === 1 && (
            (lead === 0xe0 && byte < 0xa0) || (lead === 0xed && byte > 0x9f) ||
            (lead === 0xf0 && byte < 0x90) || (lead === 0xf4 && byte > 0x8f)
            ))) { throw new WebAssemblyRuntimeError('invalid utf-8'); }
          }
          i += count;
        }
        throw error;
      }
    }
    
    
    function _liftFlatU8(ctx) {
      _debugLog('[_liftFlatU8()] args', { ctx });
      let val;
      
      if (ctx.useDirectParams) {
        if (ctx.params.length === 0) { throw new Error('expected at least a single i32 argument'); }
        val = ctx.params[0] & 0xff;
        ctx.params = ctx.params.slice(1);
        return [val, ctx];
      }
      
      if (ctx.storageLen !== undefined && ctx.storageLen < 1) {
        throw new Error(`insufficient storage ([${ctx.storageLen}] bytes) for lift (u8 requires 1 byte)`);
      }
      
      val = new DataView(ctx.memory.buffer).getUint8(ctx.storagePtr, true);
      
      ctx.storagePtr += 1;
      if (ctx.storageLen !== undefined) { ctx.storageLen -= 1; }
      
      return [val, ctx];
    }
    
    
    function _liftFlatU16(ctx) {
      _debugLog('[_liftFlatU16()] args', { ctx });
      let val;
      
      if (ctx.useDirectParams) {
        if (ctx.params.length === 0) { throw new Error('expected at least a single i32 argument'); }
        val = ctx.params[0] & 0xffff;
        ctx.params = ctx.params.slice(1);
        return [val, ctx];
      }
      
      if (ctx.storageLen !== undefined && ctx.storageLen < 2) {
        throw new Error(`insufficient storage ([${ctx.storageLen}] bytes) for lift (u16 requires 2 bytes)`);
      }
      
      val = new DataView(ctx.memory.buffer).getUint16(ctx.storagePtr, true);
      
      ctx.storagePtr += 2;
      if (ctx.storageLen !== undefined) { ctx.storageLen -= 2; }
      
      const rem = ctx.storagePtr % 2;
      if (rem !== 0) { ctx.storagePtr += (2 - rem); }
      
      return [val, ctx];
    }
    
    
    function _liftFlatU32(ctx) {
      _debugLog('[_liftFlatU32()] args', { ctx });
      let val;
      
      if (ctx.useDirectParams) {
        if (ctx.params.length === 0) { throw new Error('expected at least a single i34 argument'); }
        // core i32 values arrive as signed numbers
        val = ctx.params[0] >>> 0;
        ctx.params = ctx.params.slice(1);
        return [val, ctx];
      }
      
      if (ctx.storageLen !== undefined && ctx.storageLen < 4) {
        throw new Error(`insufficient storage ([${ctx.storageLen}] bytes) for lift (u32 requires 4 bytes)`);
      }
      val = new DataView(ctx.memory.buffer).getUint32(ctx.storagePtr, true);
      ctx.storagePtr += 4;
      if (ctx.storageLen !== undefined) { ctx.storageLen -= 4; }
      
      return [val, ctx];
    }
    
    
    function _liftFlatU64(ctx) {
      _debugLog('[_liftFlatU64()] args', { ctx });
      let val;
      
      if (ctx.useDirectParams) {
        if (ctx.params.length === 0) { throw new Error('expected at least one single i64 argument'); }
        if (typeof ctx.params[0] !== 'bigint') { throw new Error('expected bigint'); }
        // core i64 values arrive as signed BigInts
        val = BigInt.asUintN(64, ctx.params[0]);
        ctx.params = ctx.params.slice(1);
        return [val, ctx];
      }
      
      if (ctx.storageLen !== undefined && ctx.storageLen < 8) {
        throw new Error(`insufficient storage ([${ctx.storageLen}] bytes) for lift (u64 requires 8 bytes)`);
      }
      
      val = new DataView(ctx.memory.buffer).getBigUint64(ctx.storagePtr, true);
      ctx.storagePtr += 8;
      if (ctx.storageLen !== undefined) { ctx.storageLen -= 8; }
      
      return [val, ctx];
    }
    
    
    function _liftFlatStringUTF8(ctx) {
      _debugLog('[_liftFlatStringUTF8()] args', { ctx });
      let val;
      
      if (ctx.useDirectParams) {
        if (ctx.params.length < 2) { throw new Error('expected at least two u32 arguments'); }
        let offset = ctx.params[0];
        if (typeof offset === 'bigint') { offset = Number(offset); } else { offset >>>= 0; }
        if (!Number.isSafeInteger(offset)) { throw new Error('invalid offset'); }
        const len = ctx.params[1];
        if (!Number.isSafeInteger(len)) {  throw new Error('invalid len'); }
        if (offset % 1 !== 0) { throw new WebAssemblyRuntimeError('wasm trap: unaligned pointer'); }
        if (offset > ctx.memory.buffer.byteLength || len < 0 || len > Math.floor((ctx.memory.buffer.byteLength - offset) / 1)) {
          throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
        }
        val = _decodeUtf8(TEXT_DECODER_UTF8, new DataView(ctx.memory.buffer, offset, len));
        ctx.params = ctx.params.slice(2);
        return [val, ctx];
      }
      
      const rem = ctx.storagePtr % 4;
      if (rem !== 0) { ctx.storagePtr += (4 - rem); }
      
      const dv = new DataView(ctx.memory.buffer);
      const start = dv.getUint32(ctx.storagePtr, true);
      const codeUnits = dv.getUint32(ctx.storagePtr + 4, true);
      
      if (start % 1 !== 0) { throw new WebAssemblyRuntimeError('wasm trap: unaligned pointer'); }
      if (start > ctx.memory.buffer.byteLength || codeUnits > Math.floor((ctx.memory.buffer.byteLength - start) / 1)) {
        throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
      }
      val = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(ctx.memory.buffer, start, codeUnits));
      
      ctx.storagePtr += 8;
      if (ctx.storageLen !== undefined) { ctx.storageLen -= 8; }
      
      return [val, ctx];
    }
    
    function _liftFlatStringUTF16(ctx) {
      _debugLog('[_liftFlatStringUTF16()] args', { ctx });
      let val;
      
      if (ctx.useDirectParams) {
        if (ctx.params.length < 2) { throw new Error('expected at least two u32 arguments'); }
        let offset = ctx.params[0];
        if (typeof offset === 'bigint') { offset = Number(offset); } else { offset >>>= 0; }
        if (!Number.isSafeInteger(offset)) {  throw new Error('invalid offset'); }
        const len = ctx.params[1];
        if (!Number.isSafeInteger(len)) {  throw new Error('invalid len'); }
        if (offset % 2 !== 0) { throw new WebAssemblyRuntimeError('wasm trap: unaligned pointer'); }
        if (offset > ctx.memory.buffer.byteLength || len < 0 || len > Math.floor((ctx.memory.buffer.byteLength - offset) / 2)) {
          throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
        }
        val = utf16Decoder.decode(new DataView(ctx.memory.buffer, offset, len * 2));
        ctx.params = ctx.params.slice(2);
        return [val, ctx];
      }
      
      const rem = ctx.storagePtr % 4;
      if (rem !== 0) { ctx.storagePtr += (4 - rem); }
      
      const dv = new DataView(ctx.memory.buffer);
      const start = dv.getUint32(ctx.storagePtr, true);
      const codeUnits = dv.getUint32(ctx.storagePtr + 4, true);
      
      if (start % 2 !== 0) { throw new WebAssemblyRuntimeError('wasm trap: unaligned pointer'); }
      if (start > ctx.memory.buffer.byteLength || codeUnits > Math.floor((ctx.memory.buffer.byteLength - start) / 2)) {
        throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
      }
      val = utf16Decoder.decode(new DataView(ctx.memory.buffer, start, codeUnits * 2));
      
      ctx.storagePtr += 8;
      if (ctx.storageLen !== undefined) { ctx.storageLen -= 8; }
      
      return [val, ctx];
    }
    
    function _liftFlatStringAny(ctx) {
      switch (ctx.stringEncoding) {
        case 'utf8':
        return _liftFlatStringUTF8(ctx);
        case 'utf16':
        return _liftFlatStringUTF16(ctx);
        case 'compact-utf16': {
          const [ptr, ptrCtx] = _liftFlatU32(ctx);
          const [len, newCtx] = _liftFlatU32(ptrCtx);
          return [_compactUtf16Decode(ctx.memory, ptr, len), newCtx];
        }
        default:
        throw new Error(`missing/unrecognized/unsupported string encoding [${ctx.stringEncoding}]`);
      }
    }
    
    const _liftFlatVariantScratch = new DataView(new ArrayBuffer(8));
    
    function _liftFlatVariant(meta) {
      const {
        caseMetas,
        variantSize32,
        variantAlign32,
        variantPayloadOffset32,
        variantFlatCount,
        variantPayloadFlatTypes,
        isEnum,
      } = meta;
      
      return function _liftFlatVariantInner(ctx) {
        _debugLog('[_liftFlatVariant()] args', { ctx });
        const origUseParams = ctx.useDirectParams;
        
        let caseIdx;
        let liftRes;
        const originalPtr = ctx.storagePtr;
        const numCases =  caseMetas.length;
        if (caseMetas.length < 256) {
          liftRes = _liftFlatU8(ctx);
        } else if (numCases >= 256 && numCases < 65536) {
          liftRes = _liftFlatU16(ctx);
        } else if (numCases >= 65536 && numCases < 4_294_967_296) {
          liftRes = _liftFlatU32(ctx);
        } else {
          throw new Error(`unsupported number of variant cases [${numCases}]`);
        }
        caseIdx = liftRes[0];
        ctx = liftRes[1];
        
        const [
        tag,
        liftFn,
        caseSize32,
        caseAlign32,
        caseFlatCount,
        caseFlatTypes,
        ] = caseMetas[caseIdx];
        
        if (variantPayloadOffset32 === undefined) {
          throw new Error('unexpectedly missing payload offset');
        }
        
        if (originalPtr !== undefined) {
          ctx.storagePtr = originalPtr + variantPayloadOffset32;
        }
        
        let val;
        if (liftFn === null) {
          val = { tag };
          // NOTE: here we need to move past the entire object in memory
          // despite moving to the payload which we now know is missing/unnecessary
          if (originalPtr !== undefined) {
            ctx.storagePtr = originalPtr + variantSize32;
          }
        } else {
          // When lifting from direct params, the payload arrives as the
          // *join* of all case flat representations: each slot whose
          // joined core type differs from the selected case's core type
          // must be reinterpreted before the payload lift
          // (see CanonicalABI `lift_flat_variant`)
          if (ctx.useDirectParams) {
            if (!variantPayloadFlatTypes || !caseFlatTypes) {
              throw new Error('missing variant flat type metadata during direct-param lift');
            }
            const scratch = _liftFlatVariantScratch;
            for (let i = 0; i < caseFlatTypes.length; i++) {
              const have = variantPayloadFlatTypes[i];
              const want = caseFlatTypes[i];
              if (have === want) { continue; }
              const val = ctx.params[i];
              if (have === 'i64' && want === 'i32') {
                ctx.params[i] = Number(BigInt.asIntN(32, val));
              } else if (have === 'i64' && want === 'f32') {
                scratch.setInt32(0, Number(BigInt.asIntN(32, val)), true);
                ctx.params[i] = scratch.getFloat32(0, true);
              } else if (have === 'i64' && want === 'f64') {
                scratch.setBigInt64(0, val, true);
                ctx.params[i] = scratch.getFloat64(0, true);
              } else if (have === 'i32' && want === 'f32') {
                scratch.setInt32(0, val, true);
                ctx.params[i] = scratch.getFloat32(0, true);
              } else {
                throw new Error(`invalid variant payload coercion [${have}] -> [${want}]`);
              }
            }
          }
          
          const [newVal, newCtx] = liftFn(ctx);
          val = { tag, val: newVal };
          ctx = newCtx;
        }
        
        if (origUseParams) {
          if (variantFlatCount === undefined || variantFlatCount === null) {
            _debugLog('[_liftFlatVariant()] variant with unknown flat count', { ctx, meta });
            throw new Error('cannot lift variant with unknown flat count');
          }
          if (caseFlatCount === undefined || caseFlatCount === null) {
            _debugLog('[_liftFlatVariant()] case with unknown flat count', { ctx, meta, case: meta.caseMetas[caseIdx] });
            throw new Error('cannot lift case with unknown flat count');
          }
          // NOTE: enums can be tightly packed and do not have a descriminant
          const remainingPayloadParams = variantFlatCount - caseFlatCount - (isEnum ? 0 : 1);
          if (remainingPayloadParams < 0) {
            throw new Error(`invalid variant flat count metadata`);
          }
          if (ctx.params.length < remainingPayloadParams) {
            throw new Error(`expected at least [${remainingPayloadParams}] remaining variant payload params, but got [${ctx.params.length}]`);
          }
          ctx.params = ctx.params.slice(remainingPayloadParams);
        }
        
        if (ctx.storagePtr !== undefined) {
          const rem = ctx.storagePtr % variantAlign32;
          if (rem !== 0) { ctx.storagePtr += variantAlign32 - rem; }
        }
        
        return [val, ctx];
      }
    }
    
    function _liftFlatList(meta) {
      const { elemLiftFn, elemSize32, elemAlign32, knownLen, typedArray } = meta;
      
      const listValue =
      typedArray === undefined
      ? values => values
      : values => new typedArray(values);
      
      const readValuesAndReset = (ctx, originalPtr, originalLen, dataPtr, len) => {
        if (
        dataPtr < 0 || len < 0 ||
        (elemSize32 !== 0 && len > Math.floor(((1 << 28) - 1) / elemSize32)) ||
        dataPtr > ctx.memory.buffer.byteLength ||
        (elemSize32 !== 0 && len > Math.floor((ctx.memory.buffer.byteLength - dataPtr) / elemSize32))
        ) {
          throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
        }
        if (dataPtr % elemAlign32 !== 0) {
          throw new TypeError(`list pointer [${dataPtr}] is not aligned to ${elemAlign32}`);
        }
        ctx.storagePtr = dataPtr;
        let val;
        if (typedArray !== undefined && (isLE || elemSize32 === 1)) {
          // A list of numbers is its elements' bytes as they are in memory.
          // Slicing a view copies short lists faster than slicing the buffer,
          // and the copy is unshared even when the memory is shared.
          ctx.storagePtr = dataPtr + len * elemSize32;
          val = new typedArray(ctx.memory.buffer, dataPtr, len).slice();
        } else {
          val = [];
          for (var i = 0; i < len; i++) {
            const elemPtr = dataPtr + i * elemSize32;
            ctx.storagePtr = elemPtr;
            const [res, nextCtx] = elemLiftFn(ctx);
            val.push(res);
            ctx = nextCtx;
            
            ctx.storagePtr = Math.max(ctx.storagePtr, elemPtr + elemSize32);
          }
          val = listValue(val);
        }
        if (originalPtr !== null) { ctx.storagePtr = originalPtr; }
        if (originalLen !== null) { ctx.storageLen = originalLen; }
        return [val, ctx];
      };
      
      return function _liftFlatListInner(ctx) {
        _debugLog('[_liftFlatList()] args', { ctx });
        
        let liftResults;
        if (knownLen !== undefined) { // list with known length
        if (ctx.useDirectParams) {
          _debugLog('memory unexpectedly missing while lifting unknown length list', { ctx });
          liftResults = [listValue(ctx.params.slice(0, knownLen)), ctx];
          ctx.params = ctx.params.slice(knownLen);
        } else { // indirect params
        if (ctx.memory === null) {
          _debugLog('memory unexpectedly missing while lifting known length list', { knownLen, ctx });
          throw new Error(`memory missing while lifting known length (${knownLen}) list`);
        }
        
        const originalLen = ctx.storageLen;
        const originalPtr = ctx.storagePtr;
        
        ctx.storageLen = knownLen * elemSize32;
        liftResults = readValuesAndReset(ctx, null, originalLen, ctx.storagePtr, knownLen);
      }
      
    } else { // unknown length list
    
    if (ctx.useDirectParams) {
      // unknown length list ptr w/ direct params
      const dataPtr = ctx.params[0] >>> 0;
      const len = ctx.params[1];
      ctx.params = ctx.params.slice(2);
      
      ctx.useDirectParams = false;
      const originalPtr = ctx.storagePtr;
      const originalLen = ctx.storageLen;
      ctx.storageLen = len * elemSize32;
      
      liftResults = readValuesAndReset(ctx, originalPtr, originalLen, dataPtr, len);
      
      ctx.useDirectParams = true;
    } else {
      // unknown length list ptr w/ in-memory params
      const originalLen = ctx.storageLen;
      ctx.storageLen = 8;
      
      const dataPtrLiftRes = _liftFlatU32(ctx);
      const dataPtr = dataPtrLiftRes[0];
      ctx = dataPtrLiftRes[1];
      
      const lenLiftRes = _liftFlatU32(ctx);
      const len = lenLiftRes[0];
      ctx = lenLiftRes[1];
      
      const originalPtr = ctx.storagePtr;
      ctx.storagePtr = dataPtr;
      
      ctx.storageLen = len * elemSize32;
      liftResults = readValuesAndReset(ctx, originalPtr, originalLen, dataPtr, len);
    }
  }
  
  return liftResults;
}
}

function _liftFlatFlags(meta) {
  const { names, size32, align32, intSizeBytes } = meta;
  
  return function _liftFlatFlagsInner(ctx) {
    _debugLog('[_liftFlatFlags()] args', { ctx });
    
    let val = {};
    
    let liftRes;
    let align;
    switch (intSizeBytes) {
      case 1:
      liftRes = _liftFlatU8(ctx);
      break;
      case 2:
      liftRes = _liftFlatU16(ctx);
      break;
      case 4:
      liftRes = _liftFlatU32(ctx);
      break;
      default:
      throw new Error('invalid flags size');
    }
    let bits = liftRes[0];
    ctx = liftRes[1];
    
    
    for (const name of names) {
      val[name] = (bits & 1) === 1;
      bits >>>= 1;
    }
    
    
    const rem = ctx.storagePtr % align32;
    if (rem !== 0) { ctx.storagePtr += align32 - rem; }
    
    return [val, ctx];
  }
}

function _liftFlatResult(meta) {
  const f = _liftFlatVariant(meta);
  return function _liftFlatResultInner(ctx) {
    _debugLog('[_liftFlatResult()] args', { ctx });
    const res = f(ctx);
    if (!('val' in res[0])) { res[0].val = undefined; }
    return res;
  }
}

function _liftFlatBorrow(componentTableIdx, size, memory, vals, storagePtr, storageLen) {
  _debugLog('[_liftFlatBorrow()] args', { size, memory, vals, storagePtr, storageLen });
  throw new Error('flat lift for borrowed resources is not supported!');
}


function _lowerFlatU8(ctx) {
  _debugLog('[_lowerFlatU8()] args', ctx);
  
  if (ctx.vals.length !== 1) {
    throw new Error(`unexpected number [${ctx.vals.length}] of vals (expected 1)`);
  }
  
  
  
  if (!ctx.memory) { throw new Error("missing memory for lower"); }
  new DataView(ctx.memory.buffer).setUint8(ctx.storagePtr, ctx.vals[0]);
  
  ctx.storagePtr += 1;
}

function _lowerFlatU16(ctx) {
  _debugLog('[_lowerFlatU16()] args', { ctx });
  
  if (!ctx.memory) { throw new Error("missing memory for lower"); }
  if (ctx.vals.length !== 1) {
    throw new Error(`unexpected number [${ctx.vals.length}] of vals (expected 1)`);
  }
  
  const rem = ctx.storagePtr % 2;
  if (rem !== 0) { ctx.storagePtr += (2 - rem); }
  
  
  new DataView(ctx.memory.buffer).setUint16(ctx.storagePtr, ctx.vals[0], true);
  
  ctx.storagePtr += 2;
}

function _lowerFlatU32(ctx) {
  _debugLog('[_lowerFlatU32()] args', { ctx });
  
  if (ctx.vals.length !== 1) {
    throw new Error(`expected single value to lower, got [${ctx.vals.length}]`);
  }
  
  const rem = ctx.storagePtr % 4;
  if (rem !== 0) { ctx.storagePtr += (4 - rem); }
  
  
  new DataView(ctx.memory.buffer).setUint32(ctx.storagePtr, ctx.vals[0], true);
  
  ctx.storagePtr += 4;
}

function _lowerFlatU64(ctx) {
  _debugLog('[_lowerFlatU64()] args', { ctx });
  
  if (ctx.vals.length !== 1) { throw new Error('unexpected number of vals'); }
  
  const rem = ctx.storagePtr % 8;
  if (rem !== 0) { ctx.storagePtr += (8 - rem); }
  
  
  new DataView(ctx.memory.buffer).setBigUint64(ctx.storagePtr, ctx.vals[0], true);
  
  ctx.storagePtr += 8;
}

function _lowerFlatStringUTF8(ctx) {
  _debugLog('[_lowerFlatStringUTF8()] args', ctx);
  if (!ctx.realloc) { throw new Error('missing realloc during flat string lower'); }
  
  const { ptr, len } = _utf8AllocateAndEncode(ctx.vals[0], ctx.realloc, ctx.memory);
  
  const view = new DataView(ctx.memory.buffer);
  view.setUint32(ctx.storagePtr, ptr, true);
  view.setUint32(ctx.storagePtr + 4, len, true);
  
  ctx.storagePtr += 8;
}

function _lowerFlatStringUTF16(ctx) {
  _debugLog('[_lowerFlatStringUTF16()] args', { ctx });
  if (!ctx.realloc) { throw new Error('missing realloc during flat string lower'); }
  
  const { ptr, len } = _utf16AllocateAndEncode(ctx.vals[0], ctx.realloc, ctx.memory);
  
  const view = new DataView(ctx.memory.buffer);
  view.setUint32(ctx.storagePtr, ptr, true);
  view.setUint32(ctx.storagePtr + 4, len, true);
  
  ctx.storagePtr += 8;
}

function _lowerFlatStringAny(ctx) {
  switch (ctx.stringEncoding) {
    case 'utf8':
    return _lowerFlatStringUTF8(ctx);
    case 'utf16':
    return _lowerFlatStringUTF16(ctx);
    case 'compact-utf16': {
      if (!ctx.realloc) { throw new Error('missing realloc during flat string lower'); }
      const { ptr, len } = _compactUtf16AllocateAndEncode(ctx.vals[0], ctx.realloc, ctx.memory);
      const view = new DataView(ctx.memory.buffer);
      view.setUint32(ctx.storagePtr, ptr, true);
      view.setUint32(ctx.storagePtr + 4, len, true);
      ctx.storagePtr += 8;
      return;
    }
    default:
    throw new Error(`missing/unrecognized/unsupported string encoding [${ctx.stringEncoding}]`);
  }
}

function _lowerFlatRecord(meta) {
  const { fieldMetas, size32: recordSize32, align32: recordAlign32 } = meta;
  return function _lowerFlatRecordInner(ctx) {
    _debugLog('[_lowerFlatRecord()] args', { ctx });
    
    const originalPtr = ctx.storagePtr;
    const r = ctx.vals[0];
    for (const [tag, lowerFn, size32, align32 ] of fieldMetas) {
      const rem = ctx.storagePtr % align32;
      if (rem !== 0) { ctx.storagePtr += align32 - rem; }
      
      const fieldPtr = ctx.storagePtr;
      ctx.vals = [r[tag]];
      lowerFn(ctx);
      
      ctx.storagePtr = Math.max(ctx.storagePtr, fieldPtr + size32);
    }
    
    ctx.storagePtr = Math.max(ctx.storagePtr, originalPtr + recordSize32);
    
    const rem = ctx.storagePtr % recordAlign32;
    if (rem !== 0) {
      ctx.storagePtr += recordAlign32 - rem;
    }
  }
}

function _lowerFlatVariant(meta) {
  const { variantSize32, variantAlign32, variantPayloadOffset32, caseMetas } = meta;
  
  const caseLookup = Object.create(null);
  for (const [idx, meta] of caseMetas.entries()) {
    let tag = meta[0];
    caseLookup[tag] = { discriminant: idx, meta };
  }
  
  return function _lowerFlatVariantInner(ctx) {
    _debugLog('[_lowerFlatVariant()] args', { ctx });
    
    const { tag, val } = ctx.vals[0];
    const variantCase = caseLookup[tag];
    if (!variantCase) {
      throw new Error(`missing tag [${tag}] (valid tags: ${Object.keys(caseLookup)})`);
    }
    
    const [ _tag, lowerFn, caseSize32, caseAlign32, caseFlatCount ] = variantCase.meta;
    
    const originalPtr = ctx.storagePtr;
    ctx.vals = [variantCase.discriminant];
    let discLowerRes;
    if (caseMetas.length < 256) {
      discLowerRes = _lowerFlatU8(ctx);
    } else if (caseMetas.length >= 256 && caseMetas.length < 65536) {
      discLowerRes = _lowerFlatU16(ctx);
    } else if (caseMetas.length >= 65536 && caseMetas.length < 4_294_967_296) {
      discLowerRes = _lowerFlatU32(ctx);
    } else {
      throw new Error(`unsupported number of cases [${caseMetas.length}]`);
    }
    
    const payloadOffsetPtr = originalPtr + variantPayloadOffset32;
    ctx.storagePtr = payloadOffsetPtr;
    ctx.vals = [val];
    if (lowerFn) { lowerFn(ctx); }
    
    ctx.storagePtr = Math.max(ctx.storagePtr, originalPtr + variantSize32);
    
    const rem = ctx.storagePtr % variantAlign32;
    if (rem !== 0) { ctx.storagePtr += variantAlign32 - rem; }
  }
}

function _lowerFlatList(meta) {
  const {
    elemLowerFn,
    knownLen,
    size32,
    align32,
    elemSize32,
    elemAlign32,
    typedArray,
  } = meta;
  
  if (!elemLowerFn) { throw new TypeError("missing/invalid element lower fn for list"); }
  
  return function _lowerFlatListInner(ctx) {
    _debugLog('[_lowerFlatList()] args', { ctx });
    
    if (ctx.useDirectParams) {
      if (ctx.params.length < 2) { throw new Error('insufficient params left to lower list'); }
      const storagePtr = ctx.params[0] >>> 0;
      const elemCount = ctx.params[1];
      ctx.params = ctx.params.slice(2);
      
      const list = ctx.vals[0];
      if (!list) { throw new Error("missing direct param value"); }
      if (elemCount !== list.length) { throw new Error('list length does not match allocated storage'); }
      
      const lowerCtx = {
        storagePtr,
        memory: ctx.memory,
        stringEncoding: ctx.stringEncoding,
        componentIdx: ctx.componentIdx,
        realloc: ctx.realloc,
        lowerResource: ctx.lowerResource,
        vals: [],
      };
      for (let idx = 0; idx < list.length; idx++) {
        const elemPtr = storagePtr + idx * elemSize32;
        lowerCtx.storagePtr = elemPtr;
        lowerCtx.vals = list.slice(idx, idx+1);
        elemLowerFn(lowerCtx);
        lowerCtx.storagePtr = Math.max(lowerCtx.storagePtr, elemPtr + elemSize32);
      }
      ctx.storagePtr = lowerCtx.storagePtr;
      
      // TODO: implement parma-only known-length processing
      
      return;
    }
    
    // TODO(fix): is it possible to get a vals that are a addr and length here from
    // a component lower?
    
    const elems = ctx.vals[0];
    const totalSizeBytes = knownLen === undefined ? 8 : (size32 ?? elems.length * elemSize32);
    if (ctx.storageLen !== undefined && totalSizeBytes > ctx.storageLen) {
      throw new Error('not enough storage remaining for list flat lower');
    }
    
    if (knownLen === undefined) {
      // unknown length
      if (!ctx.realloc) { throw new Error('missing realloc during flat string lower'); }
      const dataPtr = ctx.realloc(0, 0, elemAlign32, elemSize32 * elems.length);
      
      ctx.vals[0] = dataPtr;
      _lowerFlatU32(ctx);
      
      ctx.vals[0] = elems.length;
      _lowerFlatU32(ctx);
      
      const origPtr = ctx.storagePtr;
      ctx.storagePtr = dataPtr;
      
      if (typedArray !== undefined && elems instanceof typedArray && (isLE || elemSize32 === 1)) {
        // Copy numeric elements together; a matching typed array only holds valid values.
        new Uint8Array(ctx.memory.buffer, dataPtr, elems.byteLength)
        .set(new Uint8Array(elems.buffer, elems.byteOffset, elems.byteLength));
      } else {
        for (const [idx, elem] of elems.entries()) {
          const elemPtr = dataPtr + idx * elemSize32;
          ctx.storagePtr = elemPtr;
          ctx.vals = [elem];
          elemLowerFn(ctx);
          ctx.storagePtr = Math.max(ctx.storagePtr, elemPtr + elemSize32);
        }
      }
      
      ctx.storagePtr = origPtr;
      
    } else {
      // known length
      
      if (elems.length !== knownLen) {
        throw new TypeError(`invalid list input of length [${elems.length}], must be length [${knownLen}]`);
      }
      
      const originalPtr = ctx.storagePtr;
      for (const [idx, elem] of elems.entries()) {
        const elemPtr = originalPtr + idx * elemSize32;
        ctx.storagePtr = elemPtr;
        ctx.vals = [elem];
        elemLowerFn(ctx);
        ctx.storagePtr = Math.max(ctx.storagePtr, elemPtr + elemSize32);
      }
    }
  }
}

function _lowerFlatTuple(meta) {
  const { elemLowerMetas, size32: tupleSize32, align32: tupleAlign32 } = meta;
  return function _lowerFlatTupleInner(ctx) {
    _debugLog('[_lowerFlatTuple()] args', { ctx });
    const originalPtr = ctx.storagePtr;
    const tuple = ctx.vals[0];
    for (const [idx, [ lowerFn, size32, align32 ]]  of elemLowerMetas.entries()) {
      const rem = ctx.storagePtr % align32;
      if (rem !== 0) { ctx.storagePtr += align32 - rem; }
      
      const elemPtr = ctx.storagePtr;
      ctx.vals = [tuple[idx]];
      lowerFn(ctx);
      ctx.storagePtr = Math.max(ctx.storagePtr, elemPtr + size32);
    }
    
    ctx.storagePtr = Math.max(ctx.storagePtr, originalPtr + tupleSize32);
    
    const rem = ctx.storagePtr % tupleAlign32;
    if (rem !== 0) {
      ctx.storagePtr += tupleAlign32 - rem;
    }
  }
}

function _lowerFlatFlags(meta) {
  const { names, size32, align32, intSizeBytes } = meta;
  
  return function _lowerFlatFlagsInner(ctx) {
    _debugLog('[_lowerFlatFlags()] args', { ctx });
    if (ctx.vals.length !== 1) { throw new Error('unexpected number of vals'); }
    
    
    const flagObj = ctx.vals[0];
    let flagValue = 0;
    if (typeof flagObj === 'object' && flagObj !== null) {
      for (const [idx, name] of names.entries()) {
        if (flagObj[name] === true) {
          flagValue |= 1 << idx;
        }
      }
    } else if (flagObj !== null && flagObj !== undefined) {
      throw new TypeError('only an object, undefined or null can be converted to flags');
    }
    
    
    const rem = ctx.storagePtr % align32;
    if (rem !== 0) { ctx.storagePtr += (align32 - rem); }
    
    const dv = new DataView(ctx.memory.buffer);
    if (intSizeBytes === 1) {
      dv.setUint8(ctx.storagePtr, flagValue);
    } else if (intSizeBytes === 2) {
      dv.setUint16(ctx.storagePtr, flagValue, true);
    } else if (intSizeBytes === 4) {
      dv.setUint32(ctx.storagePtr, flagValue, true);
    } else {
      throw new Error(`unrecognized flag size [${intSizeBytes} bytes]`);
    }
    
    ctx.storagePtr += intSizeBytes;
  }
}

function _lowerFlatEnum(meta) {
  const f = _lowerFlatVariant(meta);
  return function _lowerFlatEnumInner(ctx) {
    _debugLog('[_lowerFlatEnum()] args', { ctx });
    
    const v = ctx.vals[0];
    const isNotEnumObject = v === null || typeof v !== 'object'
    || Object.keys(v).length !== 2
    || !('tag' in v);
    if (isNotEnumObject) {
      ctx.vals[0] = { tag: v };
    }
    
    f(ctx);
  }
}

function _lowerFlatOption(meta) {
  const { payloadMaybeNull } = meta;
  const f = _lowerFlatVariant(meta);
  return function _lowerFlatOptionInner(ctx) {
    _debugLog('[_lowerFlatOption()] args', { ctx });
    
    const v = ctx.vals[0];
    if (v === null || v === undefined) {
      ctx.vals[0] = { tag: 'none' };
    } else if (payloadMaybeNull) {
      const isNotOptionObject = typeof v !== 'object'
      || Object.keys(v).length !== 2
      || !('tag' in v)
      || !(v.tag === 'some' || v.tag === 'none')
      || !('val' in v);
      if (isNotOptionObject) {
        ctx.vals[0] = { tag: 'some', val: v };
      }
    } else {
      ctx.vals[0] = { tag: 'some', val: v };
    }
    
    f(ctx);
  }
}

function _lowerFlatResult(meta) {
  const f = _lowerFlatVariant(meta);
  return function _lowerFlatResultInner(ctx) {
    _debugLog('[_lowerFlatResult()] args', { ctx });
    
    const v = ctx.vals[0];
    const isNotResultObject = v === null
    || typeof v !== 'object'
    || Object.keys(v).length !== 2
    || !('tag' in v)
    || !('ok' === v.tag || 'err' === v.tag)
    || !('val' in v);
    if (isNotResultObject) {
      ctx.vals[0] = { tag: 'ok', val: v };
    }
    
    f(ctx);
  };
}

function _lowerFlatOwn(meta) {
  const { lowerFn, componentIdx, tableIdx } = meta;
  
  return function _lowerFlatOwnInner(ctx) {
    _debugLog('[_lowerFlatOwn()] args', { ctx });
    const { createFn } = ctx;
    
    if (ctx.componentIdx !== componentIdx) {
      throw new Error(`component index mismatch (expected [${componentIdx}], lift called from [${ctx.componentIdx}])`);
    }
    
    const obj = ctx.vals[0];
    if (obj === undefined || obj === null) { throw new Error('missing resource'); }
    const handle = ctx.lowerResource
    ? ctx.lowerResource(obj, tableIdx)
    : lowerFn(obj);
    
    ctx.vals[0] = handle;
    _lowerFlatU32(ctx);
  };
}

const STREAMS = new RepTable({ target: 'global stream map' });

const FUTURES = new RepTable({ target: 'global future map' });

function _stopInstance() {
  if (STORE_TRAP.stopped) { return; }
  STORE_TRAP.stopped = true;
  const err = new WebAssemblyRuntimeError('component instance has been stopped');
  STORE_TRAP.error ??= err;
  clearTimeout(STORE_ASYNC_STATE.deadlockCheck);
  STORE_ASYNC_STATE.deadlockCheck = null;
  
  // Poison every component before releasing any continuation or
  // calling host cleanup, which can reenter the instance.
  for (const state of ASYNC_STATE.values()) { state.markTrapped(err); }
  for (const reject of STORE_TRAP.stopWaiters) { reject(err); }
  STORE_TRAP.stopWaiters.clear();
  const pending = [...ASYNC_TASKS_BY_COMPONENT_IDX.values()].flat().map(meta => meta.task);
  for (const task of pending) { task.stop(err); }
  for (const state of ASYNC_STATE.values()) { state.stop(); }
  
  // Both ends of every stream and future, whichever side either end is on.
  const errors = [];
  for (const channels of [STREAMS, FUTURES]) {
    // data() is part of both inline and external table contracts.
    for (let i = 2, data = channels.data(); i < data.length; i += 2) {
      const channel = data[i];
      if (channel === undefined || channel === RepTable.FREE) { continue; }
      // (what a host has lifted is only a view of one of these)
      try { channel.onInstanceStop?.(); } catch (e) { errors.push(e); }
    }
  }
  
  // A capture table also contains borrowed resources. Only live
  // owned handles belong to the guest; lifting an own back to the
  // host removes its capture. Shared tables/reps are deduplicated.
  const resources = new Set();
  for (const { handles, captures } of STORE_TRAP.resourceTables) {
    for (let i = 2; i < handles.length; i += 2) {
      if ((handles[i] & T_FLAG) !== 0 || !(handles[i + 1] >= T_OWN)) { continue; }
      const resource = captures.get(handles[i + 1] - T_OWN);
      if (resource !== undefined) { resources.add(resource); }
    }
  }
  for (const { captures } of STORE_TRAP.resourceTables) { captures.clear(); }
  STORE_TRAP.resourceTables.length = 0;
  for (const resource of resources) {
    // A guest holding it twice may have dropped the other handle.
    if (STORE_TRAP.disposed.has(resource)) { continue; }
    try { resource[symbolDispose]?.(); }
    catch (error) { errors.push(error); }
  }
  if (errors.length) { throw new AggregateError(errors, 'failed to dispose stopped instance resources'); }
}


function _whenIdle() {
  if (_isIdle()) { return Promise.resolve(); }
  return new Promise((resolve) => { STORE_ASYNC_STATE.idleWaiters.add(resolve); });
}

// `componentIdx` is the instance the operation is for, if known: the one
// whose threads its completion may make ready.
function _trackHostOperation(operation, componentIdx) {
  if (STORE_TRAP.stopped) { throw STORE_TRAP.error; }
  const result = operation();
  if (result === null ||
  (typeof result !== 'object' && typeof result !== 'function') ||
  typeof result.then !== 'function') {
    if (STORE_TRAP.stopped) { throw STORE_TRAP.error; }
    return result;
  }
  
  STORE_ASYNC_STATE.pendingHostOperations++;
  const owner = componentIdx ?? -1;
  // (allocated on first use, so a store without host work pays nothing for it)
  const byComponent = (STORE_ASYNC_STATE.hostOperationsByComponent ??= new Map());
  byComponent.set(owner, (byComponent.get(owner) ?? 0) + 1);
  let rejectStopped;
  const stopped = new Promise((_, reject) => { rejectStopped = reject; });
  STORE_TRAP.stopWaiters.add(rejectStopped);
  if (STORE_TRAP.stopped) { rejectStopped(STORE_TRAP.error); }
  const tracked = Promise.race([result, stopped]).finally(() => {
    STORE_TRAP.stopWaiters.delete(rejectStopped);
    STORE_ASYNC_STATE.pendingHostOperations--;
    const remaining = (byComponent.get(owner) ?? 0) - 1;
    if (remaining > 0) { byComponent.set(owner, remaining); } else { byComponent.delete(owner); }
    if (STORE_ASYNC_STATE.pendingHostOperations < 0) {
      throw new Error('negative pending host operation count');
    }
    for (const state of ASYNC_STATE.values()) { state.runTickLoop(); }
    _checkForDeadlock();
  });
  
  // Forward disposal to the host's value, so it is notified if a guest
  // discards the value (e.g. a future) produced from this operation
  for (const sym of [Symbol.asyncDispose, symbolDispose]) {
    if (typeof sym === 'symbol' && typeof result[sym] === 'function') {
      tracked[sym] = () => result[sym]();
    }
  }
  
  return tracked;
}

function _guardMayLeave(componentIdx, fn) {
  return function (...args) {
    _checkMayLeave(componentIdx);
    return fn.apply(this, args);
  };
}

function _guardTrap(componentIdx, fn, convertsRangeErrors = false) {
  return function (...args) {
    try {
      return fn.apply(this, args);
    } catch (err) {
      throw _recordTrap(componentIdx, err, convertsRangeErrors);
    }
  };
}

const isNode = typeof process !== 'undefined' && process.versions && process.versions.node;
let _fs;
async function fetchCompile (url) {
  if (isNode) {
    _fs = _fs || await import('node:fs/promises');
    return WebAssembly.compile(await _fs.readFile(url));
  }
  return fetch(url).then(WebAssembly.compileStreaming);
}

const symbolCabiDispose = Symbol.for('cabiDispose');

const symbolRscHandle = Symbol('handle');

const symbolRscRep = Symbol.for('cabiRep');

const HANDLE_TABLES= [];


class ComponentError extends Error {
  constructor (value) {
    const enumerable = typeof value !== 'string';
    super(enumerable ? `${String(value)} (see error.payload)` : value);
    Object.defineProperty(this, 'payload', { value, enumerable });
  }
}

const hasOwnProperty = Object.prototype.hasOwnProperty;

function getErrorPayload(e) {
  if (e && hasOwnProperty.call(e, 'payload')) return e.payload;
  if (e instanceof Error) throw e;
  return e;
}

function _suspendingImport(componentIdx, fn, syncOnly = false, switchesTask = false, convertsRangeErrors = true, callsHost = false) {
  return function (...args) {
    _checkMayLeave(componentIdx);
    const saved = CURRENT_TASK_META[componentIdx] ?? null;
    
    const savedThread = saved
    ? getCurrentThread(saved.componentIdx, saved.threadID, saved.taskID)
    : null;
    const mayBlock = savedThread
    ? (savedThread?.task.mayBlock() ?? (CURRENT_TASK_MAY_BLOCK.value !== 0))
    : false;
    if (!saved && !mayBlock && !callsHost) {
      throw new WebAssemblyRuntimeError('cannot block a synchronous task before returning');
    }
    
    if (syncOnly || !mayBlock) {
      let result;
      try {
        result = fn.apply(null, args);
      } catch (err) {
        CURRENT_TASK_META[componentIdx] = saved;
        if (!switchesTask) { CURRENT_TASK_META.current = saved; }
        // A trap is recorded before it propagates: nothing else in
        // the store may run after it, not even a queued call.
        throw _recordTrap(componentIdx, err, convertsRangeErrors);
      }
      
      CURRENT_TASK_META[componentIdx] = saved;
      if (!switchesTask) { CURRENT_TASK_META.current = saved; }
      
      if (result !== null &&
      (typeof result === 'object' || typeof result === 'function') &&
      typeof result.then === 'function') {
        // The helper may already have returned a rejected promise.
        // Mark it handled before replacing it with the canonical
        // synchronous-task trap.
        Promise.resolve(result).catch(() => {});
        throw new WebAssemblyRuntimeError('cannot block a synchronous task before returning');
      }
      return result;
    }
    
    // A built-in that traps before blocking traps the calling stack at
    // once, rather than suspending it with a rejected promise that lets
    // the caller of a not-yet-blocked callee carry on first.
    let started;
    try {
      started = fn.apply(null, args);
    } catch (err) {
      CURRENT_TASK_META[componentIdx] = saved;
      if (!switchesTask) { CURRENT_TASK_META.current = saved; }
      throw _recordTrap(componentIdx, err, convertsRangeErrors);
    }
    
    // A host import that returns a promise blocks the calling thread.
    const state = getOrCreateAsyncState(componentIdx);
    if (callsHost && started !== null && typeof started === 'object' && typeof started.then === 'function') {
      savedThread?.task.endInitialInvocationOnBlock();
    }
    // A result that is not a promise still suspends, as JSPI scheduling expects.
    const settled = (async () => started)();
    
    // The suspended stack resumes in a later job than the one which
    // settles the promise returned here. The registers must still name
    // this stack's task when it does, so stacks resume one at a time.
    let resolveResumption;
    let rejectResumption;
    const resumption = new Promise((resolve, reject) => {
      resolveResumption = resolve;
      rejectResumption = reject;
    });
    
    // Restore this stack's task and let the stack resume, once every
    // stack resumed before it has run. Were two stacks released in the
    // same turn, the second would restore its task before the first had
    // continued, and the first would run as the second's task.
    const resume = (deliver) => {
      const previous = CURRENT_TASK_META.resumed ?? Promise.resolve();
      CURRENT_TASK_META.resumed = previous.then(() => {
        CURRENT_TASK_META[componentIdx] = saved;
        if (!switchesTask) { CURRENT_TASK_META.current = saved; }
        try {
          resolveResumption(deliver());
        } catch (err) {
          rejectResumption(_recordTrap(componentIdx, err, convertsRangeErrors));
        }
        // The engine reacts to the promise before this does, so the stack
        // has run until it suspended again or returned by the time this
        // settles.
        return resumption.then(() => {}, () => {});
      });
    };
    
    // Resume once no sync call into another instance holds this
    // stack back.
    const release = (deliver) => {
      state.resumeWhenNotHeld(savedThread?.task, () => resume(deliver));
    };
    
    settled.then(
    (result) => release(() => {
      // The instance trapped while this stack was suspended: it
      // must not resume into guest code (Canonical ABI).
      state.throwIfInterrupted();
      return result;
    }),
    (err) => release(() => { throw err; }),
    );
    return resumption;
  };
}


if (!getCoreModule) getCoreModule = (name) => fetchCompile(new URL('./' + name, import.meta.url));
const module0 = getCoreModule('js-component-bindgen-component.core.wasm');
Promise.resolve(module0).catch(() => {});
const module1 = getCoreModule('js-component-bindgen-component.core2.wasm');
Promise.resolve(module1).catch(() => {});
const module2 = getCoreModule('js-component-bindgen-component.core3.wasm');
Promise.resolve(module2).catch(() => {});
const module3 = getCoreModule('js-component-bindgen-component.core4.wasm');
Promise.resolve(module3).catch(() => {});

const { getEnvironment } = imports["wasi:cli/environment"];

if (getEnvironment=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getEnvironment', was 'getEnvironment' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { exit } = imports["wasi:cli/exit"];

if (exit=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'exit', was 'exit' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getStderr } = imports["wasi:cli/stderr"];

if (getStderr=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getStderr', was 'getStderr' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getStdin } = imports["wasi:cli/stdin"];

if (getStdin=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getStdin', was 'getStdin' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getStdout } = imports["wasi:cli/stdout"];

if (getStdout=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getStdout', was 'getStdout' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { TerminalInput } = imports["wasi:cli/terminal-input"];

if (TerminalInput=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'TerminalInput', was 'TerminalInput' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { TerminalOutput } = imports["wasi:cli/terminal-output"];

if (TerminalOutput=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'TerminalOutput', was 'TerminalOutput' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getTerminalStderr } = imports["wasi:cli/terminal-stderr"];

if (getTerminalStderr=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getTerminalStderr', was 'getTerminalStderr' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getTerminalStdin } = imports["wasi:cli/terminal-stdin"];

if (getTerminalStdin=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getTerminalStdin', was 'getTerminalStdin' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getTerminalStdout } = imports["wasi:cli/terminal-stdout"];

if (getTerminalStdout=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getTerminalStdout', was 'getTerminalStdout' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getDirectories } = imports["wasi:filesystem/preopens"];

if (getDirectories=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getDirectories', was 'getDirectories' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { Descriptor, DirectoryEntryStream, filesystemErrorCode } = imports["wasi:filesystem/types"];

if (Descriptor=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'Descriptor', was 'Descriptor' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}


if (DirectoryEntryStream=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'DirectoryEntryStream', was 'DirectoryEntryStream' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}


if (filesystemErrorCode=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'filesystemErrorCode', was 'filesystemErrorCode' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { Error: Error$1 } = imports["wasi:io/error"];

if (Error$1=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'Error$1', was 'Error' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { InputStream, OutputStream } = imports["wasi:io/streams"];

if (InputStream=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'InputStream', was 'InputStream' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}


if (OutputStream=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'OutputStream', was 'OutputStream' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

const { getRandomBytes } = imports["wasi:random/random"];

if (getRandomBytes=== undefined) {
  const err = new Error("unexpectedly undefined instance import 'getRandomBytes', was 'getRandomBytes' available at instantiation?");
  console.error("ERROR:", err.toString());
  throw err;
}

let gen= (function* _initGenerator () {
  const instanceFlags0 = new WebAssembly.Global({ value: "i32", mutable: true }, 1);
  INSTANCE_FLAGS.set(0, instanceFlags0);
  let _jcoLowerFn0Value;
  function _jcoLowerFn0() { return _jcoLowerFn0Value || (_jcoLowerFn0Value = _lowerFlatOwn({
    componentIdx: 0,
    tableIdx: 1,
    lowerFn: 
    function lowerImportedOwnedHost_OutputStream(obj) {
      if (!(obj instanceof OutputStream)) {
        throw new TypeError('Resource error: Not a valid \"OutputStream\" resource.');
      }
      let handle = obj[symbolRscHandle];
      if (!handle) {
        const rep = (obj[symbolRscRep] ?? ++captureCnt1) >>> 0;
        captureTable1.set(rep, obj);
        handle = rscTableCreateOwn(handleTable1, rep);
      }
      return handle;
    }
    ,
  })); }
  let _jcoLowerFn4Value;
  function _jcoLowerFn4() { return _jcoLowerFn4Value || (_jcoLowerFn4Value = _lowerFlatEnum({
    caseMetas: [["access", null, 1, 1, 1],["would-block", null, 1, 1, 1],["already", null, 1, 1, 1],["bad-descriptor", null, 1, 1, 1],["busy", null, 1, 1, 1],["deadlock", null, 1, 1, 1],["quota", null, 1, 1, 1],["exist", null, 1, 1, 1],["file-too-large", null, 1, 1, 1],["illegal-byte-sequence", null, 1, 1, 1],["in-progress", null, 1, 1, 1],["interrupted", null, 1, 1, 1],["invalid", null, 1, 1, 1],["io", null, 1, 1, 1],["is-directory", null, 1, 1, 1],["loop", null, 1, 1, 1],["too-many-links", null, 1, 1, 1],["message-size", null, 1, 1, 1],["name-too-long", null, 1, 1, 1],["no-device", null, 1, 1, 1],["no-entry", null, 1, 1, 1],["no-lock", null, 1, 1, 1],["insufficient-memory", null, 1, 1, 1],["insufficient-space", null, 1, 1, 1],["not-directory", null, 1, 1, 1],["not-empty", null, 1, 1, 1],["not-recoverable", null, 1, 1, 1],["unsupported", null, 1, 1, 1],["no-tty", null, 1, 1, 1],["no-such-device", null, 1, 1, 1],["overflow", null, 1, 1, 1],["not-permitted", null, 1, 1, 1],["pipe", null, 1, 1, 1],["read-only", null, 1, 1, 1],["invalid-seek", null, 1, 1, 1],["text-file-busy", null, 1, 1, 1],["cross-device", null, 1, 1, 1],],
    variantSize32: 1,
    variantAlign32: 1,
    variantPayloadOffset32: 1,
    variantFlatCount: 1,
  })); }
  let _jcoLowerFn10Value;
  function _jcoLowerFn10() { return _jcoLowerFn10Value || (_jcoLowerFn10Value = _lowerFlatEnum({
    caseMetas: [["unknown", null, 1, 1, 1],["block-device", null, 1, 1, 1],["character-device", null, 1, 1, 1],["directory", null, 1, 1, 1],["fifo", null, 1, 1, 1],["symbolic-link", null, 1, 1, 1],["regular-file", null, 1, 1, 1],["socket", null, 1, 1, 1],],
    variantSize32: 1,
    variantAlign32: 1,
    variantPayloadOffset32: 1,
    variantFlatCount: 1,
  })); }
  let _jcoLowerFn22Value;
  function _jcoLowerFn22() { return _jcoLowerFn22Value || (_jcoLowerFn22Value = _lowerFlatOption({
    caseMetas: [
    [ 'none', null, 0, 0, 0 ],
    [ 'some', (_lowerFlatRecord({ fieldMetas: [['seconds', _lowerFlatU64, 8, 8 ],['nanoseconds', _lowerFlatU32, 4, 4 ],], size32: 16, align32: 8 })), 16, 8, 2],
    ],
    variantSize32: 24,
    variantAlign32: 8,
    variantPayloadOffset32: 8,
    variantFlatCount: 3,
    payloadMaybeNull: false,
  })); }
  let _jcoLowerFn32Value;
  function _jcoLowerFn32() { return _jcoLowerFn32Value || (_jcoLowerFn32Value = _lowerFlatVariant({
    caseMetas: [[ "last-operation-failed", (_lowerFlatOwn({
      componentIdx: 0,
      tableIdx: 0,
      lowerFn: 
      function lowerImportedOwnedHost_Error$1(obj) {
        if (!(obj instanceof Error$1)) {
          throw new TypeError('Resource error: Not a valid \"Error$1\" resource.');
        }
        let handle = obj[symbolRscHandle];
        if (!handle) {
          const rep = (obj[symbolRscRep] ?? ++captureCnt0) >>> 0;
          captureTable0.set(rep, obj);
          handle = rscTableCreateOwn(handleTable0, rep);
        }
        return handle;
      }
      ,
    })), 4, 4, 1 ],[ "closed", null, 0, 0, 0 ],],
    variantSize32: 8,
    variantAlign32: 4,
    variantPayloadOffset32: 4,
    variantFlatCount: 2,
  } )); }
  let exports0;
  let exports1;
  const handleTable1 = [T_FLAG, 0];
  handleTable1._createdReps = new Set();
  handleTable1._componentIdx = 0;
  handleTable1._resourceKind = 'host-defined resource';
  
  const captureTable1 = new Map();
  let captureCnt1= 0;
  
  STORE_TRAP.resourceTables.push({ handles: handleTable1, captures: captureTable1 });
  HANDLE_TABLES[1] = handleTable1;
  
  const _trampoline5 = function() {
    DEBUG: _debugLog('[iface="wasi:cli/stderr@0.2.12", function="get-stderr"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getStderr',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getStderr(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    
    if (!(ret instanceof OutputStream)) {
      throw new TypeError('Resource error: Not a valid \"OutputStream\" resource.');
    }
    
    
    var handle0 = ret[symbolRscHandle];
    if (!handle0) {
      
      const rep = (ret[symbolRscRep] ?? ++captureCnt1) >>> 0;
      captureTable1.set(rep, ret);
      handle0 = rscTableCreateOwn(handleTable1, rep);
    }
    
    DEBUG: _debugLog('[iface="wasi:cli/stderr@0.2.12", function="get-stderr"][Instruction::Return]', {
      funcName: 'get-stderr',
      paramCount: 1,
      async: false,
      postReturn: false
    });
    task.resolve([handle0]);
    task.exit();
    return handle0;
  }
  _trampoline5.fnName = 'wasi:cli/stderr@0.2.12#getStderr';
  const handleTable2 = [T_FLAG, 0];
  handleTable2._createdReps = new Set();
  handleTable2._componentIdx = 0;
  handleTable2._resourceKind = 'host-defined resource';
  handleTable2._resourcePeers = handleTable1._resourcePeers ??= [handleTable1];
  handleTable2._resourcePeers.push(handleTable2);
  
  const captureTable2 = new Map();
  let captureCnt2= 0;
  
  STORE_TRAP.resourceTables.push({ handles: handleTable2, captures: captureTable2 });
  HANDLE_TABLES[2] = handleTable2;
  
  const _trampoline6 = function() {
    DEBUG: _debugLog('[iface="wasi:cli/stdin@0.2.12", function="get-stdin"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getStdin',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getStdin(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    
    if (!(ret instanceof InputStream)) {
      throw new TypeError('Resource error: Not a valid \"InputStream\" resource.');
    }
    
    
    var handle0 = ret[symbolRscHandle];
    if (!handle0) {
      
      const rep = (ret[symbolRscRep] ?? ++captureCnt2) >>> 0;
      captureTable2.set(rep, ret);
      handle0 = rscTableCreateOwn(handleTable2, rep);
    }
    
    DEBUG: _debugLog('[iface="wasi:cli/stdin@0.2.12", function="get-stdin"][Instruction::Return]', {
      funcName: 'get-stdin',
      paramCount: 1,
      async: false,
      postReturn: false
    });
    task.resolve([handle0]);
    task.exit();
    return handle0;
  }
  _trampoline6.fnName = 'wasi:cli/stdin@0.2.12#getStdin';
  
  const _trampoline7 = function() {
    DEBUG: _debugLog('[iface="wasi:cli/stdout@0.2.12", function="get-stdout"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getStdout',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getStdout(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    
    if (!(ret instanceof OutputStream)) {
      throw new TypeError('Resource error: Not a valid \"OutputStream\" resource.');
    }
    
    
    var handle0 = ret[symbolRscHandle];
    if (!handle0) {
      
      const rep = (ret[symbolRscRep] ?? ++captureCnt1) >>> 0;
      captureTable1.set(rep, ret);
      handle0 = rscTableCreateOwn(handleTable1, rep);
    }
    
    DEBUG: _debugLog('[iface="wasi:cli/stdout@0.2.12", function="get-stdout"][Instruction::Return]', {
      funcName: 'get-stdout',
      paramCount: 1,
      async: false,
      postReturn: false
    });
    task.resolve([handle0]);
    task.exit();
    return handle0;
  }
  _trampoline7.fnName = 'wasi:cli/stdout@0.2.12#getStdout';
  
  const _trampoline10 = function(arg0) {
    let variant0;
    switch (arg0) {
      case 0: {
        variant0= {
          tag: 'ok',
          val: undefined
        };
        break;
      }
      case 1: {
        variant0= {
          tag: 'err',
          val: undefined
        };
        break;
      }
      default: {
        throw new TypeError('invalid variant discriminant for expected');
      }
    }
    DEBUG: _debugLog('[iface="wasi:cli/exit@0.2.12", function="exit"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'exit',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => exit(variant0), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    DEBUG: _debugLog('[iface="wasi:cli/exit@0.2.12", function="exit"][Instruction::Return]', {
      funcName: 'exit',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline10.fnName = 'wasi:cli/exit@0.2.12#exit';
  let exports2;
  let memory0;
  let realloc0;
  let realloc0Async;
  const handleTable0 = [T_FLAG, 0];
  handleTable0._createdReps = new Set();
  handleTable0._componentIdx = 0;
  handleTable0._resourceKind = 'host-defined resource';
  handleTable0._resourcePeers = handleTable1._resourcePeers ??= [handleTable1];
  handleTable0._resourcePeers.push(handleTable0);
  
  const captureTable0 = new Map();
  let captureCnt0= 0;
  
  STORE_TRAP.resourceTables.push({ handles: handleTable0, captures: captureTable0 });
  HANDLE_TABLES[0] = handleTable0;
  
  const _trampoline11 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable0, handle1).rep;
    var rsc0 = captureTable0.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Error$1.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="filesystem-error-code"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'filesystemErrorCode',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => filesystemErrorCode(rsc0), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant4 = ret;
    if (variant4 === null || variant4=== undefined) {
      dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
    } else {
      const e = variant4;
      dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
      var val3 = e;
      let enum3;
      switch (val3) {
        case "access": {
          enum3 = 0;
          break;
        }
        case "would-block": {
          enum3 = 1;
          break;
        }
        case "already": {
          enum3 = 2;
          break;
        }
        case "bad-descriptor": {
          enum3 = 3;
          break;
        }
        case "busy": {
          enum3 = 4;
          break;
        }
        case "deadlock": {
          enum3 = 5;
          break;
        }
        case "quota": {
          enum3 = 6;
          break;
        }
        case "exist": {
          enum3 = 7;
          break;
        }
        case "file-too-large": {
          enum3 = 8;
          break;
        }
        case "illegal-byte-sequence": {
          enum3 = 9;
          break;
        }
        case "in-progress": {
          enum3 = 10;
          break;
        }
        case "interrupted": {
          enum3 = 11;
          break;
        }
        case "invalid": {
          enum3 = 12;
          break;
        }
        case "io": {
          enum3 = 13;
          break;
        }
        case "is-directory": {
          enum3 = 14;
          break;
        }
        case "loop": {
          enum3 = 15;
          break;
        }
        case "too-many-links": {
          enum3 = 16;
          break;
        }
        case "message-size": {
          enum3 = 17;
          break;
        }
        case "name-too-long": {
          enum3 = 18;
          break;
        }
        case "no-device": {
          enum3 = 19;
          break;
        }
        case "no-entry": {
          enum3 = 20;
          break;
        }
        case "no-lock": {
          enum3 = 21;
          break;
        }
        case "insufficient-memory": {
          enum3 = 22;
          break;
        }
        case "insufficient-space": {
          enum3 = 23;
          break;
        }
        case "not-directory": {
          enum3 = 24;
          break;
        }
        case "not-empty": {
          enum3 = 25;
          break;
        }
        case "not-recoverable": {
          enum3 = 26;
          break;
        }
        case "unsupported": {
          enum3 = 27;
          break;
        }
        case "no-tty": {
          enum3 = 28;
          break;
        }
        case "no-such-device": {
          enum3 = 29;
          break;
        }
        case "overflow": {
          enum3 = 30;
          break;
        }
        case "not-permitted": {
          enum3 = 31;
          break;
        }
        case "pipe": {
          enum3 = 32;
          break;
        }
        case "read-only": {
          enum3 = 33;
          break;
        }
        case "invalid-seek": {
          enum3 = 34;
          break;
        }
        case "text-file-busy": {
          enum3 = 35;
          break;
        }
        case "cross-device": {
          enum3 = 36;
          break;
        }
        default: {
          if ((e) instanceof Error) {
            console.error(e);
          }
          
          throw new TypeError(`"${val3}" is not one of the cases of error-code`);
        }
      }
      dataView(memory0).setInt8(((arg1 >>> 0)) + 1, enum3, true);
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="filesystem-error-code"][Instruction::Return]', {
      funcName: 'filesystem-error-code',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline11.fnName = 'wasi:filesystem/types@0.2.12#filesystemErrorCode';
  const handleTable5 = [T_FLAG, 0];
  handleTable5._createdReps = new Set();
  handleTable5._componentIdx = 0;
  handleTable5._resourceKind = 'host-defined resource';
  handleTable5._resourcePeers = handleTable0._resourcePeers ??= [handleTable0];
  handleTable5._resourcePeers.push(handleTable5);
  
  const captureTable5 = new Map();
  let captureCnt5= 0;
  
  STORE_TRAP.resourceTables.push({ handles: handleTable5, captures: captureTable5 });
  HANDLE_TABLES[5] = handleTable5;
  
  const _trampoline12 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.metadata-hash"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'metadataHash',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.metadataHash(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        var {lower: v4_0, upper: v4_1 } = e;
        dataView(memory0).setBigInt64(((arg1 >>> 0)) + 8, toUint64(v4_0), true);
        dataView(memory0).setBigInt64(((arg1 >>> 0)) + 16, toUint64(v4_1), true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var val5 = e;
        let enum5;
        switch (val5) {
          case "access": {
            enum5 = 0;
            break;
          }
          case "would-block": {
            enum5 = 1;
            break;
          }
          case "already": {
            enum5 = 2;
            break;
          }
          case "bad-descriptor": {
            enum5 = 3;
            break;
          }
          case "busy": {
            enum5 = 4;
            break;
          }
          case "deadlock": {
            enum5 = 5;
            break;
          }
          case "quota": {
            enum5 = 6;
            break;
          }
          case "exist": {
            enum5 = 7;
            break;
          }
          case "file-too-large": {
            enum5 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum5 = 9;
            break;
          }
          case "in-progress": {
            enum5 = 10;
            break;
          }
          case "interrupted": {
            enum5 = 11;
            break;
          }
          case "invalid": {
            enum5 = 12;
            break;
          }
          case "io": {
            enum5 = 13;
            break;
          }
          case "is-directory": {
            enum5 = 14;
            break;
          }
          case "loop": {
            enum5 = 15;
            break;
          }
          case "too-many-links": {
            enum5 = 16;
            break;
          }
          case "message-size": {
            enum5 = 17;
            break;
          }
          case "name-too-long": {
            enum5 = 18;
            break;
          }
          case "no-device": {
            enum5 = 19;
            break;
          }
          case "no-entry": {
            enum5 = 20;
            break;
          }
          case "no-lock": {
            enum5 = 21;
            break;
          }
          case "insufficient-memory": {
            enum5 = 22;
            break;
          }
          case "insufficient-space": {
            enum5 = 23;
            break;
          }
          case "not-directory": {
            enum5 = 24;
            break;
          }
          case "not-empty": {
            enum5 = 25;
            break;
          }
          case "not-recoverable": {
            enum5 = 26;
            break;
          }
          case "unsupported": {
            enum5 = 27;
            break;
          }
          case "no-tty": {
            enum5 = 28;
            break;
          }
          case "no-such-device": {
            enum5 = 29;
            break;
          }
          case "overflow": {
            enum5 = 30;
            break;
          }
          case "not-permitted": {
            enum5 = 31;
            break;
          }
          case "pipe": {
            enum5 = 32;
            break;
          }
          case "read-only": {
            enum5 = 33;
            break;
          }
          case "invalid-seek": {
            enum5 = 34;
            break;
          }
          case "text-file-busy": {
            enum5 = 35;
            break;
          }
          case "cross-device": {
            enum5 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 8, enum5, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.metadata-hash"][Instruction::Return]', {
      funcName: '[method]descriptor.metadata-hash',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline12.fnName = 'wasi:filesystem/types@0.2.12#metadataHash';
  const handleTable6 = [T_FLAG, 0];
  handleTable6._createdReps = new Set();
  handleTable6._componentIdx = 0;
  handleTable6._resourceKind = 'host-defined resource';
  handleTable6._resourcePeers = handleTable0._resourcePeers ??= [handleTable0];
  handleTable6._resourcePeers.push(handleTable6);
  
  const captureTable6 = new Map();
  let captureCnt6= 0;
  
  STORE_TRAP.resourceTables.push({ handles: handleTable6, captures: captureTable6 });
  HANDLE_TABLES[6] = handleTable6;
  
  const _trampoline13 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable6, handle1).rep;
    var rsc0 = captureTable6.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(DirectoryEntryStream.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]directory-entry-stream.read-directory-entry"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'readDirectoryEntry',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.readDirectoryEntry(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant9 = ret;
    switch (variant9.tag) {
      case 'ok': {
        const e = variant9.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        var variant7 = e;
        if (variant7 === null || variant7=== undefined) {
          dataView(memory0).setInt8(((arg1 >>> 0)) + 4, 0, true);
        } else {
          const e = variant7;
          dataView(memory0).setInt8(((arg1 >>> 0)) + 4, 1, true);
          var {type: v4_0, name: v4_1 } = e;
          var val5 = v4_0;
          let enum5;
          switch (val5) {
            case "unknown": {
              enum5 = 0;
              break;
            }
            case "block-device": {
              enum5 = 1;
              break;
            }
            case "character-device": {
              enum5 = 2;
              break;
            }
            case "directory": {
              enum5 = 3;
              break;
            }
            case "fifo": {
              enum5 = 4;
              break;
            }
            case "symbolic-link": {
              enum5 = 5;
              break;
            }
            case "regular-file": {
              enum5 = 6;
              break;
            }
            case "socket": {
              enum5 = 7;
              break;
            }
            default: {
              if ((v4_0) instanceof Error) {
                console.error(v4_0);
              }
              
              throw new TypeError(`"${val5}" is not one of the cases of descriptor-type`);
            }
          }
          dataView(memory0).setInt8(((arg1 >>> 0)) + 8, enum5, true);
          
          var encodeRes = _utf8AllocateAndEncode(v4_1, realloc0, memory0);
          var ptr6= encodeRes.ptr;
          var len6 = encodeRes.len;
          
          dataView(memory0).setUint32(((arg1 >>> 0)) + 16, len6, true);
          dataView(memory0).setUint32(((arg1 >>> 0)) + 12, ptr6, true);
        }
        
        break;
      }
      case 'err': {
        const e = variant9.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var val8 = e;
        let enum8;
        switch (val8) {
          case "access": {
            enum8 = 0;
            break;
          }
          case "would-block": {
            enum8 = 1;
            break;
          }
          case "already": {
            enum8 = 2;
            break;
          }
          case "bad-descriptor": {
            enum8 = 3;
            break;
          }
          case "busy": {
            enum8 = 4;
            break;
          }
          case "deadlock": {
            enum8 = 5;
            break;
          }
          case "quota": {
            enum8 = 6;
            break;
          }
          case "exist": {
            enum8 = 7;
            break;
          }
          case "file-too-large": {
            enum8 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum8 = 9;
            break;
          }
          case "in-progress": {
            enum8 = 10;
            break;
          }
          case "interrupted": {
            enum8 = 11;
            break;
          }
          case "invalid": {
            enum8 = 12;
            break;
          }
          case "io": {
            enum8 = 13;
            break;
          }
          case "is-directory": {
            enum8 = 14;
            break;
          }
          case "loop": {
            enum8 = 15;
            break;
          }
          case "too-many-links": {
            enum8 = 16;
            break;
          }
          case "message-size": {
            enum8 = 17;
            break;
          }
          case "name-too-long": {
            enum8 = 18;
            break;
          }
          case "no-device": {
            enum8 = 19;
            break;
          }
          case "no-entry": {
            enum8 = 20;
            break;
          }
          case "no-lock": {
            enum8 = 21;
            break;
          }
          case "insufficient-memory": {
            enum8 = 22;
            break;
          }
          case "insufficient-space": {
            enum8 = 23;
            break;
          }
          case "not-directory": {
            enum8 = 24;
            break;
          }
          case "not-empty": {
            enum8 = 25;
            break;
          }
          case "not-recoverable": {
            enum8 = 26;
            break;
          }
          case "unsupported": {
            enum8 = 27;
            break;
          }
          case "no-tty": {
            enum8 = 28;
            break;
          }
          case "no-such-device": {
            enum8 = 29;
            break;
          }
          case "overflow": {
            enum8 = 30;
            break;
          }
          case "not-permitted": {
            enum8 = 31;
            break;
          }
          case "pipe": {
            enum8 = 32;
            break;
          }
          case "read-only": {
            enum8 = 33;
            break;
          }
          case "invalid-seek": {
            enum8 = 34;
            break;
          }
          case "text-file-busy": {
            enum8 = 35;
            break;
          }
          case "cross-device": {
            enum8 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val8}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 4, enum8, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant9, valueType: typeof variant9});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]directory-entry-stream.read-directory-entry"][Instruction::Return]', {
      funcName: '[method]directory-entry-stream.read-directory-entry',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline13.fnName = 'wasi:filesystem/types@0.2.12#readDirectoryEntry';
  
  const _trampoline14 = function(arg0, arg1, arg2, arg3, arg4) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    var flags3 = {
      symlinkFollow: Boolean(arg1 & 1),
    };
    var ptr4 = (arg2 >>> 0) >>> 0;
    var len4 = arg3 >>> 0;
    
    var buffer4 = memory0.buffer;
    if (ptr4 + len4 * 1 > buffer4.byteLength) {
      throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
    }
    
    var result4 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer4, ptr4, len4));
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.metadata-hash-at"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'metadataHashAt',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet5 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.metadataHashAt(flags3, result4), 0),
      })
      ;
      ret = hostRet5 !== null && typeof hostRet5 === 'object' && (hostRet5.tag === 'ok' || hostRet5.tag === 'err')
      ? hostRet5
      : { tag: 'ok', val: hostRet5};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant8 = ret;
    switch (variant8.tag) {
      case 'ok': {
        const e = variant8.val;
        dataView(memory0).setInt8(((arg4 >>> 0)) + 0, 0, true);
        var {lower: v6_0, upper: v6_1 } = e;
        dataView(memory0).setBigInt64(((arg4 >>> 0)) + 8, toUint64(v6_0), true);
        dataView(memory0).setBigInt64(((arg4 >>> 0)) + 16, toUint64(v6_1), true);
        
        break;
      }
      case 'err': {
        const e = variant8.val;
        dataView(memory0).setInt8(((arg4 >>> 0)) + 0, 1, true);
        var val7 = e;
        let enum7;
        switch (val7) {
          case "access": {
            enum7 = 0;
            break;
          }
          case "would-block": {
            enum7 = 1;
            break;
          }
          case "already": {
            enum7 = 2;
            break;
          }
          case "bad-descriptor": {
            enum7 = 3;
            break;
          }
          case "busy": {
            enum7 = 4;
            break;
          }
          case "deadlock": {
            enum7 = 5;
            break;
          }
          case "quota": {
            enum7 = 6;
            break;
          }
          case "exist": {
            enum7 = 7;
            break;
          }
          case "file-too-large": {
            enum7 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum7 = 9;
            break;
          }
          case "in-progress": {
            enum7 = 10;
            break;
          }
          case "interrupted": {
            enum7 = 11;
            break;
          }
          case "invalid": {
            enum7 = 12;
            break;
          }
          case "io": {
            enum7 = 13;
            break;
          }
          case "is-directory": {
            enum7 = 14;
            break;
          }
          case "loop": {
            enum7 = 15;
            break;
          }
          case "too-many-links": {
            enum7 = 16;
            break;
          }
          case "message-size": {
            enum7 = 17;
            break;
          }
          case "name-too-long": {
            enum7 = 18;
            break;
          }
          case "no-device": {
            enum7 = 19;
            break;
          }
          case "no-entry": {
            enum7 = 20;
            break;
          }
          case "no-lock": {
            enum7 = 21;
            break;
          }
          case "insufficient-memory": {
            enum7 = 22;
            break;
          }
          case "insufficient-space": {
            enum7 = 23;
            break;
          }
          case "not-directory": {
            enum7 = 24;
            break;
          }
          case "not-empty": {
            enum7 = 25;
            break;
          }
          case "not-recoverable": {
            enum7 = 26;
            break;
          }
          case "unsupported": {
            enum7 = 27;
            break;
          }
          case "no-tty": {
            enum7 = 28;
            break;
          }
          case "no-such-device": {
            enum7 = 29;
            break;
          }
          case "overflow": {
            enum7 = 30;
            break;
          }
          case "not-permitted": {
            enum7 = 31;
            break;
          }
          case "pipe": {
            enum7 = 32;
            break;
          }
          case "read-only": {
            enum7 = 33;
            break;
          }
          case "invalid-seek": {
            enum7 = 34;
            break;
          }
          case "text-file-busy": {
            enum7 = 35;
            break;
          }
          case "cross-device": {
            enum7 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val7}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg4 >>> 0)) + 8, enum7, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant8, valueType: typeof variant8});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.metadata-hash-at"][Instruction::Return]', {
      funcName: '[method]descriptor.metadata-hash-at',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline14.fnName = 'wasi:filesystem/types@0.2.12#metadataHashAt';
  
  const _trampoline15 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.get-flags"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getFlags',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.getFlags(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        let flags4 = 0;
        if (typeof e === 'object' && e !== null) {
          flags4 = Boolean(e.read) << 0 | Boolean(e.write) << 1 | Boolean(e.fileIntegritySync) << 2 | Boolean(e.dataIntegritySync) << 3 | Boolean(e.requestedWriteSync) << 4 | Boolean(e.mutateDirectory) << 5;
        } else if (e !== null && e!== undefined) {
          throw new TypeError('only an object, undefined or null can be converted to flags');
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 1, flags4, true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var val5 = e;
        let enum5;
        switch (val5) {
          case "access": {
            enum5 = 0;
            break;
          }
          case "would-block": {
            enum5 = 1;
            break;
          }
          case "already": {
            enum5 = 2;
            break;
          }
          case "bad-descriptor": {
            enum5 = 3;
            break;
          }
          case "busy": {
            enum5 = 4;
            break;
          }
          case "deadlock": {
            enum5 = 5;
            break;
          }
          case "quota": {
            enum5 = 6;
            break;
          }
          case "exist": {
            enum5 = 7;
            break;
          }
          case "file-too-large": {
            enum5 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum5 = 9;
            break;
          }
          case "in-progress": {
            enum5 = 10;
            break;
          }
          case "interrupted": {
            enum5 = 11;
            break;
          }
          case "invalid": {
            enum5 = 12;
            break;
          }
          case "io": {
            enum5 = 13;
            break;
          }
          case "is-directory": {
            enum5 = 14;
            break;
          }
          case "loop": {
            enum5 = 15;
            break;
          }
          case "too-many-links": {
            enum5 = 16;
            break;
          }
          case "message-size": {
            enum5 = 17;
            break;
          }
          case "name-too-long": {
            enum5 = 18;
            break;
          }
          case "no-device": {
            enum5 = 19;
            break;
          }
          case "no-entry": {
            enum5 = 20;
            break;
          }
          case "no-lock": {
            enum5 = 21;
            break;
          }
          case "insufficient-memory": {
            enum5 = 22;
            break;
          }
          case "insufficient-space": {
            enum5 = 23;
            break;
          }
          case "not-directory": {
            enum5 = 24;
            break;
          }
          case "not-empty": {
            enum5 = 25;
            break;
          }
          case "not-recoverable": {
            enum5 = 26;
            break;
          }
          case "unsupported": {
            enum5 = 27;
            break;
          }
          case "no-tty": {
            enum5 = 28;
            break;
          }
          case "no-such-device": {
            enum5 = 29;
            break;
          }
          case "overflow": {
            enum5 = 30;
            break;
          }
          case "not-permitted": {
            enum5 = 31;
            break;
          }
          case "pipe": {
            enum5 = 32;
            break;
          }
          case "read-only": {
            enum5 = 33;
            break;
          }
          case "invalid-seek": {
            enum5 = 34;
            break;
          }
          case "text-file-busy": {
            enum5 = 35;
            break;
          }
          case "cross-device": {
            enum5 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 1, enum5, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.get-flags"][Instruction::Return]', {
      funcName: '[method]descriptor.get-flags',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline15.fnName = 'wasi:filesystem/types@0.2.12#getFlags';
  
  const _trampoline16 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.get-type"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getType',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.getType(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        var val4 = e;
        let enum4;
        switch (val4) {
          case "unknown": {
            enum4 = 0;
            break;
          }
          case "block-device": {
            enum4 = 1;
            break;
          }
          case "character-device": {
            enum4 = 2;
            break;
          }
          case "directory": {
            enum4 = 3;
            break;
          }
          case "fifo": {
            enum4 = 4;
            break;
          }
          case "symbolic-link": {
            enum4 = 5;
            break;
          }
          case "regular-file": {
            enum4 = 6;
            break;
          }
          case "socket": {
            enum4 = 7;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val4}" is not one of the cases of descriptor-type`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 1, enum4, true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var val5 = e;
        let enum5;
        switch (val5) {
          case "access": {
            enum5 = 0;
            break;
          }
          case "would-block": {
            enum5 = 1;
            break;
          }
          case "already": {
            enum5 = 2;
            break;
          }
          case "bad-descriptor": {
            enum5 = 3;
            break;
          }
          case "busy": {
            enum5 = 4;
            break;
          }
          case "deadlock": {
            enum5 = 5;
            break;
          }
          case "quota": {
            enum5 = 6;
            break;
          }
          case "exist": {
            enum5 = 7;
            break;
          }
          case "file-too-large": {
            enum5 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum5 = 9;
            break;
          }
          case "in-progress": {
            enum5 = 10;
            break;
          }
          case "interrupted": {
            enum5 = 11;
            break;
          }
          case "invalid": {
            enum5 = 12;
            break;
          }
          case "io": {
            enum5 = 13;
            break;
          }
          case "is-directory": {
            enum5 = 14;
            break;
          }
          case "loop": {
            enum5 = 15;
            break;
          }
          case "too-many-links": {
            enum5 = 16;
            break;
          }
          case "message-size": {
            enum5 = 17;
            break;
          }
          case "name-too-long": {
            enum5 = 18;
            break;
          }
          case "no-device": {
            enum5 = 19;
            break;
          }
          case "no-entry": {
            enum5 = 20;
            break;
          }
          case "no-lock": {
            enum5 = 21;
            break;
          }
          case "insufficient-memory": {
            enum5 = 22;
            break;
          }
          case "insufficient-space": {
            enum5 = 23;
            break;
          }
          case "not-directory": {
            enum5 = 24;
            break;
          }
          case "not-empty": {
            enum5 = 25;
            break;
          }
          case "not-recoverable": {
            enum5 = 26;
            break;
          }
          case "unsupported": {
            enum5 = 27;
            break;
          }
          case "no-tty": {
            enum5 = 28;
            break;
          }
          case "no-such-device": {
            enum5 = 29;
            break;
          }
          case "overflow": {
            enum5 = 30;
            break;
          }
          case "not-permitted": {
            enum5 = 31;
            break;
          }
          case "pipe": {
            enum5 = 32;
            break;
          }
          case "read-only": {
            enum5 = 33;
            break;
          }
          case "invalid-seek": {
            enum5 = 34;
            break;
          }
          case "text-file-busy": {
            enum5 = 35;
            break;
          }
          case "cross-device": {
            enum5 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 1, enum5, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.get-type"][Instruction::Return]', {
      funcName: '[method]descriptor.get-type',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline16.fnName = 'wasi:filesystem/types@0.2.12#getType';
  
  const _trampoline17 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.append-via-stream"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'appendViaStream',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.appendViaStream(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        
        if (!(e instanceof OutputStream)) {
          throw new TypeError('Resource error: Not a valid \"OutputStream\" resource.');
        }
        
        
        var handle4 = e[symbolRscHandle];
        if (!handle4) {
          
          const rep = (e[symbolRscRep] ?? ++captureCnt1) >>> 0;
          captureTable1.set(rep, e);
          handle4 = rscTableCreateOwn(handleTable1, rep);
        }
        
        dataView(memory0).setInt32(((arg1 >>> 0)) + 4, handle4, true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var val5 = e;
        let enum5;
        switch (val5) {
          case "access": {
            enum5 = 0;
            break;
          }
          case "would-block": {
            enum5 = 1;
            break;
          }
          case "already": {
            enum5 = 2;
            break;
          }
          case "bad-descriptor": {
            enum5 = 3;
            break;
          }
          case "busy": {
            enum5 = 4;
            break;
          }
          case "deadlock": {
            enum5 = 5;
            break;
          }
          case "quota": {
            enum5 = 6;
            break;
          }
          case "exist": {
            enum5 = 7;
            break;
          }
          case "file-too-large": {
            enum5 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum5 = 9;
            break;
          }
          case "in-progress": {
            enum5 = 10;
            break;
          }
          case "interrupted": {
            enum5 = 11;
            break;
          }
          case "invalid": {
            enum5 = 12;
            break;
          }
          case "io": {
            enum5 = 13;
            break;
          }
          case "is-directory": {
            enum5 = 14;
            break;
          }
          case "loop": {
            enum5 = 15;
            break;
          }
          case "too-many-links": {
            enum5 = 16;
            break;
          }
          case "message-size": {
            enum5 = 17;
            break;
          }
          case "name-too-long": {
            enum5 = 18;
            break;
          }
          case "no-device": {
            enum5 = 19;
            break;
          }
          case "no-entry": {
            enum5 = 20;
            break;
          }
          case "no-lock": {
            enum5 = 21;
            break;
          }
          case "insufficient-memory": {
            enum5 = 22;
            break;
          }
          case "insufficient-space": {
            enum5 = 23;
            break;
          }
          case "not-directory": {
            enum5 = 24;
            break;
          }
          case "not-empty": {
            enum5 = 25;
            break;
          }
          case "not-recoverable": {
            enum5 = 26;
            break;
          }
          case "unsupported": {
            enum5 = 27;
            break;
          }
          case "no-tty": {
            enum5 = 28;
            break;
          }
          case "no-such-device": {
            enum5 = 29;
            break;
          }
          case "overflow": {
            enum5 = 30;
            break;
          }
          case "not-permitted": {
            enum5 = 31;
            break;
          }
          case "pipe": {
            enum5 = 32;
            break;
          }
          case "read-only": {
            enum5 = 33;
            break;
          }
          case "invalid-seek": {
            enum5 = 34;
            break;
          }
          case "text-file-busy": {
            enum5 = 35;
            break;
          }
          case "cross-device": {
            enum5 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 4, enum5, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.append-via-stream"][Instruction::Return]', {
      funcName: '[method]descriptor.append-via-stream',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline17.fnName = 'wasi:filesystem/types@0.2.12#appendViaStream';
  
  const _trampoline18 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.read-directory"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'readDirectory',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.readDirectory(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        
        if (!(e instanceof DirectoryEntryStream)) {
          throw new TypeError('Resource error: Not a valid \"DirectoryEntryStream\" resource.');
        }
        
        
        var handle4 = e[symbolRscHandle];
        if (!handle4) {
          
          const rep = (e[symbolRscRep] ?? ++captureCnt6) >>> 0;
          captureTable6.set(rep, e);
          handle4 = rscTableCreateOwn(handleTable6, rep);
        }
        
        dataView(memory0).setInt32(((arg1 >>> 0)) + 4, handle4, true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var val5 = e;
        let enum5;
        switch (val5) {
          case "access": {
            enum5 = 0;
            break;
          }
          case "would-block": {
            enum5 = 1;
            break;
          }
          case "already": {
            enum5 = 2;
            break;
          }
          case "bad-descriptor": {
            enum5 = 3;
            break;
          }
          case "busy": {
            enum5 = 4;
            break;
          }
          case "deadlock": {
            enum5 = 5;
            break;
          }
          case "quota": {
            enum5 = 6;
            break;
          }
          case "exist": {
            enum5 = 7;
            break;
          }
          case "file-too-large": {
            enum5 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum5 = 9;
            break;
          }
          case "in-progress": {
            enum5 = 10;
            break;
          }
          case "interrupted": {
            enum5 = 11;
            break;
          }
          case "invalid": {
            enum5 = 12;
            break;
          }
          case "io": {
            enum5 = 13;
            break;
          }
          case "is-directory": {
            enum5 = 14;
            break;
          }
          case "loop": {
            enum5 = 15;
            break;
          }
          case "too-many-links": {
            enum5 = 16;
            break;
          }
          case "message-size": {
            enum5 = 17;
            break;
          }
          case "name-too-long": {
            enum5 = 18;
            break;
          }
          case "no-device": {
            enum5 = 19;
            break;
          }
          case "no-entry": {
            enum5 = 20;
            break;
          }
          case "no-lock": {
            enum5 = 21;
            break;
          }
          case "insufficient-memory": {
            enum5 = 22;
            break;
          }
          case "insufficient-space": {
            enum5 = 23;
            break;
          }
          case "not-directory": {
            enum5 = 24;
            break;
          }
          case "not-empty": {
            enum5 = 25;
            break;
          }
          case "not-recoverable": {
            enum5 = 26;
            break;
          }
          case "unsupported": {
            enum5 = 27;
            break;
          }
          case "no-tty": {
            enum5 = 28;
            break;
          }
          case "no-such-device": {
            enum5 = 29;
            break;
          }
          case "overflow": {
            enum5 = 30;
            break;
          }
          case "not-permitted": {
            enum5 = 31;
            break;
          }
          case "pipe": {
            enum5 = 32;
            break;
          }
          case "read-only": {
            enum5 = 33;
            break;
          }
          case "invalid-seek": {
            enum5 = 34;
            break;
          }
          case "text-file-busy": {
            enum5 = 35;
            break;
          }
          case "cross-device": {
            enum5 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 4, enum5, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.read-directory"][Instruction::Return]', {
      funcName: '[method]descriptor.read-directory',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline18.fnName = 'wasi:filesystem/types@0.2.12#readDirectory';
  
  const _trampoline19 = function(arg0, arg1, arg2, arg3, arg4) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    var flags3 = {
      symlinkFollow: Boolean(arg1 & 1),
    };
    var ptr4 = (arg2 >>> 0) >>> 0;
    var len4 = arg3 >>> 0;
    
    var buffer4 = memory0.buffer;
    if (ptr4 + len4 * 1 > buffer4.byteLength) {
      throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
    }
    
    var result4 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer4, ptr4, len4));
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.stat-at"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'statAt',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet5 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.statAt(flags3, result4), 0),
      })
      ;
      ret = hostRet5 !== null && typeof hostRet5 === 'object' && (hostRet5.tag === 'ok' || hostRet5.tag === 'err')
      ? hostRet5
      : { tag: 'ok', val: hostRet5};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant15 = ret;
    switch (variant15.tag) {
      case 'ok': {
        const e = variant15.val;
        dataView(memory0).setInt8(((arg4 >>> 0)) + 0, 0, true);
        var {type: v6_0, linkCount: v6_1, size: v6_2, dataAccessTimestamp: v6_3, dataModificationTimestamp: v6_4, statusChangeTimestamp: v6_5 } = e;
        var val7 = v6_0;
        let enum7;
        switch (val7) {
          case "unknown": {
            enum7 = 0;
            break;
          }
          case "block-device": {
            enum7 = 1;
            break;
          }
          case "character-device": {
            enum7 = 2;
            break;
          }
          case "directory": {
            enum7 = 3;
            break;
          }
          case "fifo": {
            enum7 = 4;
            break;
          }
          case "symbolic-link": {
            enum7 = 5;
            break;
          }
          case "regular-file": {
            enum7 = 6;
            break;
          }
          case "socket": {
            enum7 = 7;
            break;
          }
          default: {
            if ((v6_0) instanceof Error) {
              console.error(v6_0);
            }
            
            throw new TypeError(`"${val7}" is not one of the cases of descriptor-type`);
          }
        }
        dataView(memory0).setInt8(((arg4 >>> 0)) + 8, enum7, true);
        dataView(memory0).setBigInt64(((arg4 >>> 0)) + 16, toUint64(v6_1), true);
        dataView(memory0).setBigInt64(((arg4 >>> 0)) + 24, toUint64(v6_2), true);
        var variant9 = v6_3;
        if (variant9 === null || variant9=== undefined) {
          dataView(memory0).setInt8(((arg4 >>> 0)) + 32, 0, true);
        } else {
          const e = variant9;
          dataView(memory0).setInt8(((arg4 >>> 0)) + 32, 1, true);
          var {seconds: v8_0, nanoseconds: v8_1 } = e;
          dataView(memory0).setBigInt64(((arg4 >>> 0)) + 40, toUint64(v8_0), true);
          dataView(memory0).setInt32(((arg4 >>> 0)) + 48, toUint32(v8_1), true);
        }
        var variant11 = v6_4;
        if (variant11 === null || variant11=== undefined) {
          dataView(memory0).setInt8(((arg4 >>> 0)) + 56, 0, true);
        } else {
          const e = variant11;
          dataView(memory0).setInt8(((arg4 >>> 0)) + 56, 1, true);
          var {seconds: v10_0, nanoseconds: v10_1 } = e;
          dataView(memory0).setBigInt64(((arg4 >>> 0)) + 64, toUint64(v10_0), true);
          dataView(memory0).setInt32(((arg4 >>> 0)) + 72, toUint32(v10_1), true);
        }
        var variant13 = v6_5;
        if (variant13 === null || variant13=== undefined) {
          dataView(memory0).setInt8(((arg4 >>> 0)) + 80, 0, true);
        } else {
          const e = variant13;
          dataView(memory0).setInt8(((arg4 >>> 0)) + 80, 1, true);
          var {seconds: v12_0, nanoseconds: v12_1 } = e;
          dataView(memory0).setBigInt64(((arg4 >>> 0)) + 88, toUint64(v12_0), true);
          dataView(memory0).setInt32(((arg4 >>> 0)) + 96, toUint32(v12_1), true);
        }
        
        break;
      }
      case 'err': {
        const e = variant15.val;
        dataView(memory0).setInt8(((arg4 >>> 0)) + 0, 1, true);
        var val14 = e;
        let enum14;
        switch (val14) {
          case "access": {
            enum14 = 0;
            break;
          }
          case "would-block": {
            enum14 = 1;
            break;
          }
          case "already": {
            enum14 = 2;
            break;
          }
          case "bad-descriptor": {
            enum14 = 3;
            break;
          }
          case "busy": {
            enum14 = 4;
            break;
          }
          case "deadlock": {
            enum14 = 5;
            break;
          }
          case "quota": {
            enum14 = 6;
            break;
          }
          case "exist": {
            enum14 = 7;
            break;
          }
          case "file-too-large": {
            enum14 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum14 = 9;
            break;
          }
          case "in-progress": {
            enum14 = 10;
            break;
          }
          case "interrupted": {
            enum14 = 11;
            break;
          }
          case "invalid": {
            enum14 = 12;
            break;
          }
          case "io": {
            enum14 = 13;
            break;
          }
          case "is-directory": {
            enum14 = 14;
            break;
          }
          case "loop": {
            enum14 = 15;
            break;
          }
          case "too-many-links": {
            enum14 = 16;
            break;
          }
          case "message-size": {
            enum14 = 17;
            break;
          }
          case "name-too-long": {
            enum14 = 18;
            break;
          }
          case "no-device": {
            enum14 = 19;
            break;
          }
          case "no-entry": {
            enum14 = 20;
            break;
          }
          case "no-lock": {
            enum14 = 21;
            break;
          }
          case "insufficient-memory": {
            enum14 = 22;
            break;
          }
          case "insufficient-space": {
            enum14 = 23;
            break;
          }
          case "not-directory": {
            enum14 = 24;
            break;
          }
          case "not-empty": {
            enum14 = 25;
            break;
          }
          case "not-recoverable": {
            enum14 = 26;
            break;
          }
          case "unsupported": {
            enum14 = 27;
            break;
          }
          case "no-tty": {
            enum14 = 28;
            break;
          }
          case "no-such-device": {
            enum14 = 29;
            break;
          }
          case "overflow": {
            enum14 = 30;
            break;
          }
          case "not-permitted": {
            enum14 = 31;
            break;
          }
          case "pipe": {
            enum14 = 32;
            break;
          }
          case "read-only": {
            enum14 = 33;
            break;
          }
          case "invalid-seek": {
            enum14 = 34;
            break;
          }
          case "text-file-busy": {
            enum14 = 35;
            break;
          }
          case "cross-device": {
            enum14 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val14}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg4 >>> 0)) + 8, enum14, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant15, valueType: typeof variant15});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.stat-at"][Instruction::Return]', {
      funcName: '[method]descriptor.stat-at',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline19.fnName = 'wasi:filesystem/types@0.2.12#statAt';
  
  const _trampoline20 = function(arg0, arg1, arg2, arg3, arg4, arg5, arg6) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    var flags3 = {
      symlinkFollow: Boolean(arg1 & 1),
    };
    var ptr4 = (arg2 >>> 0) >>> 0;
    var len4 = arg3 >>> 0;
    
    var buffer4 = memory0.buffer;
    if (ptr4 + len4 * 1 > buffer4.byteLength) {
      throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
    }
    
    var result4 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer4, ptr4, len4));
    var flags5 = {
      create: Boolean(arg4 & 1),
      directory: Boolean(arg4 & 2),
      exclusive: Boolean(arg4 & 4),
      truncate: Boolean(arg4 & 8),
    };
    var flags6 = {
      read: Boolean(arg5 & 1),
      write: Boolean(arg5 & 2),
      fileIntegritySync: Boolean(arg5 & 4),
      dataIntegritySync: Boolean(arg5 & 8),
      requestedWriteSync: Boolean(arg5 & 16),
      mutateDirectory: Boolean(arg5 & 32),
    };
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.open-at"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'openAt',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet7 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.openAt(flags3, result4, flags5, flags6), 0),
      })
      ;
      ret = hostRet7 !== null && typeof hostRet7 === 'object' && (hostRet7.tag === 'ok' || hostRet7.tag === 'err')
      ? hostRet7
      : { tag: 'ok', val: hostRet7};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant10 = ret;
    switch (variant10.tag) {
      case 'ok': {
        const e = variant10.val;
        dataView(memory0).setInt8(((arg6 >>> 0)) + 0, 0, true);
        
        if (!(e instanceof Descriptor)) {
          throw new TypeError('Resource error: Not a valid \"Descriptor\" resource.');
        }
        
        
        var handle8 = e[symbolRscHandle];
        if (!handle8) {
          
          const rep = (e[symbolRscRep] ?? ++captureCnt5) >>> 0;
          captureTable5.set(rep, e);
          handle8 = rscTableCreateOwn(handleTable5, rep);
        }
        
        dataView(memory0).setInt32(((arg6 >>> 0)) + 4, handle8, true);
        
        break;
      }
      case 'err': {
        const e = variant10.val;
        dataView(memory0).setInt8(((arg6 >>> 0)) + 0, 1, true);
        var val9 = e;
        let enum9;
        switch (val9) {
          case "access": {
            enum9 = 0;
            break;
          }
          case "would-block": {
            enum9 = 1;
            break;
          }
          case "already": {
            enum9 = 2;
            break;
          }
          case "bad-descriptor": {
            enum9 = 3;
            break;
          }
          case "busy": {
            enum9 = 4;
            break;
          }
          case "deadlock": {
            enum9 = 5;
            break;
          }
          case "quota": {
            enum9 = 6;
            break;
          }
          case "exist": {
            enum9 = 7;
            break;
          }
          case "file-too-large": {
            enum9 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum9 = 9;
            break;
          }
          case "in-progress": {
            enum9 = 10;
            break;
          }
          case "interrupted": {
            enum9 = 11;
            break;
          }
          case "invalid": {
            enum9 = 12;
            break;
          }
          case "io": {
            enum9 = 13;
            break;
          }
          case "is-directory": {
            enum9 = 14;
            break;
          }
          case "loop": {
            enum9 = 15;
            break;
          }
          case "too-many-links": {
            enum9 = 16;
            break;
          }
          case "message-size": {
            enum9 = 17;
            break;
          }
          case "name-too-long": {
            enum9 = 18;
            break;
          }
          case "no-device": {
            enum9 = 19;
            break;
          }
          case "no-entry": {
            enum9 = 20;
            break;
          }
          case "no-lock": {
            enum9 = 21;
            break;
          }
          case "insufficient-memory": {
            enum9 = 22;
            break;
          }
          case "insufficient-space": {
            enum9 = 23;
            break;
          }
          case "not-directory": {
            enum9 = 24;
            break;
          }
          case "not-empty": {
            enum9 = 25;
            break;
          }
          case "not-recoverable": {
            enum9 = 26;
            break;
          }
          case "unsupported": {
            enum9 = 27;
            break;
          }
          case "no-tty": {
            enum9 = 28;
            break;
          }
          case "no-such-device": {
            enum9 = 29;
            break;
          }
          case "overflow": {
            enum9 = 30;
            break;
          }
          case "not-permitted": {
            enum9 = 31;
            break;
          }
          case "pipe": {
            enum9 = 32;
            break;
          }
          case "read-only": {
            enum9 = 33;
            break;
          }
          case "invalid-seek": {
            enum9 = 34;
            break;
          }
          case "text-file-busy": {
            enum9 = 35;
            break;
          }
          case "cross-device": {
            enum9 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val9}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg6 >>> 0)) + 4, enum9, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant10, valueType: typeof variant10});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.open-at"][Instruction::Return]', {
      funcName: '[method]descriptor.open-at',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline20.fnName = 'wasi:filesystem/types@0.2.12#openAt';
  
  const _trampoline21 = function(arg0, arg1, arg2) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.read-via-stream"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'readViaStream',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.readViaStream(BigInt.asUintN(64, BigInt(arg1))), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 0, true);
        
        if (!(e instanceof InputStream)) {
          throw new TypeError('Resource error: Not a valid \"InputStream\" resource.');
        }
        
        
        var handle4 = e[symbolRscHandle];
        if (!handle4) {
          
          const rep = (e[symbolRscRep] ?? ++captureCnt2) >>> 0;
          captureTable2.set(rep, e);
          handle4 = rscTableCreateOwn(handleTable2, rep);
        }
        
        dataView(memory0).setInt32(((arg2 >>> 0)) + 4, handle4, true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 1, true);
        var val5 = e;
        let enum5;
        switch (val5) {
          case "access": {
            enum5 = 0;
            break;
          }
          case "would-block": {
            enum5 = 1;
            break;
          }
          case "already": {
            enum5 = 2;
            break;
          }
          case "bad-descriptor": {
            enum5 = 3;
            break;
          }
          case "busy": {
            enum5 = 4;
            break;
          }
          case "deadlock": {
            enum5 = 5;
            break;
          }
          case "quota": {
            enum5 = 6;
            break;
          }
          case "exist": {
            enum5 = 7;
            break;
          }
          case "file-too-large": {
            enum5 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum5 = 9;
            break;
          }
          case "in-progress": {
            enum5 = 10;
            break;
          }
          case "interrupted": {
            enum5 = 11;
            break;
          }
          case "invalid": {
            enum5 = 12;
            break;
          }
          case "io": {
            enum5 = 13;
            break;
          }
          case "is-directory": {
            enum5 = 14;
            break;
          }
          case "loop": {
            enum5 = 15;
            break;
          }
          case "too-many-links": {
            enum5 = 16;
            break;
          }
          case "message-size": {
            enum5 = 17;
            break;
          }
          case "name-too-long": {
            enum5 = 18;
            break;
          }
          case "no-device": {
            enum5 = 19;
            break;
          }
          case "no-entry": {
            enum5 = 20;
            break;
          }
          case "no-lock": {
            enum5 = 21;
            break;
          }
          case "insufficient-memory": {
            enum5 = 22;
            break;
          }
          case "insufficient-space": {
            enum5 = 23;
            break;
          }
          case "not-directory": {
            enum5 = 24;
            break;
          }
          case "not-empty": {
            enum5 = 25;
            break;
          }
          case "not-recoverable": {
            enum5 = 26;
            break;
          }
          case "unsupported": {
            enum5 = 27;
            break;
          }
          case "no-tty": {
            enum5 = 28;
            break;
          }
          case "no-such-device": {
            enum5 = 29;
            break;
          }
          case "overflow": {
            enum5 = 30;
            break;
          }
          case "not-permitted": {
            enum5 = 31;
            break;
          }
          case "pipe": {
            enum5 = 32;
            break;
          }
          case "read-only": {
            enum5 = 33;
            break;
          }
          case "invalid-seek": {
            enum5 = 34;
            break;
          }
          case "text-file-busy": {
            enum5 = 35;
            break;
          }
          case "cross-device": {
            enum5 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg2 >>> 0)) + 4, enum5, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.read-via-stream"][Instruction::Return]', {
      funcName: '[method]descriptor.read-via-stream',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline21.fnName = 'wasi:filesystem/types@0.2.12#readViaStream';
  
  const _trampoline22 = function(arg0, arg1, arg2) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.write-via-stream"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'writeViaStream',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.writeViaStream(BigInt.asUintN(64, BigInt(arg1))), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 0, true);
        
        if (!(e instanceof OutputStream)) {
          throw new TypeError('Resource error: Not a valid \"OutputStream\" resource.');
        }
        
        
        var handle4 = e[symbolRscHandle];
        if (!handle4) {
          
          const rep = (e[symbolRscRep] ?? ++captureCnt1) >>> 0;
          captureTable1.set(rep, e);
          handle4 = rscTableCreateOwn(handleTable1, rep);
        }
        
        dataView(memory0).setInt32(((arg2 >>> 0)) + 4, handle4, true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 1, true);
        var val5 = e;
        let enum5;
        switch (val5) {
          case "access": {
            enum5 = 0;
            break;
          }
          case "would-block": {
            enum5 = 1;
            break;
          }
          case "already": {
            enum5 = 2;
            break;
          }
          case "bad-descriptor": {
            enum5 = 3;
            break;
          }
          case "busy": {
            enum5 = 4;
            break;
          }
          case "deadlock": {
            enum5 = 5;
            break;
          }
          case "quota": {
            enum5 = 6;
            break;
          }
          case "exist": {
            enum5 = 7;
            break;
          }
          case "file-too-large": {
            enum5 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum5 = 9;
            break;
          }
          case "in-progress": {
            enum5 = 10;
            break;
          }
          case "interrupted": {
            enum5 = 11;
            break;
          }
          case "invalid": {
            enum5 = 12;
            break;
          }
          case "io": {
            enum5 = 13;
            break;
          }
          case "is-directory": {
            enum5 = 14;
            break;
          }
          case "loop": {
            enum5 = 15;
            break;
          }
          case "too-many-links": {
            enum5 = 16;
            break;
          }
          case "message-size": {
            enum5 = 17;
            break;
          }
          case "name-too-long": {
            enum5 = 18;
            break;
          }
          case "no-device": {
            enum5 = 19;
            break;
          }
          case "no-entry": {
            enum5 = 20;
            break;
          }
          case "no-lock": {
            enum5 = 21;
            break;
          }
          case "insufficient-memory": {
            enum5 = 22;
            break;
          }
          case "insufficient-space": {
            enum5 = 23;
            break;
          }
          case "not-directory": {
            enum5 = 24;
            break;
          }
          case "not-empty": {
            enum5 = 25;
            break;
          }
          case "not-recoverable": {
            enum5 = 26;
            break;
          }
          case "unsupported": {
            enum5 = 27;
            break;
          }
          case "no-tty": {
            enum5 = 28;
            break;
          }
          case "no-such-device": {
            enum5 = 29;
            break;
          }
          case "overflow": {
            enum5 = 30;
            break;
          }
          case "not-permitted": {
            enum5 = 31;
            break;
          }
          case "pipe": {
            enum5 = 32;
            break;
          }
          case "read-only": {
            enum5 = 33;
            break;
          }
          case "invalid-seek": {
            enum5 = 34;
            break;
          }
          case "text-file-busy": {
            enum5 = 35;
            break;
          }
          case "cross-device": {
            enum5 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg2 >>> 0)) + 4, enum5, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.write-via-stream"][Instruction::Return]', {
      funcName: '[method]descriptor.write-via-stream',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline22.fnName = 'wasi:filesystem/types@0.2.12#writeViaStream';
  
  const _trampoline23 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable5, handle1).rep;
    var rsc0 = captureTable5.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(Descriptor.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.stat"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'stat',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.stat(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant13 = ret;
    switch (variant13.tag) {
      case 'ok': {
        const e = variant13.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        var {type: v4_0, linkCount: v4_1, size: v4_2, dataAccessTimestamp: v4_3, dataModificationTimestamp: v4_4, statusChangeTimestamp: v4_5 } = e;
        var val5 = v4_0;
        let enum5;
        switch (val5) {
          case "unknown": {
            enum5 = 0;
            break;
          }
          case "block-device": {
            enum5 = 1;
            break;
          }
          case "character-device": {
            enum5 = 2;
            break;
          }
          case "directory": {
            enum5 = 3;
            break;
          }
          case "fifo": {
            enum5 = 4;
            break;
          }
          case "symbolic-link": {
            enum5 = 5;
            break;
          }
          case "regular-file": {
            enum5 = 6;
            break;
          }
          case "socket": {
            enum5 = 7;
            break;
          }
          default: {
            if ((v4_0) instanceof Error) {
              console.error(v4_0);
            }
            
            throw new TypeError(`"${val5}" is not one of the cases of descriptor-type`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 8, enum5, true);
        dataView(memory0).setBigInt64(((arg1 >>> 0)) + 16, toUint64(v4_1), true);
        dataView(memory0).setBigInt64(((arg1 >>> 0)) + 24, toUint64(v4_2), true);
        var variant7 = v4_3;
        if (variant7 === null || variant7=== undefined) {
          dataView(memory0).setInt8(((arg1 >>> 0)) + 32, 0, true);
        } else {
          const e = variant7;
          dataView(memory0).setInt8(((arg1 >>> 0)) + 32, 1, true);
          var {seconds: v6_0, nanoseconds: v6_1 } = e;
          dataView(memory0).setBigInt64(((arg1 >>> 0)) + 40, toUint64(v6_0), true);
          dataView(memory0).setInt32(((arg1 >>> 0)) + 48, toUint32(v6_1), true);
        }
        var variant9 = v4_4;
        if (variant9 === null || variant9=== undefined) {
          dataView(memory0).setInt8(((arg1 >>> 0)) + 56, 0, true);
        } else {
          const e = variant9;
          dataView(memory0).setInt8(((arg1 >>> 0)) + 56, 1, true);
          var {seconds: v8_0, nanoseconds: v8_1 } = e;
          dataView(memory0).setBigInt64(((arg1 >>> 0)) + 64, toUint64(v8_0), true);
          dataView(memory0).setInt32(((arg1 >>> 0)) + 72, toUint32(v8_1), true);
        }
        var variant11 = v4_5;
        if (variant11 === null || variant11=== undefined) {
          dataView(memory0).setInt8(((arg1 >>> 0)) + 80, 0, true);
        } else {
          const e = variant11;
          dataView(memory0).setInt8(((arg1 >>> 0)) + 80, 1, true);
          var {seconds: v10_0, nanoseconds: v10_1 } = e;
          dataView(memory0).setBigInt64(((arg1 >>> 0)) + 88, toUint64(v10_0), true);
          dataView(memory0).setInt32(((arg1 >>> 0)) + 96, toUint32(v10_1), true);
        }
        
        break;
      }
      case 'err': {
        const e = variant13.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var val12 = e;
        let enum12;
        switch (val12) {
          case "access": {
            enum12 = 0;
            break;
          }
          case "would-block": {
            enum12 = 1;
            break;
          }
          case "already": {
            enum12 = 2;
            break;
          }
          case "bad-descriptor": {
            enum12 = 3;
            break;
          }
          case "busy": {
            enum12 = 4;
            break;
          }
          case "deadlock": {
            enum12 = 5;
            break;
          }
          case "quota": {
            enum12 = 6;
            break;
          }
          case "exist": {
            enum12 = 7;
            break;
          }
          case "file-too-large": {
            enum12 = 8;
            break;
          }
          case "illegal-byte-sequence": {
            enum12 = 9;
            break;
          }
          case "in-progress": {
            enum12 = 10;
            break;
          }
          case "interrupted": {
            enum12 = 11;
            break;
          }
          case "invalid": {
            enum12 = 12;
            break;
          }
          case "io": {
            enum12 = 13;
            break;
          }
          case "is-directory": {
            enum12 = 14;
            break;
          }
          case "loop": {
            enum12 = 15;
            break;
          }
          case "too-many-links": {
            enum12 = 16;
            break;
          }
          case "message-size": {
            enum12 = 17;
            break;
          }
          case "name-too-long": {
            enum12 = 18;
            break;
          }
          case "no-device": {
            enum12 = 19;
            break;
          }
          case "no-entry": {
            enum12 = 20;
            break;
          }
          case "no-lock": {
            enum12 = 21;
            break;
          }
          case "insufficient-memory": {
            enum12 = 22;
            break;
          }
          case "insufficient-space": {
            enum12 = 23;
            break;
          }
          case "not-directory": {
            enum12 = 24;
            break;
          }
          case "not-empty": {
            enum12 = 25;
            break;
          }
          case "not-recoverable": {
            enum12 = 26;
            break;
          }
          case "unsupported": {
            enum12 = 27;
            break;
          }
          case "no-tty": {
            enum12 = 28;
            break;
          }
          case "no-such-device": {
            enum12 = 29;
            break;
          }
          case "overflow": {
            enum12 = 30;
            break;
          }
          case "not-permitted": {
            enum12 = 31;
            break;
          }
          case "pipe": {
            enum12 = 32;
            break;
          }
          case "read-only": {
            enum12 = 33;
            break;
          }
          case "invalid-seek": {
            enum12 = 34;
            break;
          }
          case "text-file-busy": {
            enum12 = 35;
            break;
          }
          case "cross-device": {
            enum12 = 36;
            break;
          }
          default: {
            if ((e) instanceof Error) {
              console.error(e);
            }
            
            throw new TypeError(`"${val12}" is not one of the cases of error-code`);
          }
        }
        dataView(memory0).setInt8(((arg1 >>> 0)) + 8, enum12, true);
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant13, valueType: typeof variant13});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:filesystem/types@0.2.12", function="[method]descriptor.stat"][Instruction::Return]', {
      funcName: '[method]descriptor.stat',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline23.fnName = 'wasi:filesystem/types@0.2.12#stat';
  
  const _trampoline24 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable1, handle1).rep;
    var rsc0 = captureTable1.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(OutputStream.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.check-write"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'checkWrite',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.checkWrite(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        dataView(memory0).setBigInt64(((arg1 >>> 0)) + 8, toUint64(e), true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var variant5 = e;
        switch (variant5.tag) {
          case 'last-operation-failed': {
            const e = variant5.val;
            dataView(memory0).setInt8(((arg1 >>> 0)) + 8, 0, true);
            
            if (!(e instanceof Error$1)) {
              throw new TypeError('Resource error: Not a valid \"Error\" resource.');
            }
            
            
            var handle4 = e[symbolRscHandle];
            if (!handle4) {
              
              const rep = (e[symbolRscRep] ?? ++captureCnt0) >>> 0;
              captureTable0.set(rep, e);
              handle4 = rscTableCreateOwn(handleTable0, rep);
            }
            
            dataView(memory0).setInt32(((arg1 >>> 0)) + 12, handle4, true);
            break;
          }
          case 'closed': {
            dataView(memory0).setInt8(((arg1 >>> 0)) + 8, 1, true);
            break;
          }
          default: {
            throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant5.tag)}\` (received \`${variant5}\`) specified for \`StreamError\``);
          }
        }
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.check-write"][Instruction::Return]', {
      funcName: '[method]output-stream.check-write',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline24.fnName = 'wasi:io/streams@0.2.12#checkWrite';
  
  const _trampoline25 = function(arg0, arg1, arg2, arg3) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable1, handle1).rep;
    var rsc0 = captureTable1.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(OutputStream.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    var ptr3 = (arg1 >>> 0) >>> 0;
    var len3 = arg2;
    if (ptr3 < 0 || len3 < 0 || len3 > 268435455 || ptr3 > memory0.buffer.byteLength || len3 > Math.floor((memory0.buffer.byteLength - ptr3) / 1)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
    if (ptr3 % 1 !== 0) throw new TypeError(`list pointer [${ptr3}] is not aligned to 1`);
    var result3 = new Uint8Array(memory0.buffer, ptr3, len3).slice();
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.write"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'write',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet4 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.write(result3), 0),
      })
      ;
      ret = hostRet4 !== null && typeof hostRet4 === 'object' && (hostRet4.tag === 'ok' || hostRet4.tag === 'err')
      ? hostRet4
      : { tag: 'ok', val: hostRet4};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant7 = ret;
    switch (variant7.tag) {
      case 'ok': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg3 >>> 0)) + 0, 0, true);
        
        break;
      }
      case 'err': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg3 >>> 0)) + 0, 1, true);
        var variant6 = e;
        switch (variant6.tag) {
          case 'last-operation-failed': {
            const e = variant6.val;
            dataView(memory0).setInt8(((arg3 >>> 0)) + 4, 0, true);
            
            if (!(e instanceof Error$1)) {
              throw new TypeError('Resource error: Not a valid \"Error\" resource.');
            }
            
            
            var handle5 = e[symbolRscHandle];
            if (!handle5) {
              
              const rep = (e[symbolRscRep] ?? ++captureCnt0) >>> 0;
              captureTable0.set(rep, e);
              handle5 = rscTableCreateOwn(handleTable0, rep);
            }
            
            dataView(memory0).setInt32(((arg3 >>> 0)) + 8, handle5, true);
            break;
          }
          case 'closed': {
            dataView(memory0).setInt8(((arg3 >>> 0)) + 4, 1, true);
            break;
          }
          default: {
            throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant6.tag)}\` (received \`${variant6}\`) specified for \`StreamError\``);
          }
        }
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant7, valueType: typeof variant7});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.write"][Instruction::Return]', {
      funcName: '[method]output-stream.write',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline25.fnName = 'wasi:io/streams@0.2.12#write';
  
  const _trampoline26 = function(arg0, arg1) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable1, handle1).rep;
    var rsc0 = captureTable1.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(OutputStream.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.blocking-flush"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'blockingFlush',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.blockingFlush(), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant6 = ret;
    switch (variant6.tag) {
      case 'ok': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 0, true);
        
        break;
      }
      case 'err': {
        const e = variant6.val;
        dataView(memory0).setInt8(((arg1 >>> 0)) + 0, 1, true);
        var variant5 = e;
        switch (variant5.tag) {
          case 'last-operation-failed': {
            const e = variant5.val;
            dataView(memory0).setInt8(((arg1 >>> 0)) + 4, 0, true);
            
            if (!(e instanceof Error$1)) {
              throw new TypeError('Resource error: Not a valid \"Error\" resource.');
            }
            
            
            var handle4 = e[symbolRscHandle];
            if (!handle4) {
              
              const rep = (e[symbolRscRep] ?? ++captureCnt0) >>> 0;
              captureTable0.set(rep, e);
              handle4 = rscTableCreateOwn(handleTable0, rep);
            }
            
            dataView(memory0).setInt32(((arg1 >>> 0)) + 8, handle4, true);
            break;
          }
          case 'closed': {
            dataView(memory0).setInt8(((arg1 >>> 0)) + 4, 1, true);
            break;
          }
          default: {
            throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant5.tag)}\` (received \`${variant5}\`) specified for \`StreamError\``);
          }
        }
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant6, valueType: typeof variant6});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.blocking-flush"][Instruction::Return]', {
      funcName: '[method]output-stream.blocking-flush',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline26.fnName = 'wasi:io/streams@0.2.12#blockingFlush';
  
  const _trampoline27 = function(arg0, arg1, arg2) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable2, handle1).rep;
    var rsc0 = captureTable2.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(InputStream.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]input-stream.blocking-read"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'blockingRead',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.blockingRead(BigInt.asUintN(64, BigInt(arg1))), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant7 = ret;
    switch (variant7.tag) {
      case 'ok': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 0, true);
        var val4 = e;
        var len4 = Array.isArray(val4) ? val4.length : val4.byteLength;
        var ptr4 = realloc0(0, 0, 1, len4 * 1);
        ptr4 >>>= 0;
        {
          const remaining = memory0.buffer.byteLength - ptr4;
          if (remaining < 0 || len4 > remaining) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
        }
        
        let valData4;
        const valLenBytes4 = len4 * 1;
        if (Array.isArray(val4)) {
          // Regular array likely containing numbers, write values to memory
          let offset = 0;
          const dv4 = new DataView(memory0.buffer);
          for (const v of val4) {
            _requireValidNumericPrimitive('u8', v);
            dv4.setUint8(ptr4+ offset, v, true);
            offset += 1;
          }
        } else {
          // TypedArray / ArrayBuffer-like, direct copy
          valData4 = new Uint8Array(val4.buffer || val4, val4.byteOffset, valLenBytes4);
          const out4 = new Uint8Array(memory0.buffer, ptr4, valLenBytes4);
          out4.set(valData4);
        }
        
        dataView(memory0).setUint32(((arg2 >>> 0)) + 8, len4, true);
        dataView(memory0).setUint32(((arg2 >>> 0)) + 4, ptr4, true);
        
        break;
      }
      case 'err': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 1, true);
        var variant6 = e;
        switch (variant6.tag) {
          case 'last-operation-failed': {
            const e = variant6.val;
            dataView(memory0).setInt8(((arg2 >>> 0)) + 4, 0, true);
            
            if (!(e instanceof Error$1)) {
              throw new TypeError('Resource error: Not a valid \"Error\" resource.');
            }
            
            
            var handle5 = e[symbolRscHandle];
            if (!handle5) {
              
              const rep = (e[symbolRscRep] ?? ++captureCnt0) >>> 0;
              captureTable0.set(rep, e);
              handle5 = rscTableCreateOwn(handleTable0, rep);
            }
            
            dataView(memory0).setInt32(((arg2 >>> 0)) + 8, handle5, true);
            break;
          }
          case 'closed': {
            dataView(memory0).setInt8(((arg2 >>> 0)) + 4, 1, true);
            break;
          }
          default: {
            throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant6.tag)}\` (received \`${variant6}\`) specified for \`StreamError\``);
          }
        }
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant7, valueType: typeof variant7});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]input-stream.blocking-read"][Instruction::Return]', {
      funcName: '[method]input-stream.blocking-read',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline27.fnName = 'wasi:io/streams@0.2.12#blockingRead';
  
  const _trampoline28 = function(arg0, arg1, arg2) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable2, handle1).rep;
    var rsc0 = captureTable2.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(InputStream.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]input-stream.read"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'read',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet3 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.read(BigInt.asUintN(64, BigInt(arg1))), 0),
      })
      ;
      ret = hostRet3 !== null && typeof hostRet3 === 'object' && (hostRet3.tag === 'ok' || hostRet3.tag === 'err')
      ? hostRet3
      : { tag: 'ok', val: hostRet3};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant7 = ret;
    switch (variant7.tag) {
      case 'ok': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 0, true);
        var val4 = e;
        var len4 = Array.isArray(val4) ? val4.length : val4.byteLength;
        var ptr4 = realloc0(0, 0, 1, len4 * 1);
        ptr4 >>>= 0;
        {
          const remaining = memory0.buffer.byteLength - ptr4;
          if (remaining < 0 || len4 > remaining) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
        }
        
        let valData4;
        const valLenBytes4 = len4 * 1;
        if (Array.isArray(val4)) {
          // Regular array likely containing numbers, write values to memory
          let offset = 0;
          const dv4 = new DataView(memory0.buffer);
          for (const v of val4) {
            _requireValidNumericPrimitive('u8', v);
            dv4.setUint8(ptr4+ offset, v, true);
            offset += 1;
          }
        } else {
          // TypedArray / ArrayBuffer-like, direct copy
          valData4 = new Uint8Array(val4.buffer || val4, val4.byteOffset, valLenBytes4);
          const out4 = new Uint8Array(memory0.buffer, ptr4, valLenBytes4);
          out4.set(valData4);
        }
        
        dataView(memory0).setUint32(((arg2 >>> 0)) + 8, len4, true);
        dataView(memory0).setUint32(((arg2 >>> 0)) + 4, ptr4, true);
        
        break;
      }
      case 'err': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg2 >>> 0)) + 0, 1, true);
        var variant6 = e;
        switch (variant6.tag) {
          case 'last-operation-failed': {
            const e = variant6.val;
            dataView(memory0).setInt8(((arg2 >>> 0)) + 4, 0, true);
            
            if (!(e instanceof Error$1)) {
              throw new TypeError('Resource error: Not a valid \"Error\" resource.');
            }
            
            
            var handle5 = e[symbolRscHandle];
            if (!handle5) {
              
              const rep = (e[symbolRscRep] ?? ++captureCnt0) >>> 0;
              captureTable0.set(rep, e);
              handle5 = rscTableCreateOwn(handleTable0, rep);
            }
            
            dataView(memory0).setInt32(((arg2 >>> 0)) + 8, handle5, true);
            break;
          }
          case 'closed': {
            dataView(memory0).setInt8(((arg2 >>> 0)) + 4, 1, true);
            break;
          }
          default: {
            throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant6.tag)}\` (received \`${variant6}\`) specified for \`StreamError\``);
          }
        }
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant7, valueType: typeof variant7});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]input-stream.read"][Instruction::Return]', {
      funcName: '[method]input-stream.read',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline28.fnName = 'wasi:io/streams@0.2.12#read';
  
  const _trampoline29 = function(arg0, arg1, arg2, arg3) {
    var handle1 = arg0;
    
    var rep2 = rscTableGet(handleTable1, handle1).rep;
    var rsc0 = captureTable1.get(rep2);
    if (!rsc0) {
      rsc0 = Object.create(OutputStream.prototype);
      Object.defineProperty(rsc0, symbolRscHandle, { writable: true, value: handle1});
      Object.defineProperty(rsc0, symbolRscRep, { writable: true, value: rep2});
      
    }
    
    curResourceBorrows.push(rsc0);
    var ptr3 = (arg1 >>> 0) >>> 0;
    var len3 = arg2;
    if (ptr3 < 0 || len3 < 0 || len3 > 268435455 || ptr3 > memory0.buffer.byteLength || len3 > Math.floor((memory0.buffer.byteLength - ptr3) / 1)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
    if (ptr3 % 1 !== 0) throw new TypeError(`list pointer [${ptr3}] is not aligned to 1`);
    var result3 = new Uint8Array(memory0.buffer, ptr3, len3).slice();
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.blocking-write-and-flush"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'blockingWriteAndFlush',
        
        callbackFnName: null,
        errHandling: 'result-catch-handler',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    try {
      const hostRet4 = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => rsc0.blockingWriteAndFlush(result3), 0),
      })
      ;
      ret = hostRet4 !== null && typeof hostRet4 === 'object' && (hostRet4.tag === 'ok' || hostRet4.tag === 'err')
      ? hostRet4
      : { tag: 'ok', val: hostRet4};
    } catch (e) {
      if (getOrCreateAsyncState(0).markTrapped(e)) { throw e; }
      ret = { tag: 'err', val: getErrorPayload(e) };
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    for (const entry of curResourceBorrows) {
      const rsc = entry.rsc ?? entry;
      if (entry.drop) {
        if (rsc[symbolRscHandle]) {
          entry.drop(rsc[symbolRscHandle]);
        }
      }
      rsc[symbolRscHandle] = undefined;
    }
    curResourceBorrows = [];
    var variant7 = ret;
    switch (variant7.tag) {
      case 'ok': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg3 >>> 0)) + 0, 0, true);
        
        break;
      }
      case 'err': {
        const e = variant7.val;
        dataView(memory0).setInt8(((arg3 >>> 0)) + 0, 1, true);
        var variant6 = e;
        switch (variant6.tag) {
          case 'last-operation-failed': {
            const e = variant6.val;
            dataView(memory0).setInt8(((arg3 >>> 0)) + 4, 0, true);
            
            if (!(e instanceof Error$1)) {
              throw new TypeError('Resource error: Not a valid \"Error\" resource.');
            }
            
            
            var handle5 = e[symbolRscHandle];
            if (!handle5) {
              
              const rep = (e[symbolRscRep] ?? ++captureCnt0) >>> 0;
              captureTable0.set(rep, e);
              handle5 = rscTableCreateOwn(handleTable0, rep);
            }
            
            dataView(memory0).setInt32(((arg3 >>> 0)) + 8, handle5, true);
            break;
          }
          case 'closed': {
            dataView(memory0).setInt8(((arg3 >>> 0)) + 4, 1, true);
            break;
          }
          default: {
            throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant6.tag)}\` (received \`${variant6}\`) specified for \`StreamError\``);
          }
        }
        
        break;
      }
      default: {
        DEBUG: _debugLog("ERROR: invalid value (expected result as object with 'tag' member)", { value: variant7, valueType: typeof variant7});
        throw new TypeError('invalid variant specified for result');
      }
    }
    DEBUG: _debugLog('[iface="wasi:io/streams@0.2.12", function="[method]output-stream.blocking-write-and-flush"][Instruction::Return]', {
      funcName: '[method]output-stream.blocking-write-and-flush',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline29.fnName = 'wasi:io/streams@0.2.12#blockingWriteAndFlush';
  
  const _trampoline30 = function(arg0) {
    DEBUG: _debugLog('[iface="wasi:cli/environment@0.2.12", function="get-environment"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getEnvironment',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getEnvironment(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    var vec3 = ret;
    var len3 = vec3.length;
    var result3 = realloc0(0, 0, 4, len3 * 16);
    result3 >>>= 0;
    if (result3 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
    {
      const remaining = memory0.buffer.byteLength - result3;
      if (remaining < 0 || len3 > Math.floor(remaining / 16)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
    }
    if (result3 < 0 || len3 < 0 || len3 > 16777215 || result3 > memory0.buffer.byteLength || len3 > Math.floor((memory0.buffer.byteLength - result3) / 16)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
    for (let i = 0; i < len3; i++) {
      const e = vec3[i];
      const base = result3 + i * 16;var [tuple0_0, tuple0_1] = e;
      
      var encodeRes = _utf8AllocateAndEncode(tuple0_0, realloc0, memory0);
      var ptr1= encodeRes.ptr;
      var len1 = encodeRes.len;
      
      dataView(memory0).setUint32((base) + 4, len1, true);
      dataView(memory0).setUint32((base) + 0, ptr1, true);
      
      var encodeRes = _utf8AllocateAndEncode(tuple0_1, realloc0, memory0);
      var ptr2= encodeRes.ptr;
      var len2 = encodeRes.len;
      
      dataView(memory0).setUint32((base) + 12, len2, true);
      dataView(memory0).setUint32((base) + 8, ptr2, true);
    }
    dataView(memory0).setUint32(((arg0 >>> 0)) + 4, len3, true);
    dataView(memory0).setUint32(((arg0 >>> 0)) + 0, result3, true);
    DEBUG: _debugLog('[iface="wasi:cli/environment@0.2.12", function="get-environment"][Instruction::Return]', {
      funcName: 'get-environment',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline30.fnName = 'wasi:cli/environment@0.2.12#getEnvironment';
  
  const _trampoline31 = function(arg0) {
    DEBUG: _debugLog('[iface="wasi:filesystem/preopens@0.2.12", function="get-directories"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getDirectories',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getDirectories(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    var vec3 = ret;
    var len3 = vec3.length;
    var result3 = realloc0(0, 0, 4, len3 * 12);
    result3 >>>= 0;
    if (result3 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
    {
      const remaining = memory0.buffer.byteLength - result3;
      if (remaining < 0 || len3 > Math.floor(remaining / 12)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
    }
    if (result3 < 0 || len3 < 0 || len3 > 22369621 || result3 > memory0.buffer.byteLength || len3 > Math.floor((memory0.buffer.byteLength - result3) / 12)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
    for (let i = 0; i < len3; i++) {
      const e = vec3[i];
      const base = result3 + i * 12;var [tuple0_0, tuple0_1] = e;
      
      if (!(tuple0_0 instanceof Descriptor)) {
        throw new TypeError('Resource error: Not a valid \"Descriptor\" resource.');
      }
      
      
      var handle1 = tuple0_0[symbolRscHandle];
      if (!handle1) {
        
        const rep = (tuple0_0[symbolRscRep] ?? ++captureCnt5) >>> 0;
        captureTable5.set(rep, tuple0_0);
        handle1 = rscTableCreateOwn(handleTable5, rep);
      }
      
      dataView(memory0).setInt32((base) + 0, handle1, true);
      
      var encodeRes = _utf8AllocateAndEncode(tuple0_1, realloc0, memory0);
      var ptr2= encodeRes.ptr;
      var len2 = encodeRes.len;
      
      dataView(memory0).setUint32((base) + 8, len2, true);
      dataView(memory0).setUint32((base) + 4, ptr2, true);
    }
    dataView(memory0).setUint32(((arg0 >>> 0)) + 4, len3, true);
    dataView(memory0).setUint32(((arg0 >>> 0)) + 0, result3, true);
    DEBUG: _debugLog('[iface="wasi:filesystem/preopens@0.2.12", function="get-directories"][Instruction::Return]', {
      funcName: 'get-directories',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline31.fnName = 'wasi:filesystem/preopens@0.2.12#getDirectories';
  
  const _trampoline32 = function(arg0, arg1) {
    DEBUG: _debugLog('[iface="wasi:random/random@0.2.12", function="get-random-bytes"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getRandomBytes',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getRandomBytes(BigInt.asUintN(64, BigInt(arg0))), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    var val0 = ret;
    var len0 = Array.isArray(val0) ? val0.length : val0.byteLength;
    var ptr0 = realloc0(0, 0, 1, len0 * 1);
    ptr0 >>>= 0;
    {
      const remaining = memory0.buffer.byteLength - ptr0;
      if (remaining < 0 || len0 > remaining) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
    }
    
    let valData0;
    const valLenBytes0 = len0 * 1;
    if (Array.isArray(val0)) {
      // Regular array likely containing numbers, write values to memory
      let offset = 0;
      const dv0 = new DataView(memory0.buffer);
      for (const v of val0) {
        _requireValidNumericPrimitive('u8', v);
        dv0.setUint8(ptr0+ offset, v, true);
        offset += 1;
      }
    } else {
      // TypedArray / ArrayBuffer-like, direct copy
      valData0 = new Uint8Array(val0.buffer || val0, val0.byteOffset, valLenBytes0);
      const out0 = new Uint8Array(memory0.buffer, ptr0, valLenBytes0);
      out0.set(valData0);
    }
    
    dataView(memory0).setUint32(((arg1 >>> 0)) + 4, len0, true);
    dataView(memory0).setUint32(((arg1 >>> 0)) + 0, ptr0, true);
    DEBUG: _debugLog('[iface="wasi:random/random@0.2.12", function="get-random-bytes"][Instruction::Return]', {
      funcName: 'get-random-bytes',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline32.fnName = 'wasi:random/random@0.2.12#getRandomBytes';
  const handleTable3 = [T_FLAG, 0];
  handleTable3._createdReps = new Set();
  handleTable3._componentIdx = 0;
  handleTable3._resourceKind = 'host-defined resource';
  handleTable3._resourcePeers = handleTable0._resourcePeers ??= [handleTable0];
  handleTable3._resourcePeers.push(handleTable3);
  
  const captureTable3 = new Map();
  let captureCnt3= 0;
  
  STORE_TRAP.resourceTables.push({ handles: handleTable3, captures: captureTable3 });
  HANDLE_TABLES[3] = handleTable3;
  
  const _trampoline33 = function(arg0) {
    DEBUG: _debugLog('[iface="wasi:cli/terminal-stdin@0.2.12", function="get-terminal-stdin"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getTerminalStdin',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getTerminalStdin(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    var variant1 = ret;
    if (variant1 === null || variant1=== undefined) {
      dataView(memory0).setInt8(((arg0 >>> 0)) + 0, 0, true);
    } else {
      const e = variant1;
      dataView(memory0).setInt8(((arg0 >>> 0)) + 0, 1, true);
      
      if (!(e instanceof TerminalInput)) {
        throw new TypeError('Resource error: Not a valid \"TerminalInput\" resource.');
      }
      
      
      var handle0 = e[symbolRscHandle];
      if (!handle0) {
        
        const rep = (e[symbolRscRep] ?? ++captureCnt3) >>> 0;
        captureTable3.set(rep, e);
        handle0 = rscTableCreateOwn(handleTable3, rep);
      }
      
      dataView(memory0).setInt32(((arg0 >>> 0)) + 4, handle0, true);
    }
    DEBUG: _debugLog('[iface="wasi:cli/terminal-stdin@0.2.12", function="get-terminal-stdin"][Instruction::Return]', {
      funcName: 'get-terminal-stdin',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline33.fnName = 'wasi:cli/terminal-stdin@0.2.12#getTerminalStdin';
  const handleTable4 = [T_FLAG, 0];
  handleTable4._createdReps = new Set();
  handleTable4._componentIdx = 0;
  handleTable4._resourceKind = 'host-defined resource';
  handleTable4._resourcePeers = handleTable0._resourcePeers ??= [handleTable0];
  handleTable4._resourcePeers.push(handleTable4);
  
  const captureTable4 = new Map();
  let captureCnt4= 0;
  
  STORE_TRAP.resourceTables.push({ handles: handleTable4, captures: captureTable4 });
  HANDLE_TABLES[4] = handleTable4;
  
  const _trampoline34 = function(arg0) {
    DEBUG: _debugLog('[iface="wasi:cli/terminal-stdout@0.2.12", function="get-terminal-stdout"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getTerminalStdout',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getTerminalStdout(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    var variant1 = ret;
    if (variant1 === null || variant1=== undefined) {
      dataView(memory0).setInt8(((arg0 >>> 0)) + 0, 0, true);
    } else {
      const e = variant1;
      dataView(memory0).setInt8(((arg0 >>> 0)) + 0, 1, true);
      
      if (!(e instanceof TerminalOutput)) {
        throw new TypeError('Resource error: Not a valid \"TerminalOutput\" resource.');
      }
      
      
      var handle0 = e[symbolRscHandle];
      if (!handle0) {
        
        const rep = (e[symbolRscRep] ?? ++captureCnt4) >>> 0;
        captureTable4.set(rep, e);
        handle0 = rscTableCreateOwn(handleTable4, rep);
      }
      
      dataView(memory0).setInt32(((arg0 >>> 0)) + 4, handle0, true);
    }
    DEBUG: _debugLog('[iface="wasi:cli/terminal-stdout@0.2.12", function="get-terminal-stdout"][Instruction::Return]', {
      funcName: 'get-terminal-stdout',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline34.fnName = 'wasi:cli/terminal-stdout@0.2.12#getTerminalStdout';
  
  const _trampoline35 = function(arg0) {
    DEBUG: _debugLog('[iface="wasi:cli/terminal-stderr@0.2.12", function="get-terminal-stderr"] [Instruction::CallInterface] (sync, @ enter)');
    const hostProvided = true;
    
    let parentTask;
    let task;
    let threadID;
    let subtask;
    
    const createTask = () => {
      ({ task, threadID } = createNewCurrentImplicitThread({
        componentIdx: -1,
        isAsync: false,
        entryFnName: 'getTerminalStderr',
        
        callbackFnName: null,
        errHandling: 'none',
        callingWasmExport: false,
      }));
    };
    
    taskCreation: {
      parentTask = getCurrentTask(
      0,
      _getGlobalCurrentThreadMeta(0)?.taskID,
      )?.task;
      
      if (!parentTask) {
        createTask();
        break taskCreation;
      }
      
      createTask();
      
      if (hostProvided) {
        subtask = parentTask.getLatestSubtask();
        if (!subtask) {
          throw new Error(`Missing subtask (in parent task [${parentTask.id()}]) for host import, has the import been lowered? (ensure asyncImports are set properly)`);
        }
        task.setParentSubtask(subtask);
      }
    }
    
    const started = task.enterSync();
    let ret;
    
    
    try {
      ret = _withGlobalCurrentThreadMeta({
        componentIdx: task.componentIdx(),
        taskID: task.id(),
        threadID,
        fn: () => _trackHostOperation(() => getTerminalStderr(), 0),
      })
      ;
    } catch (err) {
      
      DEBUG: _debugLog('[Instruction::CallInterface] error during sync call', {
        taskID: task.id(),
        subtaskID: task.getParentSubtask()?.id(),
        err,
      });
      getOrCreateAsyncState(0).markTrapped(err);
      task.setErrored(err);
      task.reject(err);
      task.exit();
      throw err;
      
    }
    
    getOrCreateAsyncState(0).throwIfInterrupted();
    var variant1 = ret;
    if (variant1 === null || variant1=== undefined) {
      dataView(memory0).setInt8(((arg0 >>> 0)) + 0, 0, true);
    } else {
      const e = variant1;
      dataView(memory0).setInt8(((arg0 >>> 0)) + 0, 1, true);
      
      if (!(e instanceof TerminalOutput)) {
        throw new TypeError('Resource error: Not a valid \"TerminalOutput\" resource.');
      }
      
      
      var handle0 = e[symbolRscHandle];
      if (!handle0) {
        
        const rep = (e[symbolRscRep] ?? ++captureCnt4) >>> 0;
        captureTable4.set(rep, e);
        handle0 = rscTableCreateOwn(handleTable4, rep);
      }
      
      dataView(memory0).setInt32(((arg0 >>> 0)) + 4, handle0, true);
    }
    DEBUG: _debugLog('[iface="wasi:cli/terminal-stderr@0.2.12", function="get-terminal-stderr"][Instruction::Return]', {
      funcName: 'get-terminal-stderr',
      paramCount: 0,
      async: false,
      postReturn: false
    });
    task.resolve([ret]);
    task.exit();
  }
  _trampoline35.fnName = 'wasi:cli/terminal-stderr@0.2.12#getTerminalStderr';
  let exports3;
  let realloc1;
  let realloc1Async;
  let postReturn0;
  let postReturn0Async;
  let postReturn1;
  let postReturn1Async;
  let postReturn2;
  let postReturn2Async;
  let postReturn3;
  let postReturn3Async;
  let postReturn4;
  let postReturn4Async;
  let exports1Generate;
  
  function generate(arg0, arg1) {
    
    const hostProvided = false;
    getOrCreateAsyncState(0).throwIfTrapped();
    
    // The implicit thread is indexed once the task enters.
    const { task } = createNewCurrentImplicitThread({
      componentIdx: 0,
      isAsync: false,
      isManualAsync: false,
      preserveFutureResult: false,
      entryFnName: 'exports1Generate',
      
      callbackFnName: null,
      errHandling: 'throw-result-err',
      callingWasmExport: true,
      stringEncoding: 'utf8',
      indexOnEntry: true,
    });
    
    task.setCalleeIsAsync(false);
    task.setFuncTypeIsAsync(false);
    task.setReturnResultTypeIdx(38);
    const started = task.enterSync();
    const threadID = task.defaultThread().id();
    CURRENT_TASK_MAY_BLOCK.value = task.mayBlock() ? 1 : 0;
    task.setReturnMemoryIdx(0);
    task.setReturnMemory((() => memory0)());
    task.setLiftMemory((() => memory0)() ?? null);
    
    return _withGlobalCurrentThreadMeta({
      taskID: task.id(),
      threadID,
      componentIdx: task.componentIdx(),
      fn: () => {
        try {
          
          var ptr0 = realloc1(0, 0, 4, 140);
          var val1 = arg0;
          var len1 = Array.isArray(val1) ? val1.length : val1.byteLength;
          var ptr1 = realloc1(0, 0, 1, len1 * 1);
          ptr1 >>>= 0;
          {
            const remaining = memory0.buffer.byteLength - ptr1;
            if (remaining < 0 || len1 > remaining) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
          }
          
          let valData1;
          const valLenBytes1 = len1 * 1;
          if (Array.isArray(val1)) {
            // Regular array likely containing numbers, write values to memory
            let offset = 0;
            const dv1 = new DataView(memory0.buffer);
            for (const v of val1) {
              _requireValidNumericPrimitive('u8', v);
              dv1.setUint8(ptr1+ offset, v, true);
              offset += 1;
            }
          } else {
            // TypedArray / ArrayBuffer-like, direct copy
            valData1 = new Uint8Array(val1.buffer || val1, val1.byteOffset, valLenBytes1);
            const out1 = new Uint8Array(memory0.buffer, ptr1, valLenBytes1);
            out1.set(valData1);
          }
          
          dataView(memory0).setUint32((ptr0) + 4, len1, true);
          dataView(memory0).setUint32((ptr0) + 0, ptr1, true);
          var {name: v2_0, noTypescript: v2_1, instantiation: v2_2, importBindings: v2_3, map: v2_4, compat: v2_5, noNodejsCompat: v2_6, base64Cutoff: v2_7, tlaCompat: v2_8, validLiftingOptimization: v2_9, tracing: v2_10, callTracking: v2_11, noComponentErrorWrapping: v2_12, noNamespacedExports: v2_13, guest: v2_14, multiMemory: v2_15, bindgenEnableWasmExnref: v2_16, asyncMode: v2_17, strict: v2_18, perfStringsSkipCopyUtf8Validation: v2_19, perfStringsSkipCopyUtf16Validation: v2_20, perfSyncFastPath: v2_21, cmRuntimeEsModule: v2_22, cmRuntimeSyncImports: v2_23, cmRuntimeTarget: v2_24, runtimeProfile: v2_25, flagsAsBigint: v2_26, variantsInlineCases: v2_27, useNamespaceObjects: v2_28, enumValuesScreamingSnakeCase: v2_29, optionalResultPayloads: v2_30, nominalResources: v2_31, asyncImportsMayReturnSync: v2_32, typedErrorClasses: v2_33, separateInterfaceTypes: v2_34, asmjs: v2_35, emitConditionalSuspendingWasm: v2_36 } = arg1;
          
          var encodeRes = _utf8AllocateAndEncode(v2_0, realloc1, memory0);
          var ptr3= encodeRes.ptr;
          var len3 = encodeRes.len;
          
          dataView(memory0).setUint32((ptr0) + 12, len3, true);
          dataView(memory0).setUint32((ptr0) + 8, ptr3, true);
          var variant4 = v2_1;
          if (variant4 === null || variant4=== undefined) {
            dataView(memory0).setInt8((ptr0) + 16, 0, true);
          } else {
            const e = variant4;
            dataView(memory0).setInt8((ptr0) + 16, 1, true);
            dataView(memory0).setInt8((ptr0) + 17, e ? 1 : 0, true);
          }
          var variant6 = v2_2;
          if (variant6 === null || variant6=== undefined) {
            dataView(memory0).setInt8((ptr0) + 18, 0, true);
          } else {
            const e = variant6;
            dataView(memory0).setInt8((ptr0) + 18, 1, true);
            var variant5 = e;
            switch (variant5.tag) {
              case 'async': {
                dataView(memory0).setInt8((ptr0) + 19, 0, true);
                break;
              }
              case 'sync': {
                dataView(memory0).setInt8((ptr0) + 19, 1, true);
                break;
              }
              default: {
                throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant5.tag)}\` (received \`${variant5}\`) specified for \`InstantiationMode\``);
              }
            }
          }
          var variant8 = v2_3;
          if (variant8 === null || variant8=== undefined) {
            dataView(memory0).setInt8((ptr0) + 20, 0, true);
          } else {
            const e = variant8;
            dataView(memory0).setInt8((ptr0) + 20, 1, true);
            var variant7 = e;
            switch (variant7.tag) {
              case 'js': {
                dataView(memory0).setInt8((ptr0) + 21, 0, true);
                break;
              }
              case 'hybrid': {
                dataView(memory0).setInt8((ptr0) + 21, 1, true);
                break;
              }
              case 'optimized': {
                dataView(memory0).setInt8((ptr0) + 21, 2, true);
                break;
              }
              case 'direct-optimized': {
                dataView(memory0).setInt8((ptr0) + 21, 3, true);
                break;
              }
              default: {
                throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant7.tag)}\` (received \`${variant7}\`) specified for \`BindingsMode\``);
              }
            }
          }
          var variant13 = v2_4;
          if (variant13 === null || variant13=== undefined) {
            dataView(memory0).setInt8((ptr0) + 24, 0, true);
          } else {
            const e = variant13;
            dataView(memory0).setInt8((ptr0) + 24, 1, true);
            var vec12 = e;
            var len12 = vec12.length;
            var result12 = realloc1(0, 0, 4, len12 * 16);
            result12 >>>= 0;
            if (result12 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
            {
              const remaining = memory0.buffer.byteLength - result12;
              if (remaining < 0 || len12 > Math.floor(remaining / 16)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
            }
            if (result12 < 0 || len12 < 0 || len12 > 16777215 || result12 > memory0.buffer.byteLength || len12 > Math.floor((memory0.buffer.byteLength - result12) / 16)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
            for (let i = 0; i < len12; i++) {
              const e = vec12[i];
              const base = result12 + i * 16;var [tuple9_0, tuple9_1] = e;
              
              var encodeRes = _utf8AllocateAndEncode(tuple9_0, realloc1, memory0);
              var ptr10= encodeRes.ptr;
              var len10 = encodeRes.len;
              
              dataView(memory0).setUint32((base) + 4, len10, true);
              dataView(memory0).setUint32((base) + 0, ptr10, true);
              
              var encodeRes = _utf8AllocateAndEncode(tuple9_1, realloc1, memory0);
              var ptr11= encodeRes.ptr;
              var len11 = encodeRes.len;
              
              dataView(memory0).setUint32((base) + 12, len11, true);
              dataView(memory0).setUint32((base) + 8, ptr11, true);
            }
            dataView(memory0).setUint32((ptr0) + 32, len12, true);
            dataView(memory0).setUint32((ptr0) + 28, result12, true);
          }
          var variant14 = v2_5;
          if (variant14 === null || variant14=== undefined) {
            dataView(memory0).setInt8((ptr0) + 36, 0, true);
          } else {
            const e = variant14;
            dataView(memory0).setInt8((ptr0) + 36, 1, true);
            dataView(memory0).setInt8((ptr0) + 37, e ? 1 : 0, true);
          }
          var variant15 = v2_6;
          if (variant15 === null || variant15=== undefined) {
            dataView(memory0).setInt8((ptr0) + 38, 0, true);
          } else {
            const e = variant15;
            dataView(memory0).setInt8((ptr0) + 38, 1, true);
            dataView(memory0).setInt8((ptr0) + 39, e ? 1 : 0, true);
          }
          var variant16 = v2_7;
          if (variant16 === null || variant16=== undefined) {
            dataView(memory0).setInt8((ptr0) + 40, 0, true);
          } else {
            const e = variant16;
            dataView(memory0).setInt8((ptr0) + 40, 1, true);
            dataView(memory0).setInt32((ptr0) + 44, toUint32(e), true);
          }
          var variant17 = v2_8;
          if (variant17 === null || variant17=== undefined) {
            dataView(memory0).setInt8((ptr0) + 48, 0, true);
          } else {
            const e = variant17;
            dataView(memory0).setInt8((ptr0) + 48, 1, true);
            dataView(memory0).setInt8((ptr0) + 49, e ? 1 : 0, true);
          }
          var variant18 = v2_9;
          if (variant18 === null || variant18=== undefined) {
            dataView(memory0).setInt8((ptr0) + 50, 0, true);
          } else {
            const e = variant18;
            dataView(memory0).setInt8((ptr0) + 50, 1, true);
            dataView(memory0).setInt8((ptr0) + 51, e ? 1 : 0, true);
          }
          var variant19 = v2_10;
          if (variant19 === null || variant19=== undefined) {
            dataView(memory0).setInt8((ptr0) + 52, 0, true);
          } else {
            const e = variant19;
            dataView(memory0).setInt8((ptr0) + 52, 1, true);
            dataView(memory0).setInt8((ptr0) + 53, e ? 1 : 0, true);
          }
          var variant20 = v2_11;
          if (variant20 === null || variant20=== undefined) {
            dataView(memory0).setInt8((ptr0) + 54, 0, true);
          } else {
            const e = variant20;
            dataView(memory0).setInt8((ptr0) + 54, 1, true);
            dataView(memory0).setInt8((ptr0) + 55, e ? 1 : 0, true);
          }
          var variant21 = v2_12;
          if (variant21 === null || variant21=== undefined) {
            dataView(memory0).setInt8((ptr0) + 56, 0, true);
          } else {
            const e = variant21;
            dataView(memory0).setInt8((ptr0) + 56, 1, true);
            dataView(memory0).setInt8((ptr0) + 57, e ? 1 : 0, true);
          }
          var variant22 = v2_13;
          if (variant22 === null || variant22=== undefined) {
            dataView(memory0).setInt8((ptr0) + 58, 0, true);
          } else {
            const e = variant22;
            dataView(memory0).setInt8((ptr0) + 58, 1, true);
            dataView(memory0).setInt8((ptr0) + 59, e ? 1 : 0, true);
          }
          var variant23 = v2_14;
          if (variant23 === null || variant23=== undefined) {
            dataView(memory0).setInt8((ptr0) + 60, 0, true);
          } else {
            const e = variant23;
            dataView(memory0).setInt8((ptr0) + 60, 1, true);
            dataView(memory0).setInt8((ptr0) + 61, e ? 1 : 0, true);
          }
          var variant24 = v2_15;
          if (variant24 === null || variant24=== undefined) {
            dataView(memory0).setInt8((ptr0) + 62, 0, true);
          } else {
            const e = variant24;
            dataView(memory0).setInt8((ptr0) + 62, 1, true);
            dataView(memory0).setInt8((ptr0) + 63, e ? 1 : 0, true);
          }
          var variant25 = v2_16;
          if (variant25 === null || variant25=== undefined) {
            dataView(memory0).setInt8((ptr0) + 64, 0, true);
          } else {
            const e = variant25;
            dataView(memory0).setInt8((ptr0) + 64, 1, true);
            dataView(memory0).setInt8((ptr0) + 65, e ? 1 : 0, true);
          }
          var variant32 = v2_17;
          if (variant32 === null || variant32=== undefined) {
            dataView(memory0).setInt8((ptr0) + 68, 0, true);
          } else {
            const e = variant32;
            dataView(memory0).setInt8((ptr0) + 68, 1, true);
            var variant31 = e;
            switch (variant31.tag) {
              case 'sync': {
                dataView(memory0).setInt8((ptr0) + 72, 0, true);
                break;
              }
              case 'jspi': {
                const e = variant31.val;
                dataView(memory0).setInt8((ptr0) + 72, 1, true);
                var {imports: v26_0, exports: v26_1 } = e;
                var vec28 = v26_0;
                var len28 = vec28.length;
                var result28 = realloc1(0, 0, 4, len28 * 8);
                result28 >>>= 0;
                if (result28 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
                {
                  const remaining = memory0.buffer.byteLength - result28;
                  if (remaining < 0 || len28 > Math.floor(remaining / 8)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
                }
                if (result28 < 0 || len28 < 0 || len28 > 33554431 || result28 > memory0.buffer.byteLength || len28 > Math.floor((memory0.buffer.byteLength - result28) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
                for (let i = 0; i < len28; i++) {
                  const e = vec28[i];
                  const base = result28 + i * 8;
                  var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
                  var ptr27= encodeRes.ptr;
                  var len27 = encodeRes.len;
                  
                  dataView(memory0).setUint32((base) + 4, len27, true);
                  dataView(memory0).setUint32((base) + 0, ptr27, true);
                }
                dataView(memory0).setUint32((ptr0) + 80, len28, true);
                dataView(memory0).setUint32((ptr0) + 76, result28, true);
                var vec30 = v26_1;
                var len30 = vec30.length;
                var result30 = realloc1(0, 0, 4, len30 * 8);
                result30 >>>= 0;
                if (result30 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
                {
                  const remaining = memory0.buffer.byteLength - result30;
                  if (remaining < 0 || len30 > Math.floor(remaining / 8)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
                }
                if (result30 < 0 || len30 < 0 || len30 > 33554431 || result30 > memory0.buffer.byteLength || len30 > Math.floor((memory0.buffer.byteLength - result30) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
                for (let i = 0; i < len30; i++) {
                  const e = vec30[i];
                  const base = result30 + i * 8;
                  var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
                  var ptr29= encodeRes.ptr;
                  var len29 = encodeRes.len;
                  
                  dataView(memory0).setUint32((base) + 4, len29, true);
                  dataView(memory0).setUint32((base) + 0, ptr29, true);
                }
                dataView(memory0).setUint32((ptr0) + 88, len30, true);
                dataView(memory0).setUint32((ptr0) + 84, result30, true);
                break;
              }
              default: {
                throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant31.tag)}\` (received \`${variant31}\`) specified for \`AsyncMode\``);
              }
            }
          }
          var variant33 = v2_18;
          if (variant33 === null || variant33=== undefined) {
            dataView(memory0).setInt8((ptr0) + 92, 0, true);
          } else {
            const e = variant33;
            dataView(memory0).setInt8((ptr0) + 92, 1, true);
            dataView(memory0).setInt8((ptr0) + 93, e ? 1 : 0, true);
          }
          var variant34 = v2_19;
          if (variant34 === null || variant34=== undefined) {
            dataView(memory0).setInt8((ptr0) + 94, 0, true);
          } else {
            const e = variant34;
            dataView(memory0).setInt8((ptr0) + 94, 1, true);
            dataView(memory0).setInt8((ptr0) + 95, e ? 1 : 0, true);
          }
          var variant35 = v2_20;
          if (variant35 === null || variant35=== undefined) {
            dataView(memory0).setInt8((ptr0) + 96, 0, true);
          } else {
            const e = variant35;
            dataView(memory0).setInt8((ptr0) + 96, 1, true);
            dataView(memory0).setInt8((ptr0) + 97, e ? 1 : 0, true);
          }
          var variant36 = v2_21;
          if (variant36 === null || variant36=== undefined) {
            dataView(memory0).setInt8((ptr0) + 98, 0, true);
          } else {
            const e = variant36;
            dataView(memory0).setInt8((ptr0) + 98, 1, true);
            dataView(memory0).setInt8((ptr0) + 99, e ? 1 : 0, true);
          }
          var variant38 = v2_22;
          if (variant38 === null || variant38=== undefined) {
            dataView(memory0).setInt8((ptr0) + 100, 0, true);
          } else {
            const e = variant38;
            dataView(memory0).setInt8((ptr0) + 100, 1, true);
            
            var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
            var ptr37= encodeRes.ptr;
            var len37 = encodeRes.len;
            
            dataView(memory0).setUint32((ptr0) + 108, len37, true);
            dataView(memory0).setUint32((ptr0) + 104, ptr37, true);
          }
          var variant39 = v2_23;
          if (variant39 === null || variant39=== undefined) {
            dataView(memory0).setInt8((ptr0) + 112, 0, true);
          } else {
            const e = variant39;
            dataView(memory0).setInt8((ptr0) + 112, 1, true);
            dataView(memory0).setInt8((ptr0) + 113, e ? 1 : 0, true);
          }
          var variant41 = v2_24;
          if (variant41 === null || variant41=== undefined) {
            dataView(memory0).setInt8((ptr0) + 114, 0, true);
          } else {
            const e = variant41;
            dataView(memory0).setInt8((ptr0) + 114, 1, true);
            var val40 = e;
            let enum40;
            switch (val40) {
              case "current": {
                enum40 = 0;
                break;
              }
              case "compatible": {
                enum40 = 1;
                break;
              }
              default: {
                if ((e) instanceof Error) {
                  console.error(e);
                }
                
                throw new TypeError(`"${val40}" is not one of the cases of runtime-target`);
              }
            }
            dataView(memory0).setInt8((ptr0) + 115, enum40, true);
          }
          var variant43 = v2_25;
          if (variant43 === null || variant43=== undefined) {
            dataView(memory0).setInt8((ptr0) + 116, 0, true);
          } else {
            const e = variant43;
            dataView(memory0).setInt8((ptr0) + 116, 1, true);
            var val42 = e;
            let enum42;
            switch (val42) {
              case "checked": {
                enum42 = 0;
                break;
              }
              case "debug": {
                enum42 = 1;
                break;
              }
              default: {
                if ((e) instanceof Error) {
                  console.error(e);
                }
                
                throw new TypeError(`"${val42}" is not one of the cases of runtime-profile`);
              }
            }
            dataView(memory0).setInt8((ptr0) + 117, enum42, true);
          }
          var variant44 = v2_26;
          if (variant44 === null || variant44=== undefined) {
            dataView(memory0).setInt8((ptr0) + 118, 0, true);
          } else {
            const e = variant44;
            dataView(memory0).setInt8((ptr0) + 118, 1, true);
            dataView(memory0).setInt8((ptr0) + 119, e ? 1 : 0, true);
          }
          var variant45 = v2_27;
          if (variant45 === null || variant45=== undefined) {
            dataView(memory0).setInt8((ptr0) + 120, 0, true);
          } else {
            const e = variant45;
            dataView(memory0).setInt8((ptr0) + 120, 1, true);
            dataView(memory0).setInt8((ptr0) + 121, e ? 1 : 0, true);
          }
          var variant46 = v2_28;
          if (variant46 === null || variant46=== undefined) {
            dataView(memory0).setInt8((ptr0) + 122, 0, true);
          } else {
            const e = variant46;
            dataView(memory0).setInt8((ptr0) + 122, 1, true);
            dataView(memory0).setInt8((ptr0) + 123, e ? 1 : 0, true);
          }
          var variant47 = v2_29;
          if (variant47 === null || variant47=== undefined) {
            dataView(memory0).setInt8((ptr0) + 124, 0, true);
          } else {
            const e = variant47;
            dataView(memory0).setInt8((ptr0) + 124, 1, true);
            dataView(memory0).setInt8((ptr0) + 125, e ? 1 : 0, true);
          }
          var variant48 = v2_30;
          if (variant48 === null || variant48=== undefined) {
            dataView(memory0).setInt8((ptr0) + 126, 0, true);
          } else {
            const e = variant48;
            dataView(memory0).setInt8((ptr0) + 126, 1, true);
            dataView(memory0).setInt8((ptr0) + 127, e ? 1 : 0, true);
          }
          var variant49 = v2_31;
          if (variant49 === null || variant49=== undefined) {
            dataView(memory0).setInt8((ptr0) + 128, 0, true);
          } else {
            const e = variant49;
            dataView(memory0).setInt8((ptr0) + 128, 1, true);
            dataView(memory0).setInt8((ptr0) + 129, e ? 1 : 0, true);
          }
          var variant50 = v2_32;
          if (variant50 === null || variant50=== undefined) {
            dataView(memory0).setInt8((ptr0) + 130, 0, true);
          } else {
            const e = variant50;
            dataView(memory0).setInt8((ptr0) + 130, 1, true);
            dataView(memory0).setInt8((ptr0) + 131, e ? 1 : 0, true);
          }
          var variant51 = v2_33;
          if (variant51 === null || variant51=== undefined) {
            dataView(memory0).setInt8((ptr0) + 132, 0, true);
          } else {
            const e = variant51;
            dataView(memory0).setInt8((ptr0) + 132, 1, true);
            dataView(memory0).setInt8((ptr0) + 133, e ? 1 : 0, true);
          }
          var variant52 = v2_34;
          if (variant52 === null || variant52=== undefined) {
            dataView(memory0).setInt8((ptr0) + 134, 0, true);
          } else {
            const e = variant52;
            dataView(memory0).setInt8((ptr0) + 134, 1, true);
            dataView(memory0).setInt8((ptr0) + 135, e ? 1 : 0, true);
          }
          var variant53 = v2_35;
          if (variant53 === null || variant53=== undefined) {
            dataView(memory0).setInt8((ptr0) + 136, 0, true);
          } else {
            const e = variant53;
            dataView(memory0).setInt8((ptr0) + 136, 1, true);
            dataView(memory0).setInt8((ptr0) + 137, e ? 1 : 0, true);
          }
          var variant54 = v2_36;
          if (variant54 === null || variant54=== undefined) {
            dataView(memory0).setInt8((ptr0) + 138, 0, true);
          } else {
            const e = variant54;
            dataView(memory0).setInt8((ptr0) + 138, 1, true);
            dataView(memory0).setInt8((ptr0) + 139, e ? 1 : 0, true);
          }
          DEBUG: _debugLog('[iface="generate", function="generate"][Instruction::CallWasm] enter', {
            funcName: 'generate',
            paramCount: 1,
            async: false,
            postReturn: true,
          });
          
          let ret;
          
          try {
            ret =  exports1Generate(ptr0);
          } catch (err) {
            
            DEBUG: _debugLog('[Instruction::CallWasm] error during sync call', {
              taskID: task.id(),
              err,
            });
            if (typeof WebAssembly.Exception === 'function' && err instanceof WebAssembly.Exception) {
              err = new WebAssemblyRuntimeError("wasm trap: uncaught exception propagated out of component", { cause: err });
            }
            getOrCreateAsyncState(0).markTrapped(err);
            task.setErrored(err);
            task.reject(err);
            task.exit();
            throw err;
            
          }
          task.endInitialInvocation();
          
          let variant70;
          switch (dataView(memory0).getUint8(((ret >>> 0)) + 0, true)) {
            case 0: {
              var len57 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true);
              var base57 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              if (base57 < 0 || len57 < 0 || len57 > 16777215 || base57 > memory0.buffer.byteLength || len57 > Math.floor((memory0.buffer.byteLength - base57) / 16)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (base57 % 4 !== 0) throw new TypeError(`list pointer [${base57}] is not aligned to 4`);
              var result57 = [];
              for (let i = 0; i < len57; i++) {
                const base = base57 + i * 16;
                var ptr55 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len55 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer55 = memory0.buffer;
                if (ptr55 + len55 * 1 > buffer55.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result55 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer55, ptr55, len55));
                var ptr56 = dataView(memory0).getUint32((base) + 8, true) >>> 0;
                var len56 = dataView(memory0).getUint32((base) + 12, true);
                if (ptr56 < 0 || len56 < 0 || len56 > 268435455 || ptr56 > memory0.buffer.byteLength || len56 > Math.floor((memory0.buffer.byteLength - ptr56) / 1)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
                if (ptr56 % 1 !== 0) throw new TypeError(`list pointer [${ptr56}] is not aligned to 1`);
                var result56 = new Uint8Array(memory0.buffer, ptr56, len56).slice();
                result57.push([result55, result56]);
              }
              var len59 = dataView(memory0).getUint32(((ret >>> 0)) + 16, true);
              var base59 = dataView(memory0).getUint32(((ret >>> 0)) + 12, true) >>> 0;
              if (base59 < 0 || len59 < 0 || len59 > 33554431 || base59 > memory0.buffer.byteLength || len59 > Math.floor((memory0.buffer.byteLength - base59) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (base59 % 4 !== 0) throw new TypeError(`list pointer [${base59}] is not aligned to 4`);
              var result59 = [];
              for (let i = 0; i < len59; i++) {
                const base = base59 + i * 8;
                var ptr58 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len58 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer58 = memory0.buffer;
                if (ptr58 + len58 * 1 > buffer58.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result58 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer58, ptr58, len58));
                result59.push(result58);
              }
              var len62 = dataView(memory0).getUint32(((ret >>> 0)) + 24, true);
              var base62 = dataView(memory0).getUint32(((ret >>> 0)) + 20, true) >>> 0;
              if (base62 < 0 || len62 < 0 || len62 > 22369621 || base62 > memory0.buffer.byteLength || len62 > Math.floor((memory0.buffer.byteLength - base62) / 12)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (base62 % 4 !== 0) throw new TypeError(`list pointer [${base62}] is not aligned to 4`);
              var result62 = [];
              for (let i = 0; i < len62; i++) {
                const base = base62 + i * 12;
                var ptr60 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len60 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer60 = memory0.buffer;
                if (ptr60 + len60 * 1 > buffer60.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result60 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer60, ptr60, len60));
                let enum61;
                switch (dataView(memory0).getUint8((base) + 8, true)) {
                  case 0: {
                    enum61 = 'function';
                    break;
                  }
                  case 1: {
                    enum61 = 'instance';
                    break;
                  }
                  default: {
                    throw new TypeError('invalid discriminant specified for ExportType');
                  }
                }
                result62.push([result60, enum61]);
              }
              let variant64;
              switch (dataView(memory0).getUint8(((ret >>> 0)) + 28, true)) {
                case 0: {
                  variant64 = undefined;
                  break;
                }
                case 1: {
                  var ptr63 = dataView(memory0).getUint32(((ret >>> 0)) + 32, true) >>> 0;
                  var len63 = dataView(memory0).getUint32(((ret >>> 0)) + 36, true) >>> 0;
                  
                  var buffer63 = memory0.buffer;
                  if (ptr63 + len63 * 1 > buffer63.byteLength) {
                    throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                  }
                  
                  var result63 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer63, ptr63, len63));
                  variant64 = result63;
                  break;
                }
                default: {
                  throw new TypeError('invalid variant discriminant for option');
                }
              }
              let variant66;
              switch (dataView(memory0).getUint8(((ret >>> 0)) + 40, true)) {
                case 0: {
                  variant66 = undefined;
                  break;
                }
                case 1: {
                  var ptr65 = dataView(memory0).getUint32(((ret >>> 0)) + 44, true) >>> 0;
                  var len65 = dataView(memory0).getUint32(((ret >>> 0)) + 48, true) >>> 0;
                  
                  var buffer65 = memory0.buffer;
                  if (ptr65 + len65 * 1 > buffer65.byteLength) {
                    throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                  }
                  
                  var result65 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer65, ptr65, len65));
                  variant66 = result65;
                  break;
                }
                default: {
                  throw new TypeError('invalid variant discriminant for option');
                }
              }
              var len68 = dataView(memory0).getUint32(((ret >>> 0)) + 56, true);
              var base68 = dataView(memory0).getUint32(((ret >>> 0)) + 52, true) >>> 0;
              if (base68 < 0 || len68 < 0 || len68 > 16777215 || base68 > memory0.buffer.byteLength || len68 > Math.floor((memory0.buffer.byteLength - base68) / 16)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (base68 % 4 !== 0) throw new TypeError(`list pointer [${base68}] is not aligned to 4`);
              var result68 = [];
              for (let i = 0; i < len68; i++) {
                const base = base68 + i * 16;
                var ptr67 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len67 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer67 = memory0.buffer;
                if (ptr67 + len67 * 1 > buffer67.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result67 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer67, ptr67, len67));
                result68.push([result67, {
                  offset: dataView(memory0).getInt32((base) + 8, true) >>> 0,
                  length: dataView(memory0).getInt32((base) + 12, true) >>> 0,
                }]);
              }
              variant70= {
                tag: 'ok',
                val: {
                  files: result57,
                  imports: result59,
                  exports: result62,
                  syncFastPathBlocker: variant64,
                  jspiRequirement: variant66,
                  inputFiles: result68,
                }
              };
              break;
            }
            case 1: {
              var ptr69 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              var len69 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
              
              var buffer69 = memory0.buffer;
              if (ptr69 + len69 * 1 > buffer69.byteLength) {
                throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
              }
              
              var result69 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer69, ptr69, len69));
              variant70= {
                tag: 'err',
                val: result69
              };
              break;
            }
            default: {
              throw new TypeError('invalid variant discriminant for expected');
            }
          }
          DEBUG: _debugLog('[iface="generate", function="generate"][Instruction::Return]', {
            funcName: 'generate',
            paramCount: 1,
            async: false,
            postReturn: true
          });
          const retCopy = variant70;
          task.resolve([retCopy]);
          
          try {
            postReturn0(ret);
          } catch (err) {
            err = _postReturnTrap(0, err);
            // Cleanup can fail after the result was recorded.
            task.reject(err);
            throw err;
          }
          task.exit();
          
          
          
          if (typeof retCopy === 'object' && retCopy.tag === 'err') {
            throw new ComponentError(retCopy.val);
          }
          return retCopy.val;
          
          
        } catch (err) {
          if (!task.isResolvedState()) {
            task.setErrored(err);
            task.reject(err);
          }
          if (!task.isExited()) { task.exit({ skipExclusiveLockCheck: true }); }
          throw err;
        }
      },
    });
    
  }
  let exports1GenerateTypes;
  
  function generateTypes(arg0, arg1) {
    
    const hostProvided = false;
    getOrCreateAsyncState(0).throwIfTrapped();
    
    // The implicit thread is indexed once the task enters.
    const { task } = createNewCurrentImplicitThread({
      componentIdx: 0,
      isAsync: false,
      isManualAsync: false,
      preserveFutureResult: false,
      entryFnName: 'exports1GenerateTypes',
      
      callbackFnName: null,
      errHandling: 'throw-result-err',
      callingWasmExport: true,
      stringEncoding: 'utf8',
      indexOnEntry: true,
    });
    
    task.setCalleeIsAsync(false);
    task.setFuncTypeIsAsync(false);
    task.setReturnResultTypeIdx(40);
    const started = task.enterSync();
    const threadID = task.defaultThread().id();
    CURRENT_TASK_MAY_BLOCK.value = task.mayBlock() ? 1 : 0;
    task.setReturnMemoryIdx(0);
    task.setReturnMemory((() => memory0)());
    task.setLiftMemory((() => memory0)() ?? null);
    
    return _withGlobalCurrentThreadMeta({
      taskID: task.id(),
      threadID,
      componentIdx: task.componentIdx(),
      fn: () => {
        try {
          
          var ptr0 = realloc1(0, 0, 4, 116);
          
          var encodeRes = _utf8AllocateAndEncode(arg0, realloc1, memory0);
          var ptr1= encodeRes.ptr;
          var len1 = encodeRes.len;
          
          dataView(memory0).setUint32((ptr0) + 4, len1, true);
          dataView(memory0).setUint32((ptr0) + 0, ptr1, true);
          var {callTracking: v2_0, wit: v2_1, world: v2_2, tlaCompat: v2_3, instantiation: v2_4, map: v2_5, features: v2_6, guest: v2_7, asyncMode: v2_8, strict: v2_9, flagsAsBigint: v2_10, variantsInlineCases: v2_11, useNamespaceObjects: v2_12, enumValuesScreamingSnakeCase: v2_13, optionalResultPayloads: v2_14, nominalResources: v2_15, asyncImportsMayReturnSync: v2_16, typedErrorClasses: v2_17, separateInterfaceTypes: v2_18 } = arg1;
          var variant3 = v2_0;
          if (variant3 === null || variant3=== undefined) {
            dataView(memory0).setInt8((ptr0) + 8, 0, true);
          } else {
            const e = variant3;
            dataView(memory0).setInt8((ptr0) + 8, 1, true);
            dataView(memory0).setInt8((ptr0) + 9, e ? 1 : 0, true);
          }
          var variant7 = v2_1;
          switch (variant7.tag) {
            case 'source': {
              const e = variant7.val;
              dataView(memory0).setInt8((ptr0) + 12, 0, true);
              
              var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
              var ptr4= encodeRes.ptr;
              var len4 = encodeRes.len;
              
              dataView(memory0).setUint32((ptr0) + 20, len4, true);
              dataView(memory0).setUint32((ptr0) + 16, ptr4, true);
              break;
            }
            case 'binary': {
              const e = variant7.val;
              dataView(memory0).setInt8((ptr0) + 12, 1, true);
              var val5 = e;
              var len5 = Array.isArray(val5) ? val5.length : val5.byteLength;
              var ptr5 = realloc1(0, 0, 1, len5 * 1);
              ptr5 >>>= 0;
              {
                const remaining = memory0.buffer.byteLength - ptr5;
                if (remaining < 0 || len5 > remaining) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
              }
              
              let valData5;
              const valLenBytes5 = len5 * 1;
              if (Array.isArray(val5)) {
                // Regular array likely containing numbers, write values to memory
                let offset = 0;
                const dv5 = new DataView(memory0.buffer);
                for (const v of val5) {
                  _requireValidNumericPrimitive('u8', v);
                  dv5.setUint8(ptr5+ offset, v, true);
                  offset += 1;
                }
              } else {
                // TypedArray / ArrayBuffer-like, direct copy
                valData5 = new Uint8Array(val5.buffer || val5, val5.byteOffset, valLenBytes5);
                const out5 = new Uint8Array(memory0.buffer, ptr5, valLenBytes5);
                out5.set(valData5);
              }
              
              dataView(memory0).setUint32((ptr0) + 20, len5, true);
              dataView(memory0).setUint32((ptr0) + 16, ptr5, true);
              break;
            }
            case 'path': {
              const e = variant7.val;
              dataView(memory0).setInt8((ptr0) + 12, 2, true);
              
              var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
              var ptr6= encodeRes.ptr;
              var len6 = encodeRes.len;
              
              dataView(memory0).setUint32((ptr0) + 20, len6, true);
              dataView(memory0).setUint32((ptr0) + 16, ptr6, true);
              break;
            }
            default: {
              throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant7.tag)}\` (received \`${variant7}\`) specified for \`Wit\``);
            }
          }
          var variant9 = v2_2;
          if (variant9 === null || variant9=== undefined) {
            dataView(memory0).setInt8((ptr0) + 24, 0, true);
          } else {
            const e = variant9;
            dataView(memory0).setInt8((ptr0) + 24, 1, true);
            
            var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
            var ptr8= encodeRes.ptr;
            var len8 = encodeRes.len;
            
            dataView(memory0).setUint32((ptr0) + 32, len8, true);
            dataView(memory0).setUint32((ptr0) + 28, ptr8, true);
          }
          var variant10 = v2_3;
          if (variant10 === null || variant10=== undefined) {
            dataView(memory0).setInt8((ptr0) + 36, 0, true);
          } else {
            const e = variant10;
            dataView(memory0).setInt8((ptr0) + 36, 1, true);
            dataView(memory0).setInt8((ptr0) + 37, e ? 1 : 0, true);
          }
          var variant12 = v2_4;
          if (variant12 === null || variant12=== undefined) {
            dataView(memory0).setInt8((ptr0) + 38, 0, true);
          } else {
            const e = variant12;
            dataView(memory0).setInt8((ptr0) + 38, 1, true);
            var variant11 = e;
            switch (variant11.tag) {
              case 'async': {
                dataView(memory0).setInt8((ptr0) + 39, 0, true);
                break;
              }
              case 'sync': {
                dataView(memory0).setInt8((ptr0) + 39, 1, true);
                break;
              }
              default: {
                throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant11.tag)}\` (received \`${variant11}\`) specified for \`InstantiationMode\``);
              }
            }
          }
          var variant17 = v2_5;
          if (variant17 === null || variant17=== undefined) {
            dataView(memory0).setInt8((ptr0) + 40, 0, true);
          } else {
            const e = variant17;
            dataView(memory0).setInt8((ptr0) + 40, 1, true);
            var vec16 = e;
            var len16 = vec16.length;
            var result16 = realloc1(0, 0, 4, len16 * 16);
            result16 >>>= 0;
            if (result16 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
            {
              const remaining = memory0.buffer.byteLength - result16;
              if (remaining < 0 || len16 > Math.floor(remaining / 16)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
            }
            if (result16 < 0 || len16 < 0 || len16 > 16777215 || result16 > memory0.buffer.byteLength || len16 > Math.floor((memory0.buffer.byteLength - result16) / 16)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
            for (let i = 0; i < len16; i++) {
              const e = vec16[i];
              const base = result16 + i * 16;var [tuple13_0, tuple13_1] = e;
              
              var encodeRes = _utf8AllocateAndEncode(tuple13_0, realloc1, memory0);
              var ptr14= encodeRes.ptr;
              var len14 = encodeRes.len;
              
              dataView(memory0).setUint32((base) + 4, len14, true);
              dataView(memory0).setUint32((base) + 0, ptr14, true);
              
              var encodeRes = _utf8AllocateAndEncode(tuple13_1, realloc1, memory0);
              var ptr15= encodeRes.ptr;
              var len15 = encodeRes.len;
              
              dataView(memory0).setUint32((base) + 12, len15, true);
              dataView(memory0).setUint32((base) + 8, ptr15, true);
            }
            dataView(memory0).setUint32((ptr0) + 48, len16, true);
            dataView(memory0).setUint32((ptr0) + 44, result16, true);
          }
          var variant21 = v2_6;
          if (variant21 === null || variant21=== undefined) {
            dataView(memory0).setInt8((ptr0) + 52, 0, true);
          } else {
            const e = variant21;
            dataView(memory0).setInt8((ptr0) + 52, 1, true);
            var variant20 = e;
            switch (variant20.tag) {
              case 'list': {
                const e = variant20.val;
                dataView(memory0).setInt8((ptr0) + 56, 0, true);
                var vec19 = e;
                var len19 = vec19.length;
                var result19 = realloc1(0, 0, 4, len19 * 8);
                result19 >>>= 0;
                if (result19 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
                {
                  const remaining = memory0.buffer.byteLength - result19;
                  if (remaining < 0 || len19 > Math.floor(remaining / 8)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
                }
                if (result19 < 0 || len19 < 0 || len19 > 33554431 || result19 > memory0.buffer.byteLength || len19 > Math.floor((memory0.buffer.byteLength - result19) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
                for (let i = 0; i < len19; i++) {
                  const e = vec19[i];
                  const base = result19 + i * 8;
                  var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
                  var ptr18= encodeRes.ptr;
                  var len18 = encodeRes.len;
                  
                  dataView(memory0).setUint32((base) + 4, len18, true);
                  dataView(memory0).setUint32((base) + 0, ptr18, true);
                }
                dataView(memory0).setUint32((ptr0) + 64, len19, true);
                dataView(memory0).setUint32((ptr0) + 60, result19, true);
                break;
              }
              case 'all': {
                dataView(memory0).setInt8((ptr0) + 56, 1, true);
                break;
              }
              default: {
                throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant20.tag)}\` (received \`${variant20}\`) specified for \`EnabledFeatureSet\``);
              }
            }
          }
          var variant22 = v2_7;
          if (variant22 === null || variant22=== undefined) {
            dataView(memory0).setInt8((ptr0) + 68, 0, true);
          } else {
            const e = variant22;
            dataView(memory0).setInt8((ptr0) + 68, 1, true);
            dataView(memory0).setInt8((ptr0) + 69, e ? 1 : 0, true);
          }
          var variant29 = v2_8;
          if (variant29 === null || variant29=== undefined) {
            dataView(memory0).setInt8((ptr0) + 72, 0, true);
          } else {
            const e = variant29;
            dataView(memory0).setInt8((ptr0) + 72, 1, true);
            var variant28 = e;
            switch (variant28.tag) {
              case 'sync': {
                dataView(memory0).setInt8((ptr0) + 76, 0, true);
                break;
              }
              case 'jspi': {
                const e = variant28.val;
                dataView(memory0).setInt8((ptr0) + 76, 1, true);
                var {imports: v23_0, exports: v23_1 } = e;
                var vec25 = v23_0;
                var len25 = vec25.length;
                var result25 = realloc1(0, 0, 4, len25 * 8);
                result25 >>>= 0;
                if (result25 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
                {
                  const remaining = memory0.buffer.byteLength - result25;
                  if (remaining < 0 || len25 > Math.floor(remaining / 8)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
                }
                if (result25 < 0 || len25 < 0 || len25 > 33554431 || result25 > memory0.buffer.byteLength || len25 > Math.floor((memory0.buffer.byteLength - result25) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
                for (let i = 0; i < len25; i++) {
                  const e = vec25[i];
                  const base = result25 + i * 8;
                  var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
                  var ptr24= encodeRes.ptr;
                  var len24 = encodeRes.len;
                  
                  dataView(memory0).setUint32((base) + 4, len24, true);
                  dataView(memory0).setUint32((base) + 0, ptr24, true);
                }
                dataView(memory0).setUint32((ptr0) + 84, len25, true);
                dataView(memory0).setUint32((ptr0) + 80, result25, true);
                var vec27 = v23_1;
                var len27 = vec27.length;
                var result27 = realloc1(0, 0, 4, len27 * 8);
                result27 >>>= 0;
                if (result27 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
                {
                  const remaining = memory0.buffer.byteLength - result27;
                  if (remaining < 0 || len27 > Math.floor(remaining / 8)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
                }
                if (result27 < 0 || len27 < 0 || len27 > 33554431 || result27 > memory0.buffer.byteLength || len27 > Math.floor((memory0.buffer.byteLength - result27) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
                for (let i = 0; i < len27; i++) {
                  const e = vec27[i];
                  const base = result27 + i * 8;
                  var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
                  var ptr26= encodeRes.ptr;
                  var len26 = encodeRes.len;
                  
                  dataView(memory0).setUint32((base) + 4, len26, true);
                  dataView(memory0).setUint32((base) + 0, ptr26, true);
                }
                dataView(memory0).setUint32((ptr0) + 92, len27, true);
                dataView(memory0).setUint32((ptr0) + 88, result27, true);
                break;
              }
              default: {
                throw new TypeError(`invalid variant tag value \`${JSON.stringify(variant28.tag)}\` (received \`${variant28}\`) specified for \`AsyncMode\``);
              }
            }
          }
          var variant30 = v2_9;
          if (variant30 === null || variant30=== undefined) {
            dataView(memory0).setInt8((ptr0) + 96, 0, true);
          } else {
            const e = variant30;
            dataView(memory0).setInt8((ptr0) + 96, 1, true);
            dataView(memory0).setInt8((ptr0) + 97, e ? 1 : 0, true);
          }
          var variant31 = v2_10;
          if (variant31 === null || variant31=== undefined) {
            dataView(memory0).setInt8((ptr0) + 98, 0, true);
          } else {
            const e = variant31;
            dataView(memory0).setInt8((ptr0) + 98, 1, true);
            dataView(memory0).setInt8((ptr0) + 99, e ? 1 : 0, true);
          }
          var variant32 = v2_11;
          if (variant32 === null || variant32=== undefined) {
            dataView(memory0).setInt8((ptr0) + 100, 0, true);
          } else {
            const e = variant32;
            dataView(memory0).setInt8((ptr0) + 100, 1, true);
            dataView(memory0).setInt8((ptr0) + 101, e ? 1 : 0, true);
          }
          var variant33 = v2_12;
          if (variant33 === null || variant33=== undefined) {
            dataView(memory0).setInt8((ptr0) + 102, 0, true);
          } else {
            const e = variant33;
            dataView(memory0).setInt8((ptr0) + 102, 1, true);
            dataView(memory0).setInt8((ptr0) + 103, e ? 1 : 0, true);
          }
          var variant34 = v2_13;
          if (variant34 === null || variant34=== undefined) {
            dataView(memory0).setInt8((ptr0) + 104, 0, true);
          } else {
            const e = variant34;
            dataView(memory0).setInt8((ptr0) + 104, 1, true);
            dataView(memory0).setInt8((ptr0) + 105, e ? 1 : 0, true);
          }
          var variant35 = v2_14;
          if (variant35 === null || variant35=== undefined) {
            dataView(memory0).setInt8((ptr0) + 106, 0, true);
          } else {
            const e = variant35;
            dataView(memory0).setInt8((ptr0) + 106, 1, true);
            dataView(memory0).setInt8((ptr0) + 107, e ? 1 : 0, true);
          }
          var variant36 = v2_15;
          if (variant36 === null || variant36=== undefined) {
            dataView(memory0).setInt8((ptr0) + 108, 0, true);
          } else {
            const e = variant36;
            dataView(memory0).setInt8((ptr0) + 108, 1, true);
            dataView(memory0).setInt8((ptr0) + 109, e ? 1 : 0, true);
          }
          var variant37 = v2_16;
          if (variant37 === null || variant37=== undefined) {
            dataView(memory0).setInt8((ptr0) + 110, 0, true);
          } else {
            const e = variant37;
            dataView(memory0).setInt8((ptr0) + 110, 1, true);
            dataView(memory0).setInt8((ptr0) + 111, e ? 1 : 0, true);
          }
          var variant38 = v2_17;
          if (variant38 === null || variant38=== undefined) {
            dataView(memory0).setInt8((ptr0) + 112, 0, true);
          } else {
            const e = variant38;
            dataView(memory0).setInt8((ptr0) + 112, 1, true);
            dataView(memory0).setInt8((ptr0) + 113, e ? 1 : 0, true);
          }
          var variant39 = v2_18;
          if (variant39 === null || variant39=== undefined) {
            dataView(memory0).setInt8((ptr0) + 114, 0, true);
          } else {
            const e = variant39;
            dataView(memory0).setInt8((ptr0) + 114, 1, true);
            dataView(memory0).setInt8((ptr0) + 115, e ? 1 : 0, true);
          }
          DEBUG: _debugLog('[iface="generate-types", function="generate-types"][Instruction::CallWasm] enter', {
            funcName: 'generate-types',
            paramCount: 1,
            async: false,
            postReturn: true,
          });
          
          let ret;
          
          try {
            ret =  exports1GenerateTypes(ptr0);
          } catch (err) {
            
            DEBUG: _debugLog('[Instruction::CallWasm] error during sync call', {
              taskID: task.id(),
              err,
            });
            if (typeof WebAssembly.Exception === 'function' && err instanceof WebAssembly.Exception) {
              err = new WebAssemblyRuntimeError("wasm trap: uncaught exception propagated out of component", { cause: err });
            }
            getOrCreateAsyncState(0).markTrapped(err);
            task.setErrored(err);
            task.reject(err);
            task.exit();
            throw err;
            
          }
          task.endInitialInvocation();
          
          let variant44;
          switch (dataView(memory0).getUint8(((ret >>> 0)) + 0, true)) {
            case 0: {
              var len42 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true);
              var base42 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              if (base42 < 0 || len42 < 0 || len42 > 16777215 || base42 > memory0.buffer.byteLength || len42 > Math.floor((memory0.buffer.byteLength - base42) / 16)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (base42 % 4 !== 0) throw new TypeError(`list pointer [${base42}] is not aligned to 4`);
              var result42 = [];
              for (let i = 0; i < len42; i++) {
                const base = base42 + i * 16;
                var ptr40 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len40 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer40 = memory0.buffer;
                if (ptr40 + len40 * 1 > buffer40.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result40 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer40, ptr40, len40));
                var ptr41 = dataView(memory0).getUint32((base) + 8, true) >>> 0;
                var len41 = dataView(memory0).getUint32((base) + 12, true);
                if (ptr41 < 0 || len41 < 0 || len41 > 268435455 || ptr41 > memory0.buffer.byteLength || len41 > Math.floor((memory0.buffer.byteLength - ptr41) / 1)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
                if (ptr41 % 1 !== 0) throw new TypeError(`list pointer [${ptr41}] is not aligned to 1`);
                var result41 = new Uint8Array(memory0.buffer, ptr41, len41).slice();
                result42.push([result40, result41]);
              }
              variant44= {
                tag: 'ok',
                val: result42
              };
              break;
            }
            case 1: {
              var ptr43 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              var len43 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
              
              var buffer43 = memory0.buffer;
              if (ptr43 + len43 * 1 > buffer43.byteLength) {
                throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
              }
              
              var result43 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer43, ptr43, len43));
              variant44= {
                tag: 'err',
                val: result43
              };
              break;
            }
            default: {
              throw new TypeError('invalid variant discriminant for expected');
            }
          }
          DEBUG: _debugLog('[iface="generate-types", function="generate-types"][Instruction::Return]', {
            funcName: 'generate-types',
            paramCount: 1,
            async: false,
            postReturn: true
          });
          const retCopy = variant44;
          task.resolve([retCopy]);
          
          try {
            postReturn1(ret);
          } catch (err) {
            err = _postReturnTrap(0, err);
            // Cleanup can fail after the result was recorded.
            task.reject(err);
            throw err;
          }
          task.exit();
          
          
          
          if (typeof retCopy === 'object' && retCopy.tag === 'err') {
            throw new ComponentError(retCopy.val);
          }
          return retCopy.val;
          
          
        } catch (err) {
          if (!task.isResolvedState()) {
            task.setErrored(err);
            task.reject(err);
          }
          if (!task.isExited()) { task.exit({ skipExclusiveLockCheck: true }); }
          throw err;
        }
      },
    });
    
  }
  let exports1UnpackWit;
  
  function unpackWit(arg0, arg1) {
    
    const hostProvided = false;
    getOrCreateAsyncState(0).throwIfTrapped();
    
    // The implicit thread is indexed once the task enters.
    const { task } = createNewCurrentImplicitThread({
      componentIdx: 0,
      isAsync: false,
      isManualAsync: false,
      preserveFutureResult: false,
      entryFnName: 'exports1UnpackWit',
      
      callbackFnName: null,
      errHandling: 'throw-result-err',
      callingWasmExport: true,
      stringEncoding: 'utf8',
      indexOnEntry: true,
    });
    
    task.setCalleeIsAsync(false);
    task.setFuncTypeIsAsync(false);
    task.setReturnResultTypeIdx(42);
    const started = task.enterSync();
    const threadID = task.defaultThread().id();
    CURRENT_TASK_MAY_BLOCK.value = task.mayBlock() ? 1 : 0;
    task.setReturnMemoryIdx(0);
    task.setReturnMemory((() => memory0)());
    task.setLiftMemory((() => memory0)() ?? null);
    
    return _withGlobalCurrentThreadMeta({
      taskID: task.id(),
      threadID,
      componentIdx: task.componentIdx(),
      fn: () => {
        try {
          
          var variant1 = arg0;
          let variant1_0;
          let variant1_1;
          let variant1_2;
          if (variant1 === null || variant1=== undefined) {
            variant1_0 = 0;
            variant1_1 = 0;
            variant1_2 = 0;
          } else {
            const e = variant1;
            
            var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
            var ptr0= encodeRes.ptr;
            var len0 = encodeRes.len;
            
            variant1_0 = 1;
            variant1_1 = ptr0;
            variant1_2 = len0;
          }
          var val2 = arg1;
          var len2 = Array.isArray(val2) ? val2.length : val2.byteLength;
          var ptr2 = realloc1(0, 0, 1, len2 * 1);
          ptr2 >>>= 0;
          {
            const remaining = memory0.buffer.byteLength - ptr2;
            if (remaining < 0 || len2 > remaining) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
          }
          
          let valData2;
          const valLenBytes2 = len2 * 1;
          if (Array.isArray(val2)) {
            // Regular array likely containing numbers, write values to memory
            let offset = 0;
            const dv2 = new DataView(memory0.buffer);
            for (const v of val2) {
              _requireValidNumericPrimitive('u8', v);
              dv2.setUint8(ptr2+ offset, v, true);
              offset += 1;
            }
          } else {
            // TypedArray / ArrayBuffer-like, direct copy
            valData2 = new Uint8Array(val2.buffer || val2, val2.byteOffset, valLenBytes2);
            const out2 = new Uint8Array(memory0.buffer, ptr2, valLenBytes2);
            out2.set(valData2);
          }
          
          DEBUG: _debugLog('[iface="unpack-wit", function="unpack-wit"][Instruction::CallWasm] enter', {
            funcName: 'unpack-wit',
            paramCount: 5,
            async: false,
            postReturn: true,
          });
          
          let ret;
          
          try {
            ret =  exports1UnpackWit(variant1_0, variant1_1, variant1_2, ptr2, len2);
          } catch (err) {
            
            DEBUG: _debugLog('[Instruction::CallWasm] error during sync call', {
              taskID: task.id(),
              err,
            });
            if (typeof WebAssembly.Exception === 'function' && err instanceof WebAssembly.Exception) {
              err = new WebAssemblyRuntimeError("wasm trap: uncaught exception propagated out of component", { cause: err });
            }
            getOrCreateAsyncState(0).markTrapped(err);
            task.setErrored(err);
            task.reject(err);
            task.exit();
            throw err;
            
          }
          task.endInitialInvocation();
          
          let variant12;
          switch (dataView(memory0).getUint8(((ret >>> 0)) + 0, true)) {
            case 0: {
              const len5 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true);
              const base5 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              if (base5 < 0 || len5 < 0 || len5 > 16777215 || base5 > memory0.buffer.byteLength || len5 > Math.floor((memory0.buffer.byteLength - base5) / 16)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              const result5 = new Map();
              for (let i = 0; i < len5; i++) {
                const base = base5 + i * 16;
                var ptr3 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len3 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer3 = memory0.buffer;
                if (ptr3 + len3 * 1 > buffer3.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result3 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer3, ptr3, len3));
                var ptr4 = dataView(memory0).getUint32((base) + 8, true) >>> 0;
                var len4 = dataView(memory0).getUint32((base) + 12, true) >>> 0;
                
                var buffer4 = memory0.buffer;
                if (ptr4 + len4 * 1 > buffer4.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result4 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer4, ptr4, len4));
                result5.set(result3, result4);
              }
              variant12= {
                tag: 'ok',
                val: result5
              };
              break;
            }
            case 1: {
              let variant11;
              switch (dataView(memory0).getUint8(((ret >>> 0)) + 4, true)) {
                case 0: {
                  var ptr6 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
                  var len6 = dataView(memory0).getUint32(((ret >>> 0)) + 12, true) >>> 0;
                  
                  var buffer6 = memory0.buffer;
                  if (ptr6 + len6 * 1 > buffer6.byteLength) {
                    throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                  }
                  
                  var result6 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer6, ptr6, len6));
                  variant11= {
                    tag: 'invalid-package-spec',
                    val: result6
                  };
                  break;
                }
                case 1: {
                  var ptr7 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
                  var len7 = dataView(memory0).getUint32(((ret >>> 0)) + 12, true) >>> 0;
                  
                  var buffer7 = memory0.buffer;
                  if (ptr7 + len7 * 1 > buffer7.byteLength) {
                    throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                  }
                  
                  var result7 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer7, ptr7, len7));
                  variant11= {
                    tag: 'invalid-wasm',
                    val: result7
                  };
                  break;
                }
                case 2: {
                  variant11= {
                    tag: 'component-artifact',
                  };
                  break;
                }
                case 3: {
                  var ptr8 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
                  var len8 = dataView(memory0).getUint32(((ret >>> 0)) + 12, true) >>> 0;
                  
                  var buffer8 = memory0.buffer;
                  if (ptr8 + len8 * 1 > buffer8.byteLength) {
                    throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                  }
                  
                  var result8 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer8, ptr8, len8));
                  var ptr9 = dataView(memory0).getUint32(((ret >>> 0)) + 16, true) >>> 0;
                  var len9 = dataView(memory0).getUint32(((ret >>> 0)) + 20, true) >>> 0;
                  
                  var buffer9 = memory0.buffer;
                  if (ptr9 + len9 * 1 > buffer9.byteLength) {
                    throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                  }
                  
                  var result9 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer9, ptr9, len9));
                  variant11= {
                    tag: 'package-mismatch',
                    val: {
                      found: result8,
                      expected: result9,
                    }
                  };
                  break;
                }
                case 4: {
                  var ptr10 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
                  var len10 = dataView(memory0).getUint32(((ret >>> 0)) + 12, true) >>> 0;
                  
                  var buffer10 = memory0.buffer;
                  if (ptr10 + len10 * 1 > buffer10.byteLength) {
                    throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                  }
                  
                  var result10 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer10, ptr10, len10));
                  variant11= {
                    tag: 'print-error',
                    val: result10
                  };
                  break;
                }
                default: {
                  throw new TypeError('invalid variant discriminant for UnpackError');
                }
              }
              variant12= {
                tag: 'err',
                val: variant11
              };
              break;
            }
            default: {
              throw new TypeError('invalid variant discriminant for expected');
            }
          }
          DEBUG: _debugLog('[iface="unpack-wit", function="unpack-wit"][Instruction::Return]', {
            funcName: 'unpack-wit',
            paramCount: 1,
            async: false,
            postReturn: true
          });
          const retCopy = variant12;
          task.resolve([retCopy]);
          
          try {
            postReturn2(ret);
          } catch (err) {
            err = _postReturnTrap(0, err);
            // Cleanup can fail after the result was recorded.
            task.reject(err);
            throw err;
          }
          task.exit();
          
          
          
          if (typeof retCopy === 'object' && retCopy.tag === 'err') {
            throw new ComponentError(retCopy.val);
          }
          return retCopy.val;
          
          
        } catch (err) {
          if (!task.isResolvedState()) {
            task.setErrored(err);
            task.reject(err);
          }
          if (!task.isExited()) { task.exit({ skipExclusiveLockCheck: true }); }
          throw err;
        }
      },
    });
    
  }
  let scriptsCreateWorld;
  
  function createWorld(arg0, arg1) {
    
    const hostProvided = false;
    getOrCreateAsyncState(0).throwIfTrapped();
    
    // The implicit thread is indexed once the task enters.
    const { task } = createNewCurrentImplicitThread({
      componentIdx: 0,
      isAsync: false,
      isManualAsync: false,
      preserveFutureResult: false,
      entryFnName: 'scriptsCreateWorld',
      
      callbackFnName: null,
      errHandling: 'throw-result-err',
      callingWasmExport: true,
      stringEncoding: 'utf8',
      indexOnEntry: true,
    });
    
    task.setCalleeIsAsync(false);
    task.setFuncTypeIsAsync(false);
    task.setReturnResultTypeIdx(44);
    const started = task.enterSync();
    const threadID = task.defaultThread().id();
    CURRENT_TASK_MAY_BLOCK.value = task.mayBlock() ? 1 : 0;
    task.setReturnMemoryIdx(0);
    task.setReturnMemory((() => memory0)());
    task.setLiftMemory((() => memory0)() ?? null);
    
    return _withGlobalCurrentThreadMeta({
      taskID: task.id(),
      threadID,
      componentIdx: task.componentIdx(),
      fn: () => {
        try {
          
          var vec4 = arg0;
          var len4 = vec4.length;
          var result4 = realloc1(0, 0, 4, len4 * 20);
          result4 >>>= 0;
          if (result4 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
          {
            const remaining = memory0.buffer.byteLength - result4;
            if (remaining < 0 || len4 > Math.floor(remaining / 20)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
          }
          if (result4 < 0 || len4 < 0 || len4 > 13421772 || result4 > memory0.buffer.byteLength || len4 > Math.floor((memory0.buffer.byteLength - result4) / 20)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
          for (let i = 0; i < len4; i++) {
            const e = vec4[i];
            const base = result4 + i * 20;var {path: v0_0, world: v0_1 } = e;
            
            var encodeRes = _utf8AllocateAndEncode(v0_0, realloc1, memory0);
            var ptr1= encodeRes.ptr;
            var len1 = encodeRes.len;
            
            dataView(memory0).setUint32((base) + 4, len1, true);
            dataView(memory0).setUint32((base) + 0, ptr1, true);
            var variant3 = v0_1;
            if (variant3 === null || variant3=== undefined) {
              dataView(memory0).setInt8((base) + 8, 0, true);
            } else {
              const e = variant3;
              dataView(memory0).setInt8((base) + 8, 1, true);
              
              var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
              var ptr2= encodeRes.ptr;
              var len2 = encodeRes.len;
              
              dataView(memory0).setUint32((base) + 16, len2, true);
              dataView(memory0).setUint32((base) + 12, ptr2, true);
            }
          }
          var val5 = arg1;
          let enum5;
          switch (val5) {
            case "starlingmonkey": {
              enum5 = 0;
              break;
            }
            case "quickjs": {
              enum5 = 1;
              break;
            }
            default: {
              if ((arg1) instanceof Error) {
                console.error(arg1);
              }
              
              throw new TypeError(`"${val5}" is not one of the cases of script-engine-backend`);
            }
          }
          DEBUG: _debugLog('[iface="local:js-component-bindgen/scripts", function="create-world"][Instruction::CallWasm] enter', {
            funcName: 'create-world',
            paramCount: 3,
            async: false,
            postReturn: true,
          });
          
          let ret;
          
          try {
            ret =  scriptsCreateWorld(result4, len4, enum5);
          } catch (err) {
            
            DEBUG: _debugLog('[Instruction::CallWasm] error during sync call', {
              taskID: task.id(),
              err,
            });
            if (typeof WebAssembly.Exception === 'function' && err instanceof WebAssembly.Exception) {
              err = new WebAssemblyRuntimeError("wasm trap: uncaught exception propagated out of component", { cause: err });
            }
            getOrCreateAsyncState(0).markTrapped(err);
            task.setErrored(err);
            task.reject(err);
            task.exit();
            throw err;
            
          }
          task.endInitialInvocation();
          
          let variant14;
          switch (dataView(memory0).getUint8(((ret >>> 0)) + 0, true)) {
            case 0: {
              var ptr6 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              var len6 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
              
              var buffer6 = memory0.buffer;
              if (ptr6 + len6 * 1 > buffer6.byteLength) {
                throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
              }
              
              var result6 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer6, ptr6, len6));
              var ptr7 = dataView(memory0).getUint32(((ret >>> 0)) + 12, true) >>> 0;
              var len7 = dataView(memory0).getUint32(((ret >>> 0)) + 16, true) >>> 0;
              
              var buffer7 = memory0.buffer;
              if (ptr7 + len7 * 1 > buffer7.byteLength) {
                throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
              }
              
              var result7 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer7, ptr7, len7));
              var ptr8 = dataView(memory0).getUint32(((ret >>> 0)) + 20, true) >>> 0;
              var len8 = dataView(memory0).getUint32(((ret >>> 0)) + 24, true) >>> 0;
              
              var buffer8 = memory0.buffer;
              if (ptr8 + len8 * 1 > buffer8.byteLength) {
                throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
              }
              
              var result8 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer8, ptr8, len8));
              var len10 = dataView(memory0).getUint32(((ret >>> 0)) + 32, true);
              var base10 = dataView(memory0).getUint32(((ret >>> 0)) + 28, true) >>> 0;
              if (base10 < 0 || len10 < 0 || len10 > 33554431 || base10 > memory0.buffer.byteLength || len10 > Math.floor((memory0.buffer.byteLength - base10) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (base10 % 4 !== 0) throw new TypeError(`list pointer [${base10}] is not aligned to 4`);
              var result10 = [];
              for (let i = 0; i < len10; i++) {
                const base = base10 + i * 8;
                var ptr9 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len9 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer9 = memory0.buffer;
                if (ptr9 + len9 * 1 > buffer9.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result9 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer9, ptr9, len9));
                result10.push(result9);
              }
              var len12 = dataView(memory0).getUint32(((ret >>> 0)) + 40, true);
              var base12 = dataView(memory0).getUint32(((ret >>> 0)) + 36, true) >>> 0;
              if (base12 < 0 || len12 < 0 || len12 > 33554431 || base12 > memory0.buffer.byteLength || len12 > Math.floor((memory0.buffer.byteLength - base12) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (base12 % 4 !== 0) throw new TypeError(`list pointer [${base12}] is not aligned to 4`);
              var result12 = [];
              for (let i = 0; i < len12; i++) {
                const base = base12 + i * 8;
                var ptr11 = dataView(memory0).getUint32((base) + 0, true) >>> 0;
                var len11 = dataView(memory0).getUint32((base) + 4, true) >>> 0;
                
                var buffer11 = memory0.buffer;
                if (ptr11 + len11 * 1 > buffer11.byteLength) {
                  throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
                }
                
                var result11 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer11, ptr11, len11));
                result12.push(result11);
              }
              variant14= {
                tag: 'ok',
                val: {
                  wit: result6,
                  worldName: result7,
                  bootstrap: result8,
                  imports: result10,
                  exports: result12,
                }
              };
              break;
            }
            case 1: {
              var ptr13 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              var len13 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
              
              var buffer13 = memory0.buffer;
              if (ptr13 + len13 * 1 > buffer13.byteLength) {
                throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
              }
              
              var result13 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer13, ptr13, len13));
              variant14= {
                tag: 'err',
                val: result13
              };
              break;
            }
            default: {
              throw new TypeError('invalid variant discriminant for expected');
            }
          }
          DEBUG: _debugLog('[iface="local:js-component-bindgen/scripts", function="create-world"][Instruction::Return]', {
            funcName: 'create-world',
            paramCount: 1,
            async: false,
            postReturn: true
          });
          const retCopy = variant14;
          task.resolve([retCopy]);
          
          try {
            postReturn3(ret);
          } catch (err) {
            err = _postReturnTrap(0, err);
            // Cleanup can fail after the result was recorded.
            task.reject(err);
            throw err;
          }
          task.exit();
          
          
          
          if (typeof retCopy === 'object' && retCopy.tag === 'err') {
            throw new ComponentError(retCopy.val);
          }
          return retCopy.val;
          
          
        } catch (err) {
          if (!task.isResolvedState()) {
            task.setErrored(err);
            task.reject(err);
          }
          if (!task.isExited()) { task.exit({ skipExclusiveLockCheck: true }); }
          throw err;
        }
      },
    });
    
  }
  let scriptsCreateComponent;
  
  function createComponent(arg0) {
    
    const hostProvided = false;
    getOrCreateAsyncState(0).throwIfTrapped();
    
    // The implicit thread is indexed once the task enters.
    const { task } = createNewCurrentImplicitThread({
      componentIdx: 0,
      isAsync: false,
      isManualAsync: false,
      preserveFutureResult: false,
      entryFnName: 'scriptsCreateComponent',
      
      callbackFnName: null,
      errHandling: 'throw-result-err',
      callingWasmExport: true,
      stringEncoding: 'utf8',
      indexOnEntry: true,
    });
    
    task.setCalleeIsAsync(false);
    task.setFuncTypeIsAsync(false);
    task.setReturnResultTypeIdx(46);
    const started = task.enterSync();
    const threadID = task.defaultThread().id();
    CURRENT_TASK_MAY_BLOCK.value = task.mayBlock() ? 1 : 0;
    task.setReturnMemoryIdx(0);
    task.setReturnMemory((() => memory0)());
    task.setLiftMemory((() => memory0)() ?? null);
    
    return _withGlobalCurrentThreadMeta({
      taskID: task.id(),
      threadID,
      componentIdx: task.componentIdx(),
      fn: () => {
        try {
          
          var {name: v0_0, source: v0_1, engineWorld: v0_2, exports: v0_3 } = arg0;
          
          var encodeRes = _utf8AllocateAndEncode(v0_0, realloc1, memory0);
          var ptr1= encodeRes.ptr;
          var len1 = encodeRes.len;
          
          
          var encodeRes = _utf8AllocateAndEncode(v0_1, realloc1, memory0);
          var ptr2= encodeRes.ptr;
          var len2 = encodeRes.len;
          
          
          var encodeRes = _utf8AllocateAndEncode(v0_2, realloc1, memory0);
          var ptr3= encodeRes.ptr;
          var len3 = encodeRes.len;
          
          var vec5 = v0_3;
          var len5 = vec5.length;
          var result5 = realloc1(0, 0, 4, len5 * 8);
          result5 >>>= 0;
          if (result5 % 4 !== 0) throw new WebAssemblyRuntimeError('realloc return: result not aligned');
          {
            const remaining = memory0.buffer.byteLength - result5;
            if (remaining < 0 || len5 > Math.floor(remaining / 8)) throw new WebAssemblyRuntimeError('realloc return: beyond end of memory');
          }
          if (result5 < 0 || len5 < 0 || len5 > 33554431 || result5 > memory0.buffer.byteLength || len5 > Math.floor((memory0.buffer.byteLength - result5) / 8)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
          for (let i = 0; i < len5; i++) {
            const e = vec5[i];
            const base = result5 + i * 8;
            var encodeRes = _utf8AllocateAndEncode(e, realloc1, memory0);
            var ptr4= encodeRes.ptr;
            var len4 = encodeRes.len;
            
            dataView(memory0).setUint32((base) + 4, len4, true);
            dataView(memory0).setUint32((base) + 0, ptr4, true);
          }
          DEBUG: _debugLog('[iface="local:js-component-bindgen/scripts", function="create-component"][Instruction::CallWasm] enter', {
            funcName: 'create-component',
            paramCount: 8,
            async: false,
            postReturn: true,
          });
          
          let ret;
          
          try {
            ret =  scriptsCreateComponent(ptr1, len1, ptr2, len2, ptr3, len3, result5, len5);
          } catch (err) {
            
            DEBUG: _debugLog('[Instruction::CallWasm] error during sync call', {
              taskID: task.id(),
              err,
            });
            if (typeof WebAssembly.Exception === 'function' && err instanceof WebAssembly.Exception) {
              err = new WebAssemblyRuntimeError("wasm trap: uncaught exception propagated out of component", { cause: err });
            }
            getOrCreateAsyncState(0).markTrapped(err);
            task.setErrored(err);
            task.reject(err);
            task.exit();
            throw err;
            
          }
          task.endInitialInvocation();
          
          let variant8;
          switch (dataView(memory0).getUint8(((ret >>> 0)) + 0, true)) {
            case 0: {
              var ptr6 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              var len6 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true);
              if (ptr6 < 0 || len6 < 0 || len6 > 268435455 || ptr6 > memory0.buffer.byteLength || len6 > Math.floor((memory0.buffer.byteLength - ptr6) / 1)) throw new WebAssemblyRuntimeError('wasm trap: out of bounds memory access');
              if (ptr6 % 1 !== 0) throw new TypeError(`list pointer [${ptr6}] is not aligned to 1`);
              var result6 = new Uint8Array(memory0.buffer, ptr6, len6).slice();
              variant8= {
                tag: 'ok',
                val: result6
              };
              break;
            }
            case 1: {
              var ptr7 = dataView(memory0).getUint32(((ret >>> 0)) + 4, true) >>> 0;
              var len7 = dataView(memory0).getUint32(((ret >>> 0)) + 8, true) >>> 0;
              
              var buffer7 = memory0.buffer;
              if (ptr7 + len7 * 1 > buffer7.byteLength) {
                throw new WebAssemblyRuntimeError('string pointer/length out of bounds of memory');
              }
              
              var result7 = _decodeUtf8(TEXT_DECODER_UTF8, new Uint8Array(buffer7, ptr7, len7));
              variant8= {
                tag: 'err',
                val: result7
              };
              break;
            }
            default: {
              throw new TypeError('invalid variant discriminant for expected');
            }
          }
          DEBUG: _debugLog('[iface="local:js-component-bindgen/scripts", function="create-component"][Instruction::Return]', {
            funcName: 'create-component',
            paramCount: 1,
            async: false,
            postReturn: true
          });
          const retCopy = variant8;
          task.resolve([retCopy]);
          
          try {
            postReturn4(ret);
          } catch (err) {
            err = _postReturnTrap(0, err);
            // Cleanup can fail after the result was recorded.
            task.reject(err);
            throw err;
          }
          task.exit();
          
          
          
          if (typeof retCopy === 'object' && retCopy.tag === 'err') {
            throw new ComponentError(retCopy.val);
          }
          return retCopy.val;
          
          
        } catch (err) {
          if (!task.isResolvedState()) {
            task.setErrored(err);
            task.reject(err);
          }
          if (!task.isExited()) { task.exit({ skipExclusiveLockCheck: true }); }
          throw err;
        }
      },
    });
    
  }
  function trampoline0(handle) {
    const handleEntry = rscTableRemove(handleTable0, handle);
    if (handleEntry.own) {
      const rsc = captureTable0.get(handleEntry.rep);
      if (rsc) {
        captureTable0.delete(handleEntry.rep);
        STORE_TRAP.disposed.add(rsc);
        if (rsc[symbolDispose]) rsc[symbolDispose]();
      } else if (Error$1[symbolCabiDispose]) {
        Error$1[symbolCabiDispose](handleEntry.rep);
      }
    }
  }
  function trampoline1(handle) {
    const handleEntry = rscTableRemove(handleTable6, handle);
    if (handleEntry.own) {
      const rsc = captureTable6.get(handleEntry.rep);
      if (rsc) {
        captureTable6.delete(handleEntry.rep);
        STORE_TRAP.disposed.add(rsc);
        if (rsc[symbolDispose]) rsc[symbolDispose]();
      } else if (DirectoryEntryStream[symbolCabiDispose]) {
        DirectoryEntryStream[symbolCabiDispose](handleEntry.rep);
      }
    }
  }
  function trampoline2(handle) {
    const handleEntry = rscTableRemove(handleTable5, handle);
    if (handleEntry.own) {
      const rsc = captureTable5.get(handleEntry.rep);
      if (rsc) {
        captureTable5.delete(handleEntry.rep);
        STORE_TRAP.disposed.add(rsc);
        if (rsc[symbolDispose]) rsc[symbolDispose]();
      } else if (Descriptor[symbolCabiDispose]) {
        Descriptor[symbolCabiDispose](handleEntry.rep);
      }
    }
  }
  function trampoline3(handle) {
    const handleEntry = rscTableRemove(handleTable1, handle);
    if (handleEntry.own) {
      const rsc = captureTable1.get(handleEntry.rep);
      if (rsc) {
        captureTable1.delete(handleEntry.rep);
        STORE_TRAP.disposed.add(rsc);
        if (rsc[symbolDispose]) rsc[symbolDispose]();
      } else if (OutputStream[symbolCabiDispose]) {
        OutputStream[symbolCabiDispose](handleEntry.rep);
      }
    }
  }
  function trampoline4(handle) {
    const handleEntry = rscTableRemove(handleTable2, handle);
    if (handleEntry.own) {
      const rsc = captureTable2.get(handleEntry.rep);
      if (rsc) {
        captureTable2.delete(handleEntry.rep);
        STORE_TRAP.disposed.add(rsc);
        if (rsc[symbolDispose]) rsc[symbolDispose]();
      } else if (InputStream[symbolCabiDispose]) {
        InputStream[symbolCabiDispose](handleEntry.rep);
      }
    }
  }
  let trampoline5 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 5,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline5.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [_jcoLowerFn0()],
    hasResultPointer: false,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: null,
    stringEncoding: 'utf8',
    getMemoryFn: () => null,
    getReallocFn: undefined,
    importFn: _trampoline5,
  });
  let trampoline6 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 6,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline6.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [(_lowerFlatOwn({
      componentIdx: 0,
      tableIdx: 2,
      lowerFn: 
      function lowerImportedOwnedHost_InputStream(obj) {
        if (!(obj instanceof InputStream)) {
          throw new TypeError('Resource error: Not a valid \"InputStream\" resource.');
        }
        let handle = obj[symbolRscHandle];
        if (!handle) {
          const rep = (obj[symbolRscRep] ?? ++captureCnt2) >>> 0;
          captureTable2.set(rep, obj);
          handle = rscTableCreateOwn(handleTable2, rep);
        }
        return handle;
      }
      ,
    }))],
    hasResultPointer: false,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: null,
    stringEncoding: 'utf8',
    getMemoryFn: () => null,
    getReallocFn: undefined,
    importFn: _trampoline6,
  });
  let trampoline7 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 7,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline7.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [_jcoLowerFn0()],
    hasResultPointer: false,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: null,
    stringEncoding: 'utf8',
    getMemoryFn: () => null,
    getReallocFn: undefined,
    importFn: _trampoline7,
  });
  function trampoline8(handle) {
    const handleEntry = rscTableRemove(handleTable3, handle);
    if (handleEntry.own) {
      const rsc = captureTable3.get(handleEntry.rep);
      if (rsc) {
        captureTable3.delete(handleEntry.rep);
        STORE_TRAP.disposed.add(rsc);
        if (rsc[symbolDispose]) rsc[symbolDispose]();
      } else if (TerminalInput[symbolCabiDispose]) {
        TerminalInput[symbolCabiDispose](handleEntry.rep);
      }
    }
  }
  function trampoline9(handle) {
    const handleEntry = rscTableRemove(handleTable4, handle);
    if (handleEntry.own) {
      const rsc = captureTable4.get(handleEntry.rep);
      if (rsc) {
        captureTable4.delete(handleEntry.rep);
        STORE_TRAP.disposed.add(rsc);
        if (rsc[symbolDispose]) rsc[symbolDispose]();
      } else if (TerminalOutput[symbolCabiDispose]) {
        TerminalOutput[symbolCabiDispose](handleEntry.rep);
      }
    }
  }
  let trampoline10 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 10,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline10.manuallyAsync,
    paramLiftFns: [(_liftFlatResult({
      caseMetas: [['ok', null, 0, 0, 0, []],['err', null, 0, 0, 0, []],],
      variantSize32: 1,
      variantAlign32: 1,
      variantPayloadOffset32: 1,
      variantFlatCount: 1,
      variantPayloadFlatTypes: [],
    }))],
    resultLowerFns: [],
    hasResultPointer: false,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: null,
    stringEncoding: 'utf8',
    getMemoryFn: () => null,
    getReallocFn: undefined,
    importFn: _trampoline10,
  });
  let trampoline11 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 11,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline11.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 0))],
    resultLowerFns: [(_lowerFlatOption({
      caseMetas: [
      [ 'none', null, 0, 0, 0 ],
      [ 'some', _jcoLowerFn4(), 1, 1, 1],
      ],
      variantSize32: 2,
      variantAlign32: 1,
      variantPayloadOffset32: 1,
      variantFlatCount: 2,
      payloadMaybeNull: false,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline11,
  });
  let trampoline12 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 12,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline12.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatRecord({ fieldMetas: [['lower', _lowerFlatU64, 8, 8 ],['upper', _lowerFlatU64, 8, 8 ],], size32: 16, align32: 8 })), 24, 8, 8 ],
      [ 'err', _jcoLowerFn4(), 24, 8, 8 ],
      ],
      variantSize32: 24,
      variantAlign32: 8,
      variantPayloadOffset32: 8,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline12,
  });
  let trampoline13 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 13,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline13.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 6))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatOption({
        caseMetas: [
        [ 'none', null, 0, 0, 0 ],
        [ 'some', (_lowerFlatRecord({ fieldMetas: [['type', _jcoLowerFn10(), 1, 1 ],['name', _lowerFlatStringAny, 8, 4 ],], size32: 12, align32: 4 })), 12, 4, 3],
        ],
        variantSize32: 16,
        variantAlign32: 4,
        variantPayloadOffset32: 4,
        variantFlatCount: 4,
        payloadMaybeNull: false,
      })), 20, 4, 4 ],
      [ 'err', _jcoLowerFn4(), 20, 4, 4 ],
      ],
      variantSize32: 20,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 5,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: () => realloc0,
    importFn: _trampoline13,
  });
  let trampoline14 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 14,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline14.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5)),(_liftFlatFlags({ names: ['symlinkFollow'], size32: 1, align32: 1, intSizeBytes: 1 })),_liftFlatStringAny],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatRecord({ fieldMetas: [['lower', _lowerFlatU64, 8, 8 ],['upper', _lowerFlatU64, 8, 8 ],], size32: 16, align32: 8 })), 24, 8, 8 ],
      [ 'err', _jcoLowerFn4(), 24, 8, 8 ],
      ],
      variantSize32: 24,
      variantAlign32: 8,
      variantPayloadOffset32: 8,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline14,
  });
  let trampoline15 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 15,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline15.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatFlags({ names: ['read','write','fileIntegritySync','dataIntegritySync','requestedWriteSync','mutateDirectory'], size32: 1, align32: 1, intSizeBytes: 1 })), 2, 1, 1 ],
      [ 'err', _jcoLowerFn4(), 2, 1, 1 ],
      ],
      variantSize32: 2,
      variantAlign32: 1,
      variantPayloadOffset32: 1,
      variantFlatCount: 2,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline15,
  });
  let trampoline16 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 16,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline16.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', _jcoLowerFn10(), 2, 1, 1 ],
      [ 'err', _jcoLowerFn4(), 2, 1, 1 ],
      ],
      variantSize32: 2,
      variantAlign32: 1,
      variantPayloadOffset32: 1,
      variantFlatCount: 2,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline16,
  });
  let trampoline17 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 17,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline17.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', _jcoLowerFn0(), 8, 4, 4 ],
      [ 'err', _jcoLowerFn4(), 8, 4, 4 ],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline17,
  });
  let trampoline18 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 18,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline18.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatOwn({
        componentIdx: 0,
        tableIdx: 6,
        lowerFn: 
        function lowerImportedOwnedHost_DirectoryEntryStream(obj) {
          if (!(obj instanceof DirectoryEntryStream)) {
            throw new TypeError('Resource error: Not a valid \"DirectoryEntryStream\" resource.');
          }
          let handle = obj[symbolRscHandle];
          if (!handle) {
            const rep = (obj[symbolRscRep] ?? ++captureCnt6) >>> 0;
            captureTable6.set(rep, obj);
            handle = rscTableCreateOwn(handleTable6, rep);
          }
          return handle;
        }
        ,
      })), 8, 4, 4 ],
      [ 'err', _jcoLowerFn4(), 8, 4, 4 ],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline18,
  });
  let trampoline19 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 19,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline19.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5)),(_liftFlatFlags({ names: ['symlinkFollow'], size32: 1, align32: 1, intSizeBytes: 1 })),_liftFlatStringAny],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatRecord({ fieldMetas: [['type', _jcoLowerFn10(), 1, 1 ],['linkCount', _lowerFlatU64, 8, 8 ],['size', _lowerFlatU64, 8, 8 ],['dataAccessTimestamp', _jcoLowerFn22(), 24, 8 ],['dataModificationTimestamp', _jcoLowerFn22(), 24, 8 ],['statusChangeTimestamp', _jcoLowerFn22(), 24, 8 ],], size32: 96, align32: 8 })), 104, 8, 8 ],
      [ 'err', _jcoLowerFn4(), 104, 8, 8 ],
      ],
      variantSize32: 104,
      variantAlign32: 8,
      variantPayloadOffset32: 8,
      variantFlatCount: 13,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline19,
  });
  let trampoline20 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 20,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline20.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5)),(_liftFlatFlags({ names: ['symlinkFollow'], size32: 1, align32: 1, intSizeBytes: 1 })),_liftFlatStringAny,(_liftFlatFlags({ names: ['create','directory','exclusive','truncate'], size32: 1, align32: 1, intSizeBytes: 1 })),(_liftFlatFlags({ names: ['read','write','fileIntegritySync','dataIntegritySync','requestedWriteSync','mutateDirectory'], size32: 1, align32: 1, intSizeBytes: 1 }))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatOwn({
        componentIdx: 0,
        tableIdx: 5,
        lowerFn: 
        function lowerImportedOwnedHost_Descriptor(obj) {
          if (!(obj instanceof Descriptor)) {
            throw new TypeError('Resource error: Not a valid \"Descriptor\" resource.');
          }
          let handle = obj[symbolRscHandle];
          if (!handle) {
            const rep = (obj[symbolRscRep] ?? ++captureCnt5) >>> 0;
            captureTable5.set(rep, obj);
            handle = rscTableCreateOwn(handleTable5, rep);
          }
          return handle;
        }
        ,
      })), 8, 4, 4 ],
      [ 'err', _jcoLowerFn4(), 8, 4, 4 ],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline20,
  });
  let trampoline21 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 21,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline21.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5)),_liftFlatU64],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatOwn({
        componentIdx: 0,
        tableIdx: 2,
        lowerFn: 
        function lowerImportedOwnedHost_InputStream(obj) {
          if (!(obj instanceof InputStream)) {
            throw new TypeError('Resource error: Not a valid \"InputStream\" resource.');
          }
          let handle = obj[symbolRscHandle];
          if (!handle) {
            const rep = (obj[symbolRscRep] ?? ++captureCnt2) >>> 0;
            captureTable2.set(rep, obj);
            handle = rscTableCreateOwn(handleTable2, rep);
          }
          return handle;
        }
        ,
      })), 8, 4, 4 ],
      [ 'err', _jcoLowerFn4(), 8, 4, 4 ],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline21,
  });
  let trampoline22 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 22,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline22.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5)),_liftFlatU64],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', _jcoLowerFn0(), 8, 4, 4 ],
      [ 'err', _jcoLowerFn4(), 8, 4, 4 ],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline22,
  });
  let trampoline23 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 23,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline23.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 5))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatRecord({ fieldMetas: [['type', _jcoLowerFn10(), 1, 1 ],['linkCount', _lowerFlatU64, 8, 8 ],['size', _lowerFlatU64, 8, 8 ],['dataAccessTimestamp', _jcoLowerFn22(), 24, 8 ],['dataModificationTimestamp', _jcoLowerFn22(), 24, 8 ],['statusChangeTimestamp', _jcoLowerFn22(), 24, 8 ],], size32: 96, align32: 8 })), 104, 8, 8 ],
      [ 'err', _jcoLowerFn4(), 104, 8, 8 ],
      ],
      variantSize32: 104,
      variantAlign32: 8,
      variantPayloadOffset32: 8,
      variantFlatCount: 13,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline23,
  });
  let trampoline24 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 24,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline24.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 1))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', _lowerFlatU64, 16, 8, 8 ],
      [ 'err', _jcoLowerFn32(), 16, 8, 8 ],
      ],
      variantSize32: 16,
      variantAlign32: 8,
      variantPayloadOffset32: 8,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline24,
  });
  let trampoline25 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 25,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline25.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 1)),(_liftFlatList({
      elemLiftFn: _liftFlatU8,
      elemAlign32: 1,
      elemSize32: 1,
      typedArray: Uint8Array,
    }))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', null, 12, 4, 4 ],
      [ 'err', _jcoLowerFn32(), 12, 4, 4 ],
      ],
      variantSize32: 12,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline25,
  });
  let trampoline26 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 26,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline26.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 1))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', null, 12, 4, 4 ],
      [ 'err', _jcoLowerFn32(), 12, 4, 4 ],
      ],
      variantSize32: 12,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline26,
  });
  let trampoline27 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 27,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline27.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 2)),_liftFlatU64],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatList({
        elemLowerFn: _lowerFlatU8,
        elemSize32: 1,
        elemAlign32: 1,
        typedArray: Uint8Array,
      })), 12, 4, 4 ],
      [ 'err', _jcoLowerFn32(), 12, 4, 4 ],
      ],
      variantSize32: 12,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: () => realloc0,
    importFn: _trampoline27,
  });
  let trampoline28 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 28,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline28.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 2)),_liftFlatU64],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', (_lowerFlatList({
        elemLowerFn: _lowerFlatU8,
        elemSize32: 1,
        elemAlign32: 1,
        typedArray: Uint8Array,
      })), 12, 4, 4 ],
      [ 'err', _jcoLowerFn32(), 12, 4, 4 ],
      ],
      variantSize32: 12,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: () => realloc0,
    importFn: _trampoline28,
  });
  let trampoline29 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 29,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline29.manuallyAsync,
    paramLiftFns: [(_liftFlatBorrow.bind(null, 1)),(_liftFlatList({
      elemLiftFn: _liftFlatU8,
      elemAlign32: 1,
      elemSize32: 1,
      typedArray: Uint8Array,
    }))],
    resultLowerFns: [(_lowerFlatResult({
      caseMetas: [
      [ 'ok', null, 12, 4, 4 ],
      [ 'err', _jcoLowerFn32(), 12, 4, 4 ],
      ],
      variantSize32: 12,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 3,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline29,
  });
  let trampoline30 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 30,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline30.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [(_lowerFlatList({
      elemLowerFn: (_lowerFlatTuple({ elemLowerMetas: [[_lowerFlatStringAny, 8, 4],[_lowerFlatStringAny, 8, 4],], size32: 16, align32: 4 })),
      elemSize32: 16,
      elemAlign32: 4,
      typedArray: undefined,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: () => realloc0,
    importFn: _trampoline30,
  });
  let trampoline31 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 31,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline31.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [(_lowerFlatList({
      elemLowerFn: (_lowerFlatTuple({ elemLowerMetas: [[(_lowerFlatOwn({
        componentIdx: 0,
        tableIdx: 5,
        lowerFn: 
        function lowerImportedOwnedHost_Descriptor(obj) {
          if (!(obj instanceof Descriptor)) {
            throw new TypeError('Resource error: Not a valid \"Descriptor\" resource.');
          }
          let handle = obj[symbolRscHandle];
          if (!handle) {
            const rep = (obj[symbolRscRep] ?? ++captureCnt5) >>> 0;
            captureTable5.set(rep, obj);
            handle = rscTableCreateOwn(handleTable5, rep);
          }
          return handle;
        }
        ,
      })), 4, 4],[_lowerFlatStringAny, 8, 4],], size32: 12, align32: 4 })),
      elemSize32: 12,
      elemAlign32: 4,
      typedArray: undefined,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: () => realloc0,
    importFn: _trampoline31,
  });
  let trampoline32 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 32,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline32.manuallyAsync,
    paramLiftFns: [_liftFlatU64],
    resultLowerFns: [(_lowerFlatList({
      elemLowerFn: _lowerFlatU8,
      elemSize32: 1,
      elemAlign32: 1,
      typedArray: Uint8Array,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: () => realloc0,
    importFn: _trampoline32,
  });
  let trampoline33 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 33,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline33.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [(_lowerFlatOption({
      caseMetas: [
      [ 'none', null, 0, 0, 0 ],
      [ 'some', (_lowerFlatOwn({
        componentIdx: 0,
        tableIdx: 3,
        lowerFn: 
        function lowerImportedOwnedHost_TerminalInput(obj) {
          if (!(obj instanceof TerminalInput)) {
            throw new TypeError('Resource error: Not a valid \"TerminalInput\" resource.');
          }
          let handle = obj[symbolRscHandle];
          if (!handle) {
            const rep = (obj[symbolRscRep] ?? ++captureCnt3) >>> 0;
            captureTable3.set(rep, obj);
            handle = rscTableCreateOwn(handleTable3, rep);
          }
          return handle;
        }
        ,
      })), 4, 4, 1],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
      payloadMaybeNull: false,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline33,
  });
  let trampoline34 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 34,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline34.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [(_lowerFlatOption({
      caseMetas: [
      [ 'none', null, 0, 0, 0 ],
      [ 'some', (_lowerFlatOwn({
        componentIdx: 0,
        tableIdx: 4,
        lowerFn: 
        function lowerImportedOwnedHost_TerminalOutput(obj) {
          if (!(obj instanceof TerminalOutput)) {
            throw new TypeError('Resource error: Not a valid \"TerminalOutput\" resource.');
          }
          let handle = obj[symbolRscHandle];
          if (!handle) {
            const rep = (obj[symbolRscRep] ?? ++captureCnt4) >>> 0;
            captureTable4.set(rep, obj);
            handle = rscTableCreateOwn(handleTable4, rep);
          }
          return handle;
        }
        ,
      })), 4, 4, 1],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
      payloadMaybeNull: false,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline34,
  });
  let trampoline35 = _lowerImportBackwardsCompat.bind(null, {
    trampolineIdx: 35,
    componentIdx: 0,
    isAsync: false,
    isManualAsync: _trampoline35.manuallyAsync,
    paramLiftFns: [],
    resultLowerFns: [(_lowerFlatOption({
      caseMetas: [
      [ 'none', null, 0, 0, 0 ],
      [ 'some', (_lowerFlatOwn({
        componentIdx: 0,
        tableIdx: 4,
        lowerFn: 
        function lowerImportedOwnedHost_TerminalOutput(obj) {
          if (!(obj instanceof TerminalOutput)) {
            throw new TypeError('Resource error: Not a valid \"TerminalOutput\" resource.');
          }
          let handle = obj[symbolRscHandle];
          if (!handle) {
            const rep = (obj[symbolRscRep] ?? ++captureCnt4) >>> 0;
            captureTable4.set(rep, obj);
            handle = rscTableCreateOwn(handleTable4, rep);
          }
          return handle;
        }
        ,
      })), 4, 4, 1],
      ],
      variantSize32: 8,
      variantAlign32: 4,
      variantPayloadOffset32: 4,
      variantFlatCount: 2,
      payloadMaybeNull: false,
    }))],
    hasResultPointer: true,
    funcTypeIsAsync: false,
    getCallbackFn: () => null,
    getPostReturnFn: () => null,
    isCancellable: false,
    memoryIdx: 0,
    stringEncoding: 'utf8',
    getMemoryFn: () => memory0,
    getReallocFn: undefined,
    importFn: _trampoline35,
  });
  ({ exports: exports0 } = yield instantiateCore(yield module2));
  ({ exports: exports1 } = yield instantiateCore(yield module0, {
    __proto__: null,
    ["wasi_snapshot_preview1"]: {
      __proto__: null,
      ["environ_get"]: Object.assign(exports0["1"], { _jcoMaySuspend: false }),
      ["environ_sizes_get"]: Object.assign(exports0["2"], { _jcoMaySuspend: false }),
      ["fd_close"]: Object.assign(exports0["3"], { _jcoMaySuspend: false }),
      ["fd_fdstat_get"]: Object.assign(exports0["4"], { _jcoMaySuspend: false }),
      ["fd_filestat_get"]: Object.assign(exports0["5"], { _jcoMaySuspend: false }),
      ["fd_prestat_dir_name"]: Object.assign(exports0["7"], { _jcoMaySuspend: false }),
      ["fd_prestat_get"]: Object.assign(exports0["6"], { _jcoMaySuspend: false }),
      ["fd_read"]: Object.assign(exports0["8"], { _jcoMaySuspend: false }),
      ["fd_readdir"]: Object.assign(exports0["9"], { _jcoMaySuspend: false }),
      ["fd_write"]: Object.assign(exports0["10"], { _jcoMaySuspend: false }),
      ["path_filestat_get"]: Object.assign(exports0["11"], { _jcoMaySuspend: false }),
      ["path_open"]: Object.assign(exports0["12"], { _jcoMaySuspend: false }),
      ["proc_exit"]: Object.assign(exports0["13"], { _jcoMaySuspend: false }),
      ["random_get"]: Object.assign(exports0["0"], { _jcoMaySuspend: false }),
    },
  }));
  ({ exports: exports2 } = yield instantiateCore(yield module1, {
    __proto__: null,
    ["__main_module__"]: {
      __proto__: null,
      ["cabi_realloc"]: Object.assign(exports1.cabi_realloc, { _jcoMaySuspend: false }),
    },
    ["env"]: {
      __proto__: null,
      ["memory"]: exports1.memory,
    },
    ["wasi:cli/environment@0.2.12"]: {
      __proto__: null,
      ["get-environment"]: Object.assign(exports0["33"], { _jcoMaySuspend: false }),
    },
    ["wasi:cli/exit@0.2.12"]: {
      __proto__: null,
      ["exit"]: Object.assign(_guardTrap(0, trampoline10, false), { _jcoMaySuspend: false }),
    },
    ["wasi:cli/stderr@0.2.12"]: {
      __proto__: null,
      ["get-stderr"]: Object.assign(_guardTrap(0, trampoline5, false), { _jcoMaySuspend: false }),
    },
    ["wasi:cli/stdin@0.2.12"]: {
      __proto__: null,
      ["get-stdin"]: Object.assign(_guardTrap(0, trampoline6, false), { _jcoMaySuspend: false }),
    },
    ["wasi:cli/stdout@0.2.12"]: {
      __proto__: null,
      ["get-stdout"]: Object.assign(_guardTrap(0, trampoline7, false), { _jcoMaySuspend: false }),
    },
    ["wasi:cli/terminal-input@0.2.12"]: {
      __proto__: null,
      ["[resource-drop]terminal-input"]: Object.assign(_guardTrap(0, _guardMayLeave(0, trampoline8), true), { _jcoMaySuspend: false }),
    },
    ["wasi:cli/terminal-output@0.2.12"]: {
      __proto__: null,
      ["[resource-drop]terminal-output"]: Object.assign(_guardTrap(0, _guardMayLeave(0, trampoline9), true), { _jcoMaySuspend: false }),
    },
    ["wasi:cli/terminal-stderr@0.2.12"]: {
      __proto__: null,
      ["get-terminal-stderr"]: Object.assign(exports0["38"], { _jcoMaySuspend: false }),
    },
    ["wasi:cli/terminal-stdin@0.2.12"]: {
      __proto__: null,
      ["get-terminal-stdin"]: Object.assign(exports0["36"], { _jcoMaySuspend: false }),
    },
    ["wasi:cli/terminal-stdout@0.2.12"]: {
      __proto__: null,
      ["get-terminal-stdout"]: Object.assign(exports0["37"], { _jcoMaySuspend: false }),
    },
    ["wasi:filesystem/preopens@0.2.6"]: {
      __proto__: null,
      ["get-directories"]: Object.assign(exports0["34"], { _jcoMaySuspend: false }),
    },
    ["wasi:filesystem/types@0.2.12"]: {
      __proto__: null,
      ["[method]descriptor.append-via-stream"]: Object.assign(exports0["20"], { _jcoMaySuspend: false }),
      ["[method]descriptor.get-flags"]: Object.assign(exports0["18"], { _jcoMaySuspend: false }),
      ["[method]descriptor.get-type"]: Object.assign(exports0["19"], { _jcoMaySuspend: false }),
      ["[method]descriptor.metadata-hash"]: Object.assign(exports0["15"], { _jcoMaySuspend: false }),
      ["[method]descriptor.metadata-hash-at"]: Object.assign(exports0["17"], { _jcoMaySuspend: false }),
      ["[method]descriptor.open-at"]: Object.assign(exports0["23"], { _jcoMaySuspend: false }),
      ["[method]descriptor.read-directory"]: Object.assign(exports0["21"], { _jcoMaySuspend: false }),
      ["[method]descriptor.read-via-stream"]: Object.assign(exports0["24"], { _jcoMaySuspend: false }),
      ["[method]descriptor.stat"]: Object.assign(exports0["26"], { _jcoMaySuspend: false }),
      ["[method]descriptor.stat-at"]: Object.assign(exports0["22"], { _jcoMaySuspend: false }),
      ["[method]descriptor.write-via-stream"]: Object.assign(exports0["25"], { _jcoMaySuspend: false }),
      ["[method]directory-entry-stream.read-directory-entry"]: Object.assign(exports0["16"], { _jcoMaySuspend: false }),
      ["[resource-drop]descriptor"]: Object.assign(_guardTrap(0, _guardMayLeave(0, trampoline2), true), { _jcoMaySuspend: false }),
      ["[resource-drop]directory-entry-stream"]: Object.assign(_guardTrap(0, _guardMayLeave(0, trampoline1), true), { _jcoMaySuspend: false }),
      ["filesystem-error-code"]: Object.assign(exports0["14"], { _jcoMaySuspend: false }),
    },
    ["wasi:io/error@0.2.12"]: {
      __proto__: null,
      ["[resource-drop]error"]: Object.assign(_guardTrap(0, _guardMayLeave(0, trampoline0), true), { _jcoMaySuspend: false }),
    },
    ["wasi:io/streams@0.2.12"]: {
      __proto__: null,
      ["[method]input-stream.blocking-read"]: Object.assign(exports0["30"], { _jcoMaySuspend: false }),
      ["[method]input-stream.read"]: Object.assign(exports0["31"], { _jcoMaySuspend: false }),
      ["[method]output-stream.blocking-flush"]: Object.assign(exports0["29"], { _jcoMaySuspend: false }),
      ["[method]output-stream.blocking-write-and-flush"]: Object.assign(exports0["32"], { _jcoMaySuspend: false }),
      ["[method]output-stream.check-write"]: Object.assign(exports0["27"], { _jcoMaySuspend: false }),
      ["[method]output-stream.write"]: Object.assign(exports0["28"], { _jcoMaySuspend: false }),
      ["[resource-drop]input-stream"]: Object.assign(_guardTrap(0, _guardMayLeave(0, trampoline4), true), { _jcoMaySuspend: false }),
      ["[resource-drop]output-stream"]: Object.assign(_guardTrap(0, _guardMayLeave(0, trampoline3), true), { _jcoMaySuspend: false }),
    },
    ["wasi:random/random@0.2.12"]: {
      __proto__: null,
      ["get-random-bytes"]: Object.assign(exports0["35"], { _jcoMaySuspend: false }),
    },
  }));
  memory0 = exports1.memory;
  realloc0 = guardCannotLeave(0, (oldPtr, oldSize, align, newSize) => exports2.cabi_import_realloc(oldPtr, oldSize, align, newSize) >>> 0, true);
  
  let hasJspi= false;
  try {
    hasJspi= typeof WebAssembly !== 'undefined' && typeof WebAssembly.promising === 'function';
  } catch {}
  
  
  realloc0Async = realloc0;
  if (hasJspi) {
    try {
      const realloc0Promising = guardCannotLeave(0, WebAssembly.promising(exports2.cabi_import_realloc), true);
      realloc0Async = async (oldPtr, oldSize, align, newSize) => (await realloc0Promising(oldPtr, oldSize, align, newSize)) >>> 0;
    } catch(err) {}
  }
  
  ({ exports: exports3 } = yield instantiateCore(yield module3, {
    __proto__: null,
    ["actual"]: {
      __proto__: null,
      ["0"]: Object.assign(exports2.random_get, { _jcoMaySuspend: false }),
      ["1"]: Object.assign(exports2.environ_get, { _jcoMaySuspend: false }),
      ["10"]: Object.assign(exports2.fd_write, { _jcoMaySuspend: false }),
      ["11"]: Object.assign(exports2.path_filestat_get, { _jcoMaySuspend: false }),
      ["12"]: Object.assign(exports2.path_open, { _jcoMaySuspend: false }),
      ["13"]: Object.assign(exports2.proc_exit, { _jcoMaySuspend: false }),
      ["14"]: Object.assign(_guardTrap(0, trampoline11, false), { _jcoMaySuspend: false }),
      ["15"]: Object.assign(_guardTrap(0, trampoline12, false), { _jcoMaySuspend: false }),
      ["16"]: Object.assign(_guardTrap(0, trampoline13, false), { _jcoMaySuspend: false }),
      ["17"]: Object.assign(_guardTrap(0, trampoline14, false), { _jcoMaySuspend: false }),
      ["18"]: Object.assign(_guardTrap(0, trampoline15, false), { _jcoMaySuspend: false }),
      ["19"]: Object.assign(_guardTrap(0, trampoline16, false), { _jcoMaySuspend: false }),
      ["2"]: Object.assign(exports2.environ_sizes_get, { _jcoMaySuspend: false }),
      ["20"]: Object.assign(_guardTrap(0, trampoline17, false), { _jcoMaySuspend: false }),
      ["21"]: Object.assign(_guardTrap(0, trampoline18, false), { _jcoMaySuspend: false }),
      ["22"]: Object.assign(_guardTrap(0, trampoline19, false), { _jcoMaySuspend: false }),
      ["23"]: Object.assign(_guardTrap(0, trampoline20, false), { _jcoMaySuspend: false }),
      ["24"]: Object.assign(_guardTrap(0, trampoline21, false), { _jcoMaySuspend: false }),
      ["25"]: Object.assign(_guardTrap(0, trampoline22, false), { _jcoMaySuspend: false }),
      ["26"]: Object.assign(_guardTrap(0, trampoline23, false), { _jcoMaySuspend: false }),
      ["27"]: Object.assign(_guardTrap(0, trampoline24, false), { _jcoMaySuspend: false }),
      ["28"]: Object.assign(_guardTrap(0, trampoline25, false), { _jcoMaySuspend: false }),
      ["29"]: Object.assign(_guardTrap(0, trampoline26, false), { _jcoMaySuspend: false }),
      ["3"]: Object.assign(exports2.fd_close, { _jcoMaySuspend: false }),
      ["30"]: Object.assign(_guardTrap(0, trampoline27, false), { _jcoMaySuspend: false }),
      ["31"]: Object.assign(_guardTrap(0, trampoline28, false), { _jcoMaySuspend: false }),
      ["32"]: Object.assign(_guardTrap(0, trampoline29, false), { _jcoMaySuspend: false }),
      ["33"]: Object.assign(_guardTrap(0, trampoline30, false), { _jcoMaySuspend: false }),
      ["34"]: Object.assign(_guardTrap(0, trampoline31, false), { _jcoMaySuspend: false }),
      ["35"]: Object.assign(_guardTrap(0, trampoline32, false), { _jcoMaySuspend: false }),
      ["36"]: Object.assign(_guardTrap(0, trampoline33, false), { _jcoMaySuspend: false }),
      ["37"]: Object.assign(_guardTrap(0, trampoline34, false), { _jcoMaySuspend: false }),
      ["38"]: Object.assign(_guardTrap(0, trampoline35, false), { _jcoMaySuspend: false }),
      ["4"]: Object.assign(exports2.fd_fdstat_get, { _jcoMaySuspend: false }),
      ["5"]: Object.assign(exports2.fd_filestat_get, { _jcoMaySuspend: false }),
      ["6"]: Object.assign(exports2.fd_prestat_get, { _jcoMaySuspend: false }),
      ["7"]: Object.assign(exports2.fd_prestat_dir_name, { _jcoMaySuspend: false }),
      ["8"]: Object.assign(exports2.fd_read, { _jcoMaySuspend: false }),
      ["9"]: Object.assign(exports2.fd_readdir, { _jcoMaySuspend: false }),
    },
    ["shim"]: {
      __proto__: null,
      ["$imports"]: exports0.$imports,
    },
  }));
  realloc1 = guardCannotLeave(0, (oldPtr, oldSize, align, newSize) => exports1.cabi_realloc(oldPtr, oldSize, align, newSize) >>> 0, true);
  
  realloc1Async = realloc1;
  if (hasJspi) {
    try {
      const realloc1Promising = guardCannotLeave(0, WebAssembly.promising(exports1.cabi_realloc), true);
      realloc1Async = async (oldPtr, oldSize, align, newSize) => (await realloc1Promising(oldPtr, oldSize, align, newSize)) >>> 0;
    } catch(err) {}
  }
  
  postReturn0 = guardCannotLeave(0, exports1.cabi_post_generate, false);
  
  postReturn0Async = postReturn0;
  if (hasJspi) {
    try {
      postReturn0Async = guardCannotLeave(0, WebAssembly.promising(exports1.cabi_post_generate), false);
    } catch(err) {}
  }
  
  postReturn1 = guardCannotLeave(0, exports1["cabi_post_generate-types"], false);
  
  postReturn1Async = postReturn1;
  if (hasJspi) {
    try {
      postReturn1Async = guardCannotLeave(0, WebAssembly.promising(exports1["cabi_post_generate-types"]), false);
    } catch(err) {}
  }
  
  postReturn2 = guardCannotLeave(0, exports1["cabi_post_unpack-wit"], false);
  
  postReturn2Async = postReturn2;
  if (hasJspi) {
    try {
      postReturn2Async = guardCannotLeave(0, WebAssembly.promising(exports1["cabi_post_unpack-wit"]), false);
    } catch(err) {}
  }
  
  postReturn3 = guardCannotLeave(0, exports1["cabi_post_local:js-component-bindgen/scripts#create-world"], false);
  
  postReturn3Async = postReturn3;
  if (hasJspi) {
    try {
      postReturn3Async = guardCannotLeave(0, WebAssembly.promising(exports1["cabi_post_local:js-component-bindgen/scripts#create-world"]), false);
    } catch(err) {}
  }
  
  postReturn4 = guardCannotLeave(0, exports1["cabi_post_local:js-component-bindgen/scripts#create-component"], false);
  
  postReturn4Async = postReturn4;
  if (hasJspi) {
    try {
      postReturn4Async = guardCannotLeave(0, WebAssembly.promising(exports1["cabi_post_local:js-component-bindgen/scripts#create-component"]), false);
    } catch(err) {}
  }
  
  exports1Generate = exports1.generate;
  exports1GenerateTypes = exports1["generate-types"];
  exports1UnpackWit = exports1["unpack-wit"];
  scriptsCreateWorld = exports1["local:js-component-bindgen/scripts#create-world"];
  scriptsCreateComponent = exports1["local:js-component-bindgen/scripts#create-component"];
  const scripts = {
    createComponent: createComponent,
    createWorld: createWorld,
    
  };
  
  return { _util: { stop: _stopInstance, whenIdle: _whenIdle,/** Test whether a value is a declared WIT result error from this instance. */
  isComponentError: value => value instanceof ComponentError, }, scripts, generate, generateTypes, "local:js-component-bindgen/scripts": scripts, unpackWit,  };
})();
let promise, resolve, reject;
function normalizeInstantiationError(e) {
  // Native JSPI rejects a suspending import called from a
  // core start function before entering its JS wrapper.
  // At component instantiation time that always means the
  // implicit synchronous task attempted to block.
  if (typeof WebAssembly !== 'undefined' && typeof WebAssembly.SuspendError === 'function' && e instanceof WebAssembly.SuspendError) {
    return new WebAssembly.RuntimeError('cannot block a synchronous task before returning');
  }
  return e;
}
function runNext(value) {
  try {
    let done;
    do {
      ({ value, done } = gen.next(value));
    } while (!(value instanceof Promise) && !done);
    if (done) {
      return resolve ? resolve(value) : value;
    }
    if (!promise) promise = new Promise((_resolve, _reject) => (resolve = _resolve, reject= _reject));
    value.then(runNext, e => reject(normalizeInstantiationError(e)));
  }
  catch (e) {
    e = normalizeInstantiationError(e);
    if (reject) reject(e);
    else throw e;
  }
}
const maybeSyncReturn = runNext(null);
return promise || maybeSyncReturn;
};

export const _util = {
  
  
}

