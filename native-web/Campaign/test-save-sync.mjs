import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const plugin = readFileSync(new URL("HorizonSaveSync.jslib", import.meta.url), "utf8");

function fixture() {
  const LibraryManager = { library: {} };
  const IDBFS = {
    reconcile(_source, destination, done) {
      destination.db.transaction();
      transactions.at(-1).request = done;
    },
  };
  const original = () => {};
  const fs = { sync: original, syncInProgress: false, numPendingSync: 0 };
  const transactions = [];
  const scheduled = [];
  const FS = {
    lookupPath: () => ({ node: { mount: { type: IDBFS } } }),
    syncfs: (populate, callback) => {
      assert.equal(populate, false);
      const db = {
        transaction() {
          const listeners = {};
          const transaction = {
            addEventListener: (name, handler) => { listeners[name] = handler; },
            abort: () => listeners.abort(),
          };
          transactions.push({ commit: () => listeners.complete(), abort: transaction.abort });
          return transaction;
        },
      };
      IDBFS.reconcile({ type: "local" }, { type: "remote", db }, callback);
    },
  };
  runInNewContext(plugin, {
    LibraryManager, IDBFS, fs, FS, mergeInto: Object.assign, console: { error() {} },
    setTimeout: (callback) => scheduled.push(callback),
    dynCall: (signature, callback, args) => {
      assert.equal(signature, "vi");
      callback(...args);
    },
  });
  return { sync: LibraryManager.library.Horizon_SyncSaveSlots, FS, fs, original, transactions, scheduled };
}

test("waits for the Unity flush, reports IndexedDB failure, and permits a successful retry", () => {
  const { sync, fs, original, transactions, scheduled } = fixture();
  const results = [];
  fs.syncInProgress = true;
  sync((result) => results.push(result));
  assert.equal(transactions.length, 0);
  fs.syncInProgress = false;
  scheduled.shift()();
  assert.equal(transactions.length, 1);
  fs.sync(false);
  fs.sync(true);
  assert.deepEqual(results, []);
  transactions.shift().request(new Error("QuotaExceededError"));
  assert.deepEqual(results, [0]);
  assert.equal(fs.sync, original);
  assert.equal(fs.numPendingSync, 1);
  sync((result) => results.push(result));
  assert.deepEqual(results, [0]);
  const next = transactions.shift();
  next.request(null);
  assert.deepEqual(results, [0]);
  next.commit();
  next.request(null);
  assert.deepEqual(results, [0, 1]);
});

test("a transaction can abort after its last write request succeeded", () => {
  const { sync, transactions } = fixture();
  const results = [];
  sync((result) => results.push(result));
  const next = transactions.shift();
  next.request(null);
  assert.deepEqual(results, []);
  next.abort();
  assert.deepEqual(results, [0]);
});
test("fails when the persistent filesystem is unavailable", () => {
  const { sync, FS, fs, original, transactions } = fixture();
  FS.lookupPath = () => ({ node: { mount: { type: {} } } });
  const results = [];
  sync((result) => results.push(result));
  assert.deepEqual(results, [0]);
  assert.equal(transactions.length, 0);
  assert.equal(fs.syncInProgress, false);
  assert.equal(fs.sync, original);
});
