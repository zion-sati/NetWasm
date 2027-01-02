import net, { Server, Socket } from "node:net";
import { once } from "node:events";
import { isMainThread, parentPort } from "worker_threads";
// dist/nodejs/workers/resource-worker.js
function Router() {
	const _hooks = {
		beforeAll: null,
		ops: /* @__PURE__ */ new Map()
	};
	if (isMainThread || !parentPort) throw new Error("Router can only be used in worker threads");
	parentPort.on("message", async (msg) => {
		const { _reply, _condvar, ...rest } = msg;
		let result, error, transfer = [];
		try {
			if (_hooks.beforeAll) _hooks.beforeAll(rest);
			const handler = _hooks.ops.get(rest.op);
			if (!handler) throw new Error(`Unknown op ${rest.op}`);
			const outcome = await handler(rest);
			if (outcome && Array.isArray(outcome.transferable)) {
				result = outcome.result;
				transfer = outcome.transferable;
			} else result = outcome;
		} catch (err) {
			error = serializeError(err);
		}
		_reply.postMessage({
			result,
			error
		}, transfer);
		_reply.close();
		if (_condvar) notify(_condvar);
	});
	return {
		beforeAll(fn) {
			_hooks.beforeAll = fn;
			return this;
		},
		op(name, fn) {
			_hooks.ops.set(name, fn);
			return this;
		}
	};
}
function serializeError(err) {
	if (!(err instanceof Error)) return err;
	const serialized = {
		__resourceWorkerError: true,
		name: err.name,
		message: err.message,
		stack: err.stack
	};
	for (const key of Reflect.ownKeys(err)) serialized[key] = err[key];
	if (err.cause !== void 0) serialized.cause = serializeError(err.cause);
	return serialized;
}
function notify(condvar) {
	const lock = new Int32Array(condvar);
	Atomics.store(lock, 0, 1);
	Atomics.notify(lock, 0, 1);
}
// dist/nodejs/sockets/address.js
const tupleToIpv6 = (segments) => {
	if (segments.length !== 8) return null;
	return segments.map((segment) => segment.toString(16)).join(":");
};
const tupleToIpv4 = (segments) => {
	if (segments.length !== 4) return null;
	return segments.map((segment) => segment.toString(10)).join(".");
};
const ipv6ToTuple = (ipv6) => {
	const [lhs, rhs = ""] = ipv6.includes("::") ? ipv6.split("::") : [ipv6];
	const lhsParts = lhs === "" ? [] : lhs.split(":");
	const rhsParts = rhs === "" ? [] : rhs.split(":");
	return [
		...lhsParts,
		...Array(8 - lhsParts.length - rhsParts.length).fill(0),
		...rhsParts
	].map((segment) => {
		const val = parseInt(segment, 16);
		if (val < 0 || val > 65535 || Number.isNaN(val)) throw new Error(`Invalid IPv6 segment: ${segment}`);
		return val;
	});
};
const ipv4ToTuple = (ipv4) => {
	return ipv4.split(".").map((segment) => {
		const val = parseInt(segment, 10);
		if (val < 0 || val > 255 || Number.isNaN(val)) throw new Error(`Invalid IPv4 segment: ${segment}`);
		return val;
	});
};
const isWildcardIpAddress = ({ val: { address } }) => address.every((b) => b === 0);
const ipAddressConflict = (a, b) => a.tag === b.tag && Number(a.val.port) === Number(b.val.port) && Number(a.val.port) !== 0 && (isWildcardIpAddress(a) || isWildcardIpAddress(b) || a.val.address.every((segment, idx) => segment === b.val.address[idx]));
/**
* Serialize a socket‐address to text.
* @param {{tag:string,val:{address:number[]}}} ipAddr
* @returns {string|null}
*/
const serializeIpAddress = ({ tag, val: { address } }) => {
	switch (tag) {
		case "ipv4": return tupleToIpv4(address);
		case "ipv6": return tupleToIpv6(address);
		default: throw new Error(`Unknown IP tag: ${tag}`);
	}
};
/**
* Create a socket‐address object.
* @param {'ipv4'|'ipv6'} family
* @param {string} host IP text
* @param {number|bigint} port
* @returns {{tag:string,val:Object}}
*/
const makeIpAddress = (family, host, port) => {
	let address;
	switch (family) {
		case "ipv4":
			address = ipv4ToTuple(host);
			break;
		case "ipv6":
			address = ipv6ToTuple(host);
			break;
		default: throw new Error(`Unknown IP family: ${family}`);
	}
	const base = {
		address,
		port
	};
	return family === "ipv4" ? {
		tag: "ipv4",
		val: base
	} : {
		tag: "ipv6",
		val: {
			...base,
			flowInfo: 0,
			scopeId: 0
		}
	};
};
// dist/nodejs/sockets/error.js
const ERROR_MAP = {
	EACCES: "access-denied",
	EPERM: "access-denied",
	EOPNOTSUPP: "not-supported",
	ENOPROTOOPT: "not-supported",
	EPFNOSUPPORT: "not-supported",
	EPROTONOSUPPORT: "not-supported",
	ESOCKTNOSUPPORT: "not-supported",
	EINVAL: "invalid-argument",
	EAFNOSUPPORT: "invalid-argument",
	ENOMEM: "out-of-memory",
	ENOBUFS: "out-of-memory",
	ETIMEDOUT: "timeout",
	EADDRINUSE: "address-in-use",
	EADDRNOTAVAIL: "address-not-bindable",
	EHOSTUNREACH: "remote-unreachable",
	EHOSTDOWN: "remote-unreachable",
	ENETUNREACH: "remote-unreachable",
	ENETDOWN: "remote-unreachable",
	ENONET: "remote-unreachable",
	ECONNREFUSED: "connection-refused",
	EPIPE: "connection-broken",
	ECONNRESET: "connection-reset",
	ECONNABORTED: "connection-aborted",
	EMSGSIZE: "datagram-too-large",
	ENOTCONN: "invalid-state",
	EISCONN: "invalid-state",
	EALREADY: "invalid-state",
	EDESTADDRREQ: "invalid-argument"
};
const CODE_MAP = {
	4053: "invalid-state",
	4083: "invalid-state",
	ENOTCONN: "invalid-state",
	EBADF: "invalid-state",
	EACCES: "access-denied",
	EPERM: "access-denied",
	ENOTSUP: "not-supported",
	EOPNOTSUPP: "not-supported",
	ENOPROTOOPT: "not-supported",
	EPFNOSUPPORT: "not-supported",
	EPROTONOSUPPORT: "not-supported",
	ESOCKTNOSUPPORT: "not-supported",
	EINVAL: "invalid-argument",
	EAFNOSUPPORT: "invalid-argument",
	ENOMEM: "out-of-memory",
	ENOBUFS: "out-of-memory",
	4090: "address-not-bindable",
	EADDRNOTAVAIL: "address-not-bindable",
	4091: "address-in-use",
	EADDRINUSE: "address-in-use",
	EHOSTUNREACH: "remote-unreachable",
	EHOSTDOWN: "remote-unreachable",
	ENETUNREACH: "remote-unreachable",
	ENETDOWN: "remote-unreachable",
	ENONET: "remote-unreachable",
	ECONNREFUSED: "connection-refused",
	EPIPE: "connection-broken",
	ECONNRESET: "connection-reset",
	ECONNABORTED: "connection-aborted",
	EMSGSIZE: "datagram-too-large"
};
/**
* Custom error for Socket operations with JCO compatible payload.
*
* https://bytecodealliance.github.io/jco/wit-type-representations.html#result-considerations-idiomatic-js-errors-for-host-implementations
*/
var SocketError = class SocketError extends Error {
	payload;
	/**
	* @param {string} tag        – machine‐readable error tag
	* @param {string} [message]  – human‐readable message
	* @param {any}    [val]      – optional extra data
	*/
	constructor(tag, message = void 0, val = void 0, opts = {}) {
		super(message ?? `Error: ${tag}`, { cause: opts.cause });
		this.name = "SocketError";
		this.payload = val !== void 0 ? {
			tag,
			val
		} : { tag };
	}
	/**
	* Create or rewrap an error into SocketError
	* @param {any} err – number, string, Error, or SocketError
	*/
	static from(err) {
		if (err instanceof SocketError) return err;
		let tag, message, val;
		if (typeof err === "number") {
			tag = CODE_MAP[err] ?? "other";
			message = `Error code ${err}`;
			if (tag === "other") val = message;
		} else if (typeof err === "string") {
			tag = ERROR_MAP[err] ?? "other";
			if (tag === "other") val = err;
		} else if (err && typeof err.code === "string") {
			tag = ERROR_MAP[err.code] ?? "other";
			message = err.message;
			if (tag === "other") val = err.code;
		} else if (err && typeof err.message === "string" && ERROR_MAP[err.message]) {
			tag = ERROR_MAP[err.message];
			message = err.message;
		} else {
			tag = "other";
			message = err?.message;
			val = message;
		}
		return new SocketError(tag, message, val);
	}
};
// dist/nodejs/workers/tcp-worker.js
const BoundSocket = net.BoundSocket;
const sockets = /* @__PURE__ */ new Map();
let NEXT_SOCKET_ID = 0n;
Router().beforeAll((msg) => {
	if (msg.op !== "tcp-create" && !sockets.has(msg.socketId)) throw new Error("Invalid socket ID");
}).op("tcp-create", handleTcpCreate).op("tcp-bind", handleTcpBind).op("tcp-connect", handleTcpConnect).op("tcp-cancel-connect", handleTcpCancelConnect).op("tcp-listen", handleTcpListen).op("tcp-send", handleTcpSend).op("tcp-receive", handleTcpReceive).op("tcp-get-local-address", handleGetLocalAddress).op("tcp-get-remote-address", handleGetRemoteAddress).op("tcp-set-listen-backlog-size", handleTcpSetBacklogSize).op("tcp-set-keep-alive", handleTcpSetKeepAlive).op("tcp-recv-buffer-size", handleRecvBufferSize).op("tcp-send-buffer-size", handleSendBufferSize).op("tcp-dispose", handleTcpDispose);
function handleTcpCreate({ family }) {
	const socketId = NEXT_SOCKET_ID++;
	sockets.set(socketId, {
		family,
		tcp: null,
		server: null,
		bound: null,
		acceptWriter: null,
		backlog: 128,
		localAddress: null,
		keepAliveEnabled: false,
		keepAliveIdleTime: 0,
		disposed: false,
		activeStreams: 0
	});
	return { socketId };
}
async function handleTcpBind({ socketId, localAddress }) {
	const socket = sockets.get(socketId);
	const address = serializeIpAddress(localAddress);
	const port = localAddress.val.port;
	const { family } = socket;
	if ([...sockets].some(([id, { localAddress: boundAddress }]) => id !== socketId && boundAddress && ipAddressConflict(boundAddress, localAddress))) {
		const err = /* @__PURE__ */ new Error("EADDRINUSE");
		err.code = "EADDRINUSE";
		throw err;
	}
	if (BoundSocket) {
		const bound = new BoundSocket({
			host: address,
			port,
			ipv6Only: family === "ipv6"
		});
		const boundAddress = bound.address();
		socket.bound = bound;
		socket.localAddress = makeIpAddress(boundAddress.family.toLowerCase(), boundAddress.address, boundAddress.port);
		return;
	}
	const server = socket.server = createTcpServer(socket);
	const onListening = once(server, "listening");
	server.listen({
		host: address,
		port,
		backlog: socket.backlog,
		ipv6Only: family === "ipv6"
	});
	await onListening;
	const boundAddress = server.address();
	if (!boundAddress || typeof boundAddress === "string") throw new SocketError("invalid-state");
	socket.localAddress = makeIpAddress(boundAddress.family.toLowerCase(), boundAddress.address, boundAddress.port);
}
async function handleTcpConnect({ socketId, remoteAddress }) {
	const socket = sockets.get(socketId);
	const host = serializeIpAddress(remoteAddress);
	const port = remoteAddress.val.port;
	const { bound, localAddress } = socket;
	socket.bound = null;
	await closeTcpServer(socket);
	if (socket.isConnectCancelled || socket.disposed) {
		bound?.close();
		throw new Error("connect cancelled");
	}
	const tcp = socket.tcp = new Socket({
		handle: bound ?? void 0,
		allowHalfOpen: true
	});
	tcp.setKeepAlive(socket.keepAliveEnabled, socket.keepAliveIdleTime);
	const onConnect = once(tcp, "connect");
	tcp.connect({
		port,
		host,
		localAddress: !bound && localAddress ? serializeIpAddress(localAddress) : void 0,
		localPort: !bound ? localAddress?.val.port : void 0
	});
	await onConnect;
}
function handleTcpCancelConnect({ socketId }) {
	const socket = sockets.get(socketId);
	socket.isConnectCancelled = true;
	destroyTcp(socket);
}
function destroyTcp({ tcp }) {
	tcp?.destroy(tcp.connecting ? /* @__PURE__ */ new Error("connect cancelled") : void 0);
}
async function handleTcpListen({ socketId, stream }) {
	const writer = stream.getWriter();
	const socket = sockets.get(socketId);
	const { backlog, family } = socket;
	socket.acceptWriter = writer;
	let server = socket.server;
	if (!server) {
		server = socket.server = createTcpServer(socket);
		const onListening = once(server, "listening");
		const bound = socket.bound;
		socket.bound = null;
		if (bound) server.listen({
			handle: bound,
			backlog
		});
		else server.listen({
			host: family === "ipv6" ? "::" : "0.0.0.0",
			port: 0,
			backlog,
			ipv6Only: family === "ipv6"
		});
		await onListening;
	}
	const addr = server.address();
	if (addr && typeof addr === "object") socket.localAddress = makeIpAddress(family, addr.address, addr.port);
}
function createTcpServer(socket) {
	const server = new Server({
		pauseOnConnect: true,
		allowHalfOpen: true
	});
	server.on("connection", (conn) => {
		const writer = socket.acceptWriter;
		if (!writer) {
			conn.destroy();
			return;
		}
		conn.allowHalfOpen = true;
		conn.setKeepAlive(socket.keepAliveEnabled, socket.keepAliveIdleTime);
		const id = NEXT_SOCKET_ID++;
		sockets.set(id, {
			family: socket.family,
			backlog: socket.backlog,
			tcp: conn,
			server: null,
			bound: null,
			acceptWriter: null,
			localAddress: makeIpAddress(socket.family, conn.localAddress, conn.localPort),
			keepAliveEnabled: socket.keepAliveEnabled,
			keepAliveIdleTime: socket.keepAliveIdleTime,
			disposed: false,
			activeStreams: 0
		});
		writer.write({
			family: socket.family,
			socketId: id
		});
	});
	server.on("error", (err) => socket.acceptWriter?.abort(err));
	server.on("close", () => socket.acceptWriter?.close());
	return server;
}
function closeTcpServer(socket) {
	const server = socket.server;
	socket.server = null;
	if (!server) return Promise.resolve();
	return new Promise((resolve, reject) => {
		server.close((err) => err ? reject(err) : resolve());
	});
}
async function handleTcpSend({ socketId, stream }) {
	const socket = sockets.get(socketId);
	socket.activeStreams++;
	const { tcp } = socket;
	const reader = stream.getReader();
	let rejectOnSocketError;
	const socketError = new Promise((_resolve, reject) => {
		rejectOnSocketError = reject;
	});
	tcp.once("error", rejectOnSocketError);
	try {
		while (true) {
			const { done, value } = await Promise.race([reader.read(), socketError]);
			if (done) break;
			await Promise.race([new Promise((resolve, reject) => {
				tcp.write(value, (err) => err ? reject(err) : resolve());
			}), socketError]);
		}
		await new Promise((resolve, reject) => {
			tcp.end((err) => err ? reject(err) : resolve());
		});
	} catch (err) {
		reader.cancel(err).catch(() => {});
		throw err;
	} finally {
		tcp.off("error", rejectOnSocketError);
		reader.releaseLock();
		socket.activeStreams--;
		cleanupDisposedSocket(socketId, socket);
	}
}
async function handleTcpReceive({ socketId, stream }) {
	const socket = sockets.get(socketId);
	const writer = stream.getWriter();
	socket.activeStreams++;
	const { tcp } = socket;
	try {
		await new Promise((resolve, reject) => {
			let settled = false;
			let pending = Promise.resolve();
			const cleanup = () => {
				tcp.off("data", onData);
				tcp.off("end", onEnd);
				tcp.off("error", onError);
			};
			const settle = (err = null) => {
				if (settled) return;
				settled = true;
				cleanup();
				if (err) reject(err);
				else resolve();
			};
			const onData = (chunk) => {
				tcp.pause();
				pending = pending.then(async () => {
					try {
						await writer.write(chunk);
					} catch {
						settle();
						return;
					} finally {
						tcp.resume();
					}
				}, settle);
			};
			const onEnd = () => {
				pending = pending.then(async () => {
					try {
						await writer.close();
					} catch {}
					settle();
				}, settle);
			};
			const onError = (err) => {
				pending = pending.finally(() => settle(err));
			};
			writer.closed.then(() => settle(), () => settle());
			tcp.on("data", onData);
			tcp.once("end", onEnd);
			tcp.once("error", onError);
			tcp.resume();
		});
	} finally {
		writer.releaseLock();
		socket.activeStreams--;
		cleanupDisposedSocket(socketId, socket);
	}
}
function cleanupDisposedSocket(socketId, socket) {
	if (!socket.disposed || socket.activeStreams > 0) return;
	if (socket.bound) {
		socket.bound.close();
		socket.bound = null;
	}
	if (socket.server) socket.server.close();
	destroyTcp(socket);
	sockets.delete(socketId);
}
async function handleGetLocalAddress({ socketId }) {
	const socket = sockets.get(socketId);
	const address = socket.tcp?.address();
	if (address && typeof address !== "string" && "family" in address) return makeIpAddress(address.family.toLowerCase(), address.address, address.port);
	if (socket.localAddress) return socket.localAddress;
	throw new SocketError("invalid-state");
}
async function handleGetRemoteAddress({ socketId }) {
	const socket = sockets.get(socketId);
	if (!socket.tcp?.remoteFamily || !socket.tcp.remoteAddress || !socket.tcp.remotePort) throw new SocketError("invalid-state");
	return makeIpAddress(socket.tcp.remoteFamily.toLowerCase(), socket.tcp.remoteAddress, socket.tcp.remotePort);
}
function handleTcpSetBacklogSize({ socketId, value }) {
	const socket = sockets.get(socketId);
	socket.backlog = Number(value);
}
async function handleTcpSetKeepAlive({ socketId, keepAliveEnabled, keepAliveIdleTime }) {
	const socket = sockets.get(socketId);
	socket.keepAliveEnabled = keepAliveEnabled;
	socket.keepAliveIdleTime = Number(keepAliveIdleTime / 1000000000n);
	socket.tcp?.setKeepAlive(socket.keepAliveEnabled, socket.keepAliveIdleTime);
}
async function handleRecvBufferSize({ socketId }) {
	const socket = sockets.get(socketId);
	if (socket.tcp) return BigInt(socket.tcp.getRecvBufferSize());
	else return await getDefaultReceiveBufferSize();
}
async function handleSendBufferSize({ socketId }) {
	const socket = sockets.get(socketId);
	if (socket.tcp) return BigInt(socket.tcp.getSendBufferSize());
	else return await getDefaultSendBufferSize();
}
function handleTcpDispose({ socketId }) {
	const socket = sockets.get(socketId);
	if (!socket) return;
	socket.disposed = true;
	cleanupDisposedSocket(socketId, socket);
}
let _recvBufferSize;
let _sendBufferSize;
async function getDefaultBufferSizes() {
	var s = new Socket();
	s.bind(0);
	await new Promise((resolve, reject) => {
		s.once("error", reject);
		s.once("listening", resolve);
	});
	_recvBufferSize = BigInt(s.getRecvBufferSize());
	_sendBufferSize = BigInt(s.getSendBufferSize());
	s.close();
}
async function getDefaultSendBufferSize() {
	if (!_sendBufferSize) await getDefaultBufferSizes();
	return _sendBufferSize;
}
async function getDefaultReceiveBufferSize() {
	if (!_recvBufferSize) await getDefaultBufferSizes();
	return _recvBufferSize;
}
export { getDefaultReceiveBufferSize, getDefaultSendBufferSize };
