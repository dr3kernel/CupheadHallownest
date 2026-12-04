mergeInto(LibraryManager.library, {
  Horizon_SyncSaveSlots__deps: ["$FS", "$IDBFS", "$fs"],
  Horizon_SyncSaveSlots__sig: "vi",
  Horizon_SyncSaveSlots: function (callback) {
    function start() {
      // Unity 2020.2 may already be flushing. Let its existing transaction finish.
      if (fs.syncInProgress) {
        setTimeout(start, 10);
        return;
      }
      var unitySync = fs.sync;
      var reconcile = IDBFS.reconcile;
      var pending = false;
      var completed = false;
      var synced = false;
      var transactions = new Set();
      function finish(error) {
        if (completed) return;
        completed = true;
        if (error) {
          transactions.forEach(function (transaction) {
            try { transaction.abort(); } catch (_) { /* It may already have aborted. */ }
          });
          console.error("Horizon could not persist the save", error);
        }
        IDBFS.reconcile = reconcile;
        fs.sync = unitySync;
        fs.syncInProgress = false;
        if (pending) fs.numPendingSync++;
        dynCall("vi", callback, [error ? 0 : 1]);
      }
      function confirmCommit() {
        if (synced && transactions.size === 0) finish(null);
      }
      // Suppress Unity's periodic flush during this IndexedDB transaction.
      fs.syncInProgress = true;
      fs.numPendingSync = 0;
      fs.sync = function (onlyPending) {
        if (!onlyPending) pending = true;
      };
      // This IDBFS revision calls syncfs back on the last request's success.
      // The transaction can still abort after that callback.
      IDBFS.reconcile = function (source, destination, done) {
        if (destination.type !== "remote") return reconcile.call(IDBFS, source, destination, done);
        var database = destination.db;
        var remote = Object.create(destination);
        remote.db = {
          transaction: function () {
            var transaction = database.transaction.apply(database, arguments);
            transactions.add(transaction);
            transaction.addEventListener("complete", function () {
              transactions.delete(transaction);
              confirmCommit();
            });
            transaction.addEventListener("abort", function () {
              transactions.delete(transaction);
              finish(transaction.error || new Error("IndexedDB save transaction aborted"));
            });
            return transaction;
          }
        };
        return reconcile.call(IDBFS, source, remote, done);
      };
      try {
        if (FS.lookupPath("/idbfs").node.mount.type !== IDBFS)
          throw new Error("Unity's IndexedDB mount is unavailable");
        FS.syncfs(false, function (error) {
          if (error) return finish(error);
          synced = true;
          confirmCommit();
        });
      } catch (error) {
        if (completed) throw error;
        finish(error);
      }
    }
    start();
  }
});
