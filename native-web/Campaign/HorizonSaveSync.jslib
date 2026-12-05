mergeInto(LibraryManager.library, {
  $HorizonSaveState: { disabled: false },
  Horizon_SyncSaveSlots__deps: ["$FS", "$IDBFS", "$fs", "$HorizonSaveState"],
  Horizon_SyncSaveSlots__sig: "viiii",
  Horizon_SyncSaveSlots: function (primaryPointer, backupPointer, mutation, callback) {
    // Marshal the strings before returning to managed code or waiting for Unity.
    var primary = UTF8ToString(primaryPointer);
    var backup = UTF8ToString(backupPointer);
    var compatibility = primary.split(".dat").join("") + "_1.5.80.11835.dat";
    var directory = primary.slice(0, primary.lastIndexOf("/"));
    var temporaryPrefix = primary + ".";
    function belongsToSlot(path) {
      return path === primary || path === compatibility || path.indexOf(backup) === 0 ||
        (path.indexOf(temporaryPrefix) === 0 && /\.new$/.test(path));
    }
    function slotPaths() {
      return FS.readdir(directory).map(function (name) {
        return directory + "/" + name;
      }).filter(belongsToSlot);
    }
    function start() {
      if (HorizonSaveState.disabled) {
        dynCall("vi", callback, [0]);
        return;
      }
      // Unity 2020.2 may already be flushing. Let its existing transaction finish.
      if (fs.syncInProgress) {
        setTimeout(start, 10);
        return;
      }
      var unitySync = fs.sync;
      var reconcile = IDBFS.reconcile;
      var pending = false;
      var completed = false;
      var previous;
      var transactions = new Set();
      function finish(error) {
        if (completed) return;
        completed = true;
        if (error) {
          transactions.forEach(function (transaction) {
            try { transaction.abort(); } catch (_) { /* It may already have aborted. */ }
          });
          try {
            if (previous) {
              slotPaths().forEach(function (path) {
                if (!previous.has(path)) FS.unlink(path);
              });
              previous.forEach(function (file, path) {
                FS.writeFile(path, file.bytes);
                FS.chmod(path, file.mode);
                FS.utime(path, file.timestamp, file.timestamp);
              });
            }
          } catch (rollbackError) {
            // Dirty MEMFS must never reach IndexedDB if rollback cannot complete.
            HorizonSaveState.disabled = true;
            console.error("Horizon stopped save synchronization after rollback failed", rollbackError);
          }
          console.error("Horizon could not persist the save", error);
        }
        IDBFS.reconcile = reconcile;
        if (!HorizonSaveState.disabled) fs.sync = unitySync;
        fs.syncInProgress = false;
        if (pending && !HorizonSaveState.disabled) fs.numPendingSync++;
        dynCall("vi", callback, [error ? 0 : 1]);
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
        var active;
        var requestsFinished = false;
        var settled = false;
        function settle(error) {
          if (settled) return;
          settled = true;
          done(error);
        }
        // IDBFS compares timestamps and can skip a freshly replaced file when
        // the clock has limited resolution or has moved backwards.
        try {
          Object.keys(source.entries).filter(belongsToSlot).forEach(function (path) {
            var local = source.entries[path];
            var stored = destination.entries[path];
            if (stored && local.timestamp <= stored.timestamp) {
              var timestamp = stored.timestamp.getTime() + 1;
              FS.utime(path, timestamp, timestamp);
              local.timestamp = new Date(timestamp);
            }
          });
          var database = destination.db;
          var remote = Object.create(destination);
          remote.db = {
            transaction: function () {
              var transaction = database.transaction.apply(database, arguments);
              active = transaction;
              transactions.add(transaction);
              transaction.addEventListener("complete", function () {
                transactions.delete(transaction);
                active = null;
                if (requestsFinished) settle(null);
              });
              transaction.addEventListener("abort", function () {
                transactions.delete(transaction);
                active = null;
                settle(transaction.error || new Error("IndexedDB save transaction aborted"));
              });
              return transaction;
            }
          };
          // Forward exactly one terminal result to FS.syncfs. The legacy IDBFS
          // can report request success and subsequently report an aborted transaction.
          return reconcile.call(IDBFS, source, remote, function (error) {
            if (error) return settle(error);
            requestsFinished = true;
            if (!active) settle(null);
          });
        } catch (error) {
          if (settled) throw error;
          settle(error);
        }
      };
      try {
        if (!/^\/idbfs\//.test(primary) || !backup || backup.indexOf(directory + "/") !== 0 ||
            FS.lookupPath(directory).node.mount.type !== IDBFS)
          throw new Error("Unity's IndexedDB mount is unavailable");
        var snapshot = new Map();
        slotPaths().forEach(function (path) {
          var stat = FS.lstat(path);
          if (!FS.isFile(stat.mode)) throw new Error("Unexpected save file type: " + path);
          snapshot.set(path, { bytes: FS.readFile(path), mode: stat.mode, timestamp: stat.mtime.getTime() });
        });
        previous = snapshot;
        if (!dynCall("i", mutation, [])) {
          finish(new Error("Save file mutation failed"));
          return;
        }
        FS.syncfs(false, finish);
      } catch (error) {
        if (completed) throw error;
        finish(error);
      }
    }
    start();
  }
});
