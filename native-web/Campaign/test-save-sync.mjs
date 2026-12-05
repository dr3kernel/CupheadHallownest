import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const plugin = readFileSync(new URL("HorizonSaveSync.jslib", import.meta.url), "utf8");
const primary = "/idbfs/profile/user2.dat";
const backup = primary + ".bak";
const compat = "/idbfs/profile/user2_1.5.80.11835.dat";
const stale = primary + ".new";
const other = "/idbfs/profile/user3.dat";

function fixture() {
  const LibraryManager = { library: {} };
  const local = new Map([[primary, "last valid"], [backup + "1", "older"], [compat, "last valid"],
    [stale, "ignored stale"], [other, "independent"]]);
  let persistent = new Map(local);
  const timestamps = new Map([...local.keys()].map((path) => [path, 100]));
  const pending = [];
  const scheduled = [];
  const state = { disabled: false };
  const IDBFS = {
    reconcile(source, destination, done) {
      destination.db.transaction();
      pending.at(-1).request = done;
      pending.at(-1).timestamp = source.entries[primary]?.timestamp.getTime();
    },
  };
  const auto = () => { persistent = new Map(local); };
  const fs = { sync: auto, syncInProgress: false, numPendingSync: 0 };
  const FS = {
    lookupPath: () => ({ node: { mount: { type: IDBFS } } }),
    readdir: () => [...local.keys()].map((path) => path.split("/").at(-1)),
    lstat: (path) => ({ mode: 0o100644, mtime: new Date(timestamps.get(path) ?? 100) }),
    isFile: () => true,
    readFile: (path) => local.get(path),
    writeFile: (path, bytes) => local.set(path, bytes),
    unlink: (path) => local.delete(path),
    chmod() {},
    utime: (path, _, timestamp) => timestamps.set(path, timestamp),
    syncfs(populate, callback) {
      assert.equal(populate, false);
      const entries = (files) => Object.fromEntries([...files.keys()].map((path) =>
        [path, { timestamp: new Date(timestamps.get(path) ?? 100) }]));
      const db = {
        transaction() {
          const listeners = {};
          const transaction = {
            addEventListener: (name, handler) => { listeners[name] = handler; },
            abort: () => listeners.abort(),
          };
          pending.push({
            commit: () => { persistent = new Map(local); listeners.complete(); },
            abort: transaction.abort,
          });
          return transaction;
        },
      };
      let delivered = false;
      IDBFS.reconcile({ type: "local", entries: entries(local) },
        { type: "remote", db, entries: entries(persistent) }, (error) => {
          assert.equal(delivered, false, "Legacy FS.syncfs received a second terminal result");
          delivered = true;
          callback(error);
        });
    },
  };
  runInNewContext(plugin, {
    LibraryManager, IDBFS, fs, FS, HorizonSaveState: state, mergeInto: Object.assign, console: { error() {} },
    setTimeout: (callback) => scheduled.push(callback), UTF8ToString: (value) => value,
    dynCall: (signature, callback, args) => {
      assert(["i", "vi"].includes(signature));
      return callback(...args);
    },
  });
  return {
    sync: (mutation, callback) => LibraryManager.library.Horizon_SyncSaveSlots(primary, backup, mutation, callback),
    FS, fs, auto, pending, scheduled, local, state, persistent: () => persistent,
  };
}

function newSave(local) {
  local.set(primary, "new save");
  local.set(compat, "new save");
  local.delete(backup + "1");
  local.set(backup + "4", "last valid");
  return 1;
}

test("waits for Unity and only confirms after transaction completion", () => {
  const { sync, fs, auto, pending, scheduled, local, persistent } = fixture();
  const results = [];
  fs.syncInProgress = true;
  sync(() => newSave(local), (result) => results.push(result));
  assert.equal(local.get(primary), "last valid");
  fs.syncInProgress = false;
  scheduled.shift()();
  assert.equal(pending.length, 1);
  fs.sync(false);
  assert.equal(persistent().get(primary), "last valid");
  const next = pending.shift();
  assert.equal(next.timestamp, 101);
  next.request(null);
  assert.deepEqual(results, []);
  next.commit();
  assert.deepEqual(results, [1]);
  assert.equal(persistent().get(primary), "new save");
  assert.equal(fs.sync, auto);
  assert.equal(fs.numPendingSync, 1);
});

test("late abort restores the prior slot before automatic flush, then a new save can succeed", () => {
  const { sync, fs, pending, local, persistent } = fixture();
  const results = [];
  sync(() => newSave(local), (result) => results.push(result));
  const aborted = pending.shift();
  aborted.request(null);
  assert.deepEqual(results, []);
  aborted.request(new Error("AbortError from the last write"));
  aborted.abort();
  aborted.request(new Error("AbortError from transaction.onerror"));
  aborted.request(null);
  assert.deepEqual(results, [0]);
  fs.sync(true);
  assert.deepEqual(persistent(), new Map([[primary, "last valid"], [compat, "last valid"],
    [stale, "ignored stale"], [other, "independent"], [backup + "1", "older"]]));
  sync(() => newSave(local), (result) => results.push(result));
  const retry = pending.shift();
  retry.request(null);
  retry.commit();
  assert.deepEqual(results, [0, 1]);
  assert.equal(persistent().get(primary), "new save");
});

test("a failed local write removes only the new partial temporary and leaves the original valid", () => {
  const { sync, fs, pending, local, persistent } = fixture();
  const partial = primary + ".a-new-write.new";
  const results = [];
  sync(() => { local.set(partial, "truncated"); return 0; }, (result) => results.push(result));
  assert.deepEqual(results, [0]);
  assert.equal(pending.length, 0);
  fs.sync(true);
  assert.equal(persistent().get(primary), "last valid");
  assert.equal(persistent().get(stale), "ignored stale");
  assert.equal(persistent().has(partial), false);
});

test("rollback failure disables all subsequent flushes and mutations", () => {
  const { sync, FS, fs, pending, local, state, persistent } = fixture();
  const results = [];
  sync(() => newSave(local), (result) => results.push(result));
  FS.writeFile = () => { throw new Error("write failed"); };
  pending.shift().request(new Error("QuotaExceededError"));
  assert.equal(state.disabled, true);
  fs.sync(true);
  assert.equal(persistent().get(primary), "last valid");
  sync(() => assert.fail("dirty storage must stay blocked"), (result) => results.push(result));
  assert.deepEqual(results, [0, 0]);
});

test("a queued mutation starts only after rollback and receives its own result", () => {
  const { sync, pending, scheduled, local, persistent } = fixture();
  const results = [];
  sync(() => newSave(local), (result) => results.push(["first", result]));
  sync(() => {
    assert.equal(local.get(primary), "last valid");
    local.delete(primary);
    return 1;
  }, (result) => results.push(["second", result]));
  assert.equal(pending.length, 1);
  assert.equal(scheduled.length, 1);
  pending.shift().abort();
  scheduled.shift()();
  const deletion = pending.shift();
  deletion.request(null);
  deletion.commit();
  assert.deepEqual(results, [["first", 0], ["second", 1]]);
  assert.equal(persistent().has(primary), false);
});
